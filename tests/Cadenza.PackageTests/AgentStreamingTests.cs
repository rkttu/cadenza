using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Cadenza.PackageTests;

public sealed class AgentStreamingTests
{
    [Fact]
    public async Task CandidatePairsSseEventsWithCompletedOutputAndKeepsToolOwnership()
    {
        using var trial = new TrialWorkspace();
        var app = trial.InstallFixture("agent-contract");
        var proof = await trial.BuildAsync(app, "Cadenza.Agent");
        await HttpFixture.RunAsync(trial, app, async (client, token) =>
        {
            foreach (var (input, types) in new (string, string[])[]
            {
                ("mixed", ["message", "function_call", "message"]), ("text", ["message"]),
                ("tool", ["function_call"]), ("tools", ["function_call", "function_call"]),
            })
            {
                using var response = await client.PostAsJsonAsync("/v1/responses", new { input, stream = true, store = false }, token);
                Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
                var events = AgentHttp.Events(await response.Content.ReadAsStringAsync(token));
                Assert.Equal(Enumerable.Range(0, events.Length), events.Select(row => row.GetProperty("sequence_number").GetInt32()));
                var done = Assert.Single(events, row => AgentHttp.Type(row) == "response.completed");
                var output = done.GetProperty("response").GetProperty("output").EnumerateArray().ToArray();
                Assert.Equal(types, output.Select(AgentHttp.Type));
                var opened = events.Where(row => AgentHttp.Type(row) == "response.output_item.added").ToArray();
                var closed = events.Where(row => AgentHttp.Type(row) == "response.output_item.done").ToArray();
                Assert.Equal(output.Length, opened.Length);
                Assert.Equal(output.Length, closed.Length);
                for (var index = 0; index < output.Length; index++)
                {
                    var itemId = output[index].GetProperty("id").GetString();
                    Assert.Equal(index, opened[index].GetProperty("output_index").GetInt32());
                    Assert.Equal(index, closed[index].GetProperty("output_index").GetInt32());
                    Assert.Equal(itemId, opened[index].GetProperty("item").GetProperty("id").GetString());
                    Assert.Equal(output[index].GetRawText(), closed[index].GetProperty("item").GetRawText());
                    foreach (var itemEvent in events.Where(row => row.TryGetProperty("item_id", out var value) && value.GetString() == itemId))
                    {
                        Assert.Equal(index, itemEvent.GetProperty("output_index").GetInt32());
                        if (types[index] == "message") Assert.Equal(0, itemEvent.GetProperty("content_index").GetInt32());
                    }
                }
                if (input == "mixed")
                {
                    Assert.Equal("before", AgentHttp.Text(output[0]));
                    Assert.Equal("call_1", output[1].GetProperty("call_id").GetString());
                    Assert.Equal("after", AgentHttp.Text(output[2]));
                }
            }

            var chat = await AgentHttp.Post(client, "/v1/chat/completions",
                new { messages = new[] { new { role = "user", content = "server-tool" } } }, token);
            Assert.Equal("server-tool-invoked", chat.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString());
            var responses = await AgentHttp.Post(client, "/v1/responses", new { input = "server-tool", store = false }, token);
            Assert.Equal("call_server", responses.GetProperty("output")[0].GetProperty("call_id").GetString());
        });
        trial.Record("agent.streaming", proof);
    }
}

internal static class AgentHttp
{
    public static JsonElement[] Events(string input) => input.Split('\n')
        .Where(line => line.StartsWith("data: ", StringComparison.Ordinal) && line != "data: [DONE]")
        .Select(line => JsonSerializer.Deserialize<JsonElement>(line.AsSpan(6))).ToArray();

    public static string? Type(JsonElement element) => element.GetProperty("type").GetString();
    public static string? Text(JsonElement element) => element.GetProperty("content")[0].GetProperty("text").GetString();

    public static async Task<JsonElement> Post(HttpClient client, string path, object payload, CancellationToken token)
    {
        using var response = await client.PostAsJsonAsync(path, payload, token);
        var body = await response.Content.ReadAsStringAsync(token);
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"{path}: {response.StatusCode} {body}");
        return JsonSerializer.Deserialize<JsonElement>(body);
    }
}

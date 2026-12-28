using System.Net;
using System.Text;
using System.Text.Json;
using System.Net.Http.Json;

namespace Cadenza.PackageTests;

public sealed class AgentPackageTests
{
    [Fact]
    public async Task CandidateServesBothAgentApisWithAFixedBackend()
    {
        using var trial = new TrialWorkspace();
        var app = trial.InstallFixture("agent-contract");
        var proof = await trial.BuildAsync(app, "Cadenza.Agent");
        await HttpFixture.RunAsync(trial, app, async (client, token) =>
        {
            async Task<JsonDocument> Post(string path, string json)
            {
                using var payload = new StringContent(json, Encoding.UTF8, "application/json");
                using var response = await client.PostAsync(path, payload, token);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                return JsonDocument.Parse(await response.Content.ReadAsStringAsync(token));
            }

            using var chat = await Post("/v1/chat/completions",
                """{"model":"cadenza-agent","messages":[{"role":"user","content":"ping"}]}""");
            Assert.Equal("cadenza-fixture", chat.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString());
            trial.Record("agent.chat-completions", proof);

            using var responses = await Post("/v1/responses", """{"model":"cadenza-agent","input":"ping","store":false}""");
            Assert.Equal("completed", responses.RootElement.GetProperty("status").GetString());
            Assert.Equal("cadenza-fixture", responses.RootElement.GetProperty("output")[0].GetProperty("content")[0].GetProperty("text").GetString());
            trial.Record("agent.responses", proof);

            using var models = JsonDocument.Parse(await client.GetStringAsync("/v1/models", token));
            var serverModel = models.RootElement.GetProperty("data")[0].GetProperty("id").GetString();
            using var health = JsonDocument.Parse(await client.GetStringAsync("/health", token));
            Assert.Equal("ok", health.RootElement.GetProperty("status").GetString());
            Assert.Equal(serverModel, chat.RootElement.GetProperty("model").GetString());
            Assert.Equal(serverModel, responses.RootElement.GetProperty("model").GetString());

            foreach (var (path, body) in new[]
            {
                ("/v1/chat/completions", "{"),
                ("/v1/chat/completions", """{"messages":null}"""),
                ("/v1/chat/completions", """{"messages":[{"role":"assistant","tool_calls":[null]}]}"""),
                ("/v1/chat/completions", """{"messages":[{"role":"assistant","tool_calls":[{"id":"call_test","function":null}]}]}"""),
                ("/v1/responses", "{"),
                ("/v1/responses", "{}"),
                ("/v1/responses", """{"input":42}"""),
                ("/v1/responses", """{"input":"ping","tools":[null]}"""),
            })
            {
                using var bad = await client.PostAsync(path, new StringContent(body, Encoding.UTF8, "application/json"), token);
                Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
                Assert.Equal("application/json", bad.Content.Headers.ContentType?.MediaType);
                using var failure = JsonDocument.Parse(await bad.Content.ReadAsStringAsync(token));
                Assert.False(string.IsNullOrEmpty(failure.RootElement.GetProperty("error").GetProperty("message").GetString()));
            }

            using var stream = await client.PostAsJsonAsync("/v1/chat/completions", new
            {
                model = "client-requested-model", stream = true,
                messages = new[] { new { role = "user", content = "ping" } },
            }, token);
            stream.EnsureSuccessStatusCode();
            Assert.Equal("text/event-stream", stream.Content.Headers.ContentType?.MediaType);
            var bodyText = await stream.Content.ReadAsStringAsync(token);
            Assert.EndsWith("data: [DONE]\n\n", bodyText);
            Assert.All(AgentHttp.Events(bodyText), chunk => Assert.Equal(serverModel, chunk.GetProperty("model").GetString()));
            trial.Record("agent.http-contract", proof);
        });
        trial.Record("sdk.agent", proof);
    }
}

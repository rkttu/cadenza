using System.Net.Http.Json;

namespace Cadenza.PackageTests;

public sealed class AgentHistoryTests
{
    [Fact]
    public async Task CandidateKeepsBoundedHistoryAndDoesNotStoreIncompleteResponses()
    {
        using var trial = new TrialWorkspace();
        var app = trial.InstallFixture("agent-contract");
        var proof = await trial.BuildAsync(app, "Cadenza.Agent");
        var remembered = "";
        await HttpFixture.RunAsync(trial, app, async (client, token) =>
        {
            async Task<string> Save(string input) => (await AgentHttp.Post(client, "/v1/responses", new { input }, token))
                .GetProperty("id").GetString()!;
            async Task<string?> Lookup(string id) => AgentHttp.Text((await AgentHttp.Post(client, "/v1/responses",
                new { input = "history:follow", previous_response_id = id, store = false }, token)).GetProperty("output")[0]);

            remembered = await Save("history:oldest");
            var evicted = await Save("history:next-oldest");
            for (var i = 0; i < 254; i++) await Save($"history:fill-{i}");
            Assert.Equal("history:oldest|history:follow", await Lookup(remembered));
            await Save("history:overflow");
            Assert.Equal("history:follow", await Lookup(evicted));
            Assert.All(await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Lookup(remembered))),
                found => Assert.Equal("history:oldest|history:follow", found));
            Assert.Equal("history:follow", await Lookup("unknown"));

            var unstored = await AgentHttp.Post(client, "/v1/responses",
                new { input = "history:unstored", previous_response_id = remembered, store = false }, token);
            Assert.Equal("history:oldest|history:unstored", AgentHttp.Text(unstored.GetProperty("output")[0]));
            Assert.Equal("history:follow", await Lookup(unstored.GetProperty("id").GetString()!));

            using var stream = await client.PostAsJsonAsync("/v1/responses", new { input = "history:streamed", stream = true }, token);
            var events = AgentHttp.Events(await stream.Content.ReadAsStringAsync(token));
            var completed = Assert.Single(events, row => AgentHttp.Type(row) == "response.completed");
            Assert.Equal("history:streamed|history:follow", await Lookup(completed.GetProperty("response").GetProperty("id").GetString()!));

            using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/responses")
            { Content = JsonContent.Create(new { input = "cancel", stream = true }) };
            string canceled;
            using (var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token))
            await using (var body = await response.Content.ReadAsStreamAsync(token))
            using (var reader = new StreamReader(body))
            {
                Assert.Equal("event: response.created", await reader.ReadLineAsync(token));
                canceled = AgentHttp.Events((await reader.ReadLineAsync(token))!)[0].GetProperty("response").GetProperty("id").GetString()!;
            }
            Assert.Equal("history:follow", await Lookup(canceled));
        });
        await HttpFixture.RunAsync(trial, app, async (client, token) =>
        {
            var follow = await AgentHttp.Post(client, "/v1/responses",
                new { input = "history:restart", previous_response_id = remembered, store = false }, token);
            Assert.Equal("history:restart", AgentHttp.Text(follow.GetProperty("output")[0]));
        });
        trial.Record("agent.history", proof);
    }
}

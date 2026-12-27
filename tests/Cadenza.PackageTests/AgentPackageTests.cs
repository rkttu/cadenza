using System.Net;
using System.Text;
using System.Text.Json;

namespace Cadenza.PackageTests;

public sealed class AgentPackageTests
{
    [Fact]
    public async Task CandidateServesBothAgentApisWithAFixedBackend()
    {
        using var trial = new TrialWorkspace();
        var app = trial.InstallFixture("agent");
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
        });
        trial.Record("sdk.agent", proof);
    }
}

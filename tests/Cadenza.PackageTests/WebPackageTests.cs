using System.Net;

namespace Cadenza.PackageTests;

public sealed class WebPackageTests
{
    [Fact]
    public async Task CandidateServesHttp()
    {
        using var trial = new TrialWorkspace();
        var app = trial.InstallFixture("web");
        var proof = await trial.BuildAsync(app, "Cadenza.Web");
        await HttpFixture.RunAsync(trial, app, async (client, token) =>
        {
            using var response = await client.GetAsync("/candidate", token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("cadenza-web", await response.Content.ReadAsStringAsync(token));
        });
        trial.Record("sdk.web", proof);
    }
}

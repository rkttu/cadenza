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

internal static class HttpFixture
{
    public static async Task RunAsync(TrialWorkspace trial, string app, Func<HttpClient, CancellationToken, Task> test)
    {
        using var process = trial.Start(["run", "--no-build", "--file", app]);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        const string marker = "Now listening on: ";
        try
        {
            var ready = await TrialWorkspace.ReadUntilAsync(process, line => line.Contains(marker, StringComparison.Ordinal), timeout.Token);
            var address = new Uri(ready[(ready.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..].Trim());
            Assert.Equal("127.0.0.1", address.Host);
            using var handler = new HttpClientHandler { UseProxy = false };
            using var client = new HttpClient(handler) { BaseAddress = address };
            await test(client, timeout.Token);
        }
        catch (InvalidOperationException) when (process.HasExited)
        {
            throw new InvalidOperationException($"Server exited with code {process.ExitCode}: {await stderr}");
        }
        finally { await TrialWorkspace.StopAsync(process); }
    }
}

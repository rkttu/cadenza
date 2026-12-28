using System.Net;

namespace Cadenza.PackageTests;

public sealed class AgentBindingPackageTests
{
    [Fact]
    public async Task CandidateOnlyStartsWithLoopbackConfiguration()
    {
        using var trial = new TrialWorkspace();
        var app = trial.InstallFixture("agent-contract");
        var proof = await trial.BuildAsync(app, "Cadenza.Agent");
        var failures = new (string Key, string Value, string Message)[]
        {
            ("CADENZA_TRIAL_HOST", "0.0.0.0", "Agent HostName"),
            ("CADENZA_TRIAL_HOST", "::", "Agent HostName"),
            ("CADENZA_TRIAL_HOST", "192.0.2.1", "Agent HostName"),
            ("ASPNETCORE_URLS", "http://127.0.0.1:0;http://0.0.0.0:0", "non-loopback"),
            ("ASPNETCORE_HTTP_PORTS", "8080", "wildcard binding"),
            ("Kestrel__Endpoints__External__Url", "http://0.0.0.0:0", "Kestrel endpoint overrides"),
        };
        PublicDiagnostic? diagnostic = null;
        foreach (var (key, value, message) in failures)
        {
            var process = await trial.RunAsync(["run", "--no-build", "--file", app],
                environment: new Dictionary<string, string?> { [key] = value }, limit: TimeSpan.FromSeconds(45));
            Assert.NotEqual(0, process.ExitCode);
            Assert.Contains(message, process.Error);
            Assert.DoesNotContain("Now listening on:", process.Output);
            if (key == "CADENZA_TRIAL_HOST" && value == "0.0.0.0")
            {
                var line = Assert.Single(process.Error.Split('\n'), item => item.Contains(message, StringComparison.Ordinal));
                diagnostic = new("agent-wildcard-host", $"Process exit {process.ExitCode}", line[line.IndexOf(message, StringComparison.Ordinal)..].TrimEnd());
            }
        }

        foreach (var host in new[] { "localhost", "127.0.0.1", "::1" })
        {
            await HttpFixture.RunAsync(trial, app, async (client, token) =>
            {
                using var response = await client.GetAsync("/health", token);
                response.EnsureSuccessStatusCode();
            }, new Dictionary<string, string?> { ["CADENZA_TRIAL_HOST"] = host });
        }
        await HttpFixture.RunAsync(trial, app, async (client, token) =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/health")
            { Version = HttpVersion.Version20, VersionPolicy = HttpVersionPolicy.RequestVersionExact };
            using var response = await client.SendAsync(request, token);
            response.EnsureSuccessStatusCode();
            Assert.Equal(HttpVersion.Version20, response.Version);
        }, new Dictionary<string, string?> { ["Kestrel__EndpointDefaults__Protocols"] = "Http2" });
        Assert.NotNull(diagnostic);
        trial.Record("agent.binding", proof, diagnostic);
    }
}

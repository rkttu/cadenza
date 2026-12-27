namespace Cadenza.PackageTests;

public sealed class ConsolePackageTests
{
    [Fact]
    public async Task CandidateProducesUtf8AndPropagatesExitCodes()
    {
        using var trial = new TrialWorkspace();
        var app = trial.InstallFixture("console");
        var proof = await trial.BuildAsync(app, "Cadenza");
        foreach (var code in new[] { 0, 17 })
        {
            var result = await trial.RunAsync(["run", "--no-build", "--file", app, "--", code.ToString()]);
            Assert.True(result.ExitCode == code, result.Output + result.Error);
            Assert.Equal("후보 패키지", result.Output.TrimEnd('\r', '\n'));
        }
        trial.Record("sdk.console", proof);
    }
}

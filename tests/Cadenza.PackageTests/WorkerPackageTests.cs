namespace Cadenza.PackageTests;

public sealed class WorkerPackageTests
{
    [Fact]
    public async Task CandidateStartsAndCancelsWorker()
    {
        using var trial = new TrialWorkspace();
        var app = trial.InstallFixture("worker");
        var proof = await trial.BuildAsync(app, "Cadenza.Worker");
        using var process = trial.Start(["run", "--no-build", "--file", app]);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await TrialWorkspace.ReadUntilAsync(process, line => line == "worker-started", timeout.Token);
            await process.StandardInput.WriteLineAsync("stop");
            process.StandardInput.Close();
            var stdout = await process.StandardOutput.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            Assert.True(process.ExitCode == 0, await stderr);
            Assert.Contains("worker-cancelled", stdout);
        }
        finally { await TrialWorkspace.StopAsync(process); }
        trial.Record("sdk.worker", proof);
    }
}

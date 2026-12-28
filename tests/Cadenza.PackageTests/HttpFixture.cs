namespace Cadenza.PackageTests;

internal static class HttpFixture
{
    public static async Task RunAsync(TrialWorkspace trial, string app, Func<HttpClient, CancellationToken, Task> test,
        IReadOnlyDictionary<string, string?>? environment = null, bool executable = false)
    {
        using var process = executable ? trial.Start([], environment: environment, fileName: app) :
            trial.Start(["run", "--no-build", "--file", app], environment: environment);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        Task? drain = null;
        const string marker = "Now listening on: ";
        try
        {
            var ready = await TrialWorkspace.ReadUntilAsync(process, line => line.Contains(marker, StringComparison.Ordinal), timeout.Token);
            drain = process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, timeout.Token);
            var address = new Uri(ready[(ready.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..].Trim());
            Assert.True(address.IsLoopback, $"Unexpected listener: {address}");
            using var handler = new HttpClientHandler { UseProxy = false };
            using var client = new HttpClient(handler) { BaseAddress = address };
            await test(client, timeout.Token);
        }
        catch (InvalidOperationException) when (process.HasExited)
        {
            throw new InvalidOperationException($"Server exited with code {process.ExitCode}: {await stderr}");
        }
        finally
        {
            await TrialWorkspace.StopAsync(process);
            try
            {
                if (drain is not null) await drain;
                await stderr;
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested) { }
        }
    }
}

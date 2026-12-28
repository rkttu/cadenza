using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cadenza.PackageTests;

namespace Cadenza.PublishTests;

public sealed partial class PublishMatrixTests
{
    private static readonly (string Fixture, string Sdk)[] Cases =
    [
        ("console", "Cadenza"), ("worker", "Cadenza.Worker"), ("web", "Cadenza.Web"),
        ("aot/web-generated", "Cadenza.Web"), ("mcp", "Cadenza.Mcp"), ("agent", "Cadenza.Agent"),
    ];

    [Fact]
    public async Task CompareDefaultAndNativeExecutables()
    {
        var candidate = Environment.GetEnvironmentVariable("CADENZA_CANDIDATE_DIR") ?? throw new InvalidOperationException("Set CADENZA_CANDIDATE_DIR.");
        var evidence = Environment.GetEnvironmentVariable("CADENZA_PUBLISH_EVIDENCE_DIR") ?? throw new InvalidOperationException("Set CADENZA_PUBLISH_EVIDENCE_DIR.");
        Directory.CreateDirectory(evidence);
        var rid = RuntimeInformation.RuntimeIdentifier;
        var os = OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsLinux() ? "Linux" : "macOS";
        var manifest = Path.Combine(candidate, "candidate-manifest.json");
        using var gate = new SemaphoreSlim(2);
        var rows = await Task.WhenAll(Cases.SelectMany(test => new[] { false, true }.Select(async native =>
        {
            await gate.WaitAsync();
            try { return await Publish(test.Fixture, test.Sdk, native, rid, evidence); }
            finally { gate.Release(); }
        })));
        File.WriteAllText(Path.Combine(evidence, "publish-matrix.json"), JsonSerializer.Serialize(new
        {
            os, rid, manifestSha256 = TrialWorkspace.Hash(manifest), rows,
        }, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
        Assert.DoesNotContain(rows, row => row.Status == "failed");
    }

    private static async Task<PublishRow> Publish(string fixture, string sdk, bool native, string rid, string evidence)
    {
        using var trial = new TrialWorkspace();
        var path = trial.InstallFixture(fixture == "agent" ? "agent-contract" : fixture);
        var mode = native ? "native-aot" : "default";
        var label = $"{fixture.Replace('/', '-')}-{mode}";
        var output = Path.Combine(trial.WorkingDirectory, "publish");
        var args = new List<string> { "publish", path, "-c", "Release", "-r", rid, "-o", output, "--disable-build-servers" };
        if (native) args.AddRange(["-p:PublishAot=true", "-p:PublishReadyToRun=false", "-p:PublishSingleFile=false"]);

        CommandResult result;
        try { result = await trial.RunAsync(args.ToArray(), limit: TimeSpan.FromMinutes(8)); }
        catch (OperationCanceledException)
        {
            const string reason = "Publish exceeded eight minutes.";
            File.WriteAllText(Path.Combine(evidence, label + ".log"), reason + "\n");
            return new(fixture, sdk, mode, "failed", [], null, false, reason);
        }
        var log = result.Output + result.Error;
        File.WriteAllText(Path.Combine(evidence, label + ".log"), log);
        var warnings = WarningCode().Matches(log).Select(match => match.Groups[1].Value).Distinct().Order().ToArray();
        var aotWarnings = warnings.Any(code => code.StartsWith("IL2", StringComparison.Ordinal) || code.StartsWith("IL3", StringComparison.Ordinal));
        var knownDynamicPath = fixture is "web" or "mcp" or "agent";
        if (result.ExitCode != 0)
        {
            if (native && ToolchainMissing().IsMatch(log))
                return new(fixture, sdk, mode, "blocked", warnings, result.ExitCode, false, "Native toolchain unavailable.");
            return new(fixture, sdk, mode, "failed", warnings, result.ExitCode, false, "Publish failed. See the case log.");
        }

        var executable = Path.Combine(output, OperatingSystem.IsWindows() ? "app.exe" : "app");
        if (native && (!File.Exists(executable) || File.Exists(Path.Combine(output, "app.runtimeconfig.json"))))
            return new(fixture, sdk, mode, "failed", warnings, result.ExitCode, false, "The publish output did not contain a standalone native app.");
        try { await Smoke(trial, executable, fixture); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            File.AppendAllText(Path.Combine(evidence, label + ".log"), $"\nExecutable smoke test: {error}\n");
            var status = native && knownDynamicPath && aotWarnings ? "unsupported" : "failed";
            return new(fixture, sdk, mode, status, warnings, result.ExitCode, false, "Executable smoke failed. See the case log.");
        }
        File.AppendAllText(Path.Combine(evidence, label + ".log"), $"\nExecutable SHA-256: {TrialWorkspace.Hash(executable)}\nSmoke passed.\n");
        if (native && aotWarnings)
            return new(fixture, sdk, mode, knownDynamicPath ? "unsupported" : "failed", warnings, result.ExitCode, true,
                "The executable ran but published with trim or AOT compatibility warnings.");
        return new(fixture, sdk, mode, "passed", warnings, result.ExitCode, true, "Published executable passed its protocol smoke test.");
    }

    private static async Task Smoke(TrialWorkspace trial, string executable, string fixture)
    {
        if (fixture == "console")
        {
            var result = await trial.RunAsync(["0"], fileName: executable, limit: TimeSpan.FromSeconds(15));
            result.AssertSuccess();
            Assert.Contains("후보 패키지", result.Output);
            return;
        }
        if (fixture is "worker" or "mcp")
        {
            using var process = trial.Start([], fileName: executable);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var errors = process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                if (fixture == "worker")
                {
                    await TrialWorkspace.ReadUntilAsync(process, line => line == "worker-started", timeout.Token);
                    await process.StandardInput.WriteLineAsync("stop");
                    process.StandardInput.Close();
                    await TrialWorkspace.ReadUntilAsync(process, line => line == "worker-cancelled", timeout.Token);
                    await process.WaitForExitAsync(timeout.Token);
                    Assert.Equal(0, process.ExitCode);
                }
                else
                {
                    await process.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2024-11-05","capabilities":{},"clientInfo":{"name":"publish-fixture","version":"1"}}}""");
                    await process.StandardInput.FlushAsync(timeout.Token);
                    var frame = await process.StandardOutput.ReadLineAsync(timeout.Token);
                    Assert.NotNull(frame);
                    using var json = JsonDocument.Parse(frame);
                    Assert.True(json.RootElement.TryGetProperty("result", out _), frame);
                }
            }
            catch (InvalidOperationException) when (process.HasExited)
            {
                throw new InvalidOperationException(await errors);
            }
            finally { await TrialWorkspace.StopAsync(process); }
            return;
        }

        await HttpFixture.RunAsync(trial, executable, async (client, token) =>
        {
            if (fixture == "web") Assert.Equal("cadenza-web", await client.GetStringAsync("/candidate", token));
            else if (fixture == "aot/web-generated")
            {
                using var response = await client.PostAsJsonAsync("/candidate", new { value = "generated" }, token);
                response.EnsureSuccessStatusCode();
                var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: token);
                Assert.Equal("generated-response", body.GetProperty("value").GetString());
            }
            else
            {
                using var chat = await client.PostAsJsonAsync("/v1/chat/completions", new { messages = new[] { new { role = "user", content = "server-tool" } } }, token);
                using var responses = await client.PostAsJsonAsync("/v1/responses", new { input = "ping", store = false }, token);
                chat.EnsureSuccessStatusCode();
                responses.EnsureSuccessStatusCode();
                Assert.Contains("server-tool-invoked", await chat.Content.ReadAsStringAsync(token));
                Assert.Contains("cadenza-fixture", await responses.Content.ReadAsStringAsync(token));
            }
        }, executable: true);
    }

    [GeneratedRegex(@"\bwarning\s+([A-Z]+\d+)\b", RegexOptions.IgnoreCase)]
    private static partial Regex WarningCode();

    [GeneratedRegex(@"Platform linker not found|Platform linker .*not found|link\.exe.*not found|MSB3073:.*""link"".*9009|C\+\+.*workload.*required|unable to find library|cannot find -l", RegexOptions.IgnoreCase)]
    private static partial Regex ToolchainMissing();

    private sealed record PublishRow(string Fixture, string Sdk, string Mode, string Status, string[] Warnings,
        int? ExitCode, bool Executed, string Reason);
}

namespace Cadenza.PackageTests;

public sealed class PromptPackageTests
{
    [Theory]
    [InlineData("Cadenza", "prompt.console")]
    [InlineData("Cadenza.Worker", "prompt.worker")]
    public async Task CandidatePromptFinishesWithoutWaitingForStdin(string sdk, string test)
    {
        using var trial = new TrialWorkspace();
        var app = InstallPrompt(trial, sdk);
        var proof = await trial.BuildAsync(app, sdk);
        var defaults = await RunPrompt(trial, app, Settings());
        Assert.Equal(0, defaults.ExitCode);
        Assert.Contains("True|fallback", defaults.Output);

        var missing = await RunPrompt(trial, app, Settings("select"));
        Assert.Equal(17, missing.ExitCode);
        Assert.Contains("CADENZA_PROMPT_PICK", missing.Error);

        var eof = await RunPrompt(trial, app, Settings("select", ci: false), closeInput: true);
        Assert.Equal(17, eof.ExitCode);
        Assert.Contains("end of input", eof.Error);
        Assert.DoesNotContain("Invalid selection", eof.Output);

        var passwordEnvironment = Settings("password");
        passwordEnvironment["CADENZA_PROMPT_PASSWORD"] = "fixture-password";
        var password = await RunPrompt(trial, app, passwordEnvironment);
        Assert.Equal(0, password.ExitCode);
        Assert.Contains("matched", password.Output);
        Assert.DoesNotContain("fixture-password", password.Output + password.Error);

        var redirected = await RunPrompt(trial, app, Settings("password", ci: false));
        Assert.Equal(17, redirected.ExitCode);
        Assert.Contains("CADENZA_PROMPT_PASSWORD", redirected.Error);
        var diagnostic = Assert.Single(missing.Error.Split('\n'), line => line.StartsWith("Prompt.Select ", StringComparison.Ordinal));
        trial.Record(test, proof, new("ci-select-missing", $"Process exit {missing.ExitCode}", diagnostic.TrimEnd()));
    }

    [Fact]
    public async Task WorkspaceKeepsChildStateSeparateAndStopsOnTimeout()
    {
        using var first = new TrialWorkspace();
        using var second = new TrialWorkspace();
        var firstApp = InstallPrompt(first, "Cadenza");
        var secondApp = InstallPrompt(second, "Cadenza");
        await first.BuildAsync(firstApp, "Cadenza");
        await second.BuildAsync(secondApp, "Cadenza");
        var firstEnv = Settings("workspace");
        firstEnv["CADENZA_TRIAL_VALUE"] = "first-value";
        var secondEnv = Settings("workspace");
        secondEnv["CADENZA_TRIAL_VALUE"] = "second-value";
        var results = await Task.WhenAll(RunPrompt(first, firstApp, firstEnv), RunPrompt(second, secondApp, secondEnv));
        Assert.All(results, result => result.AssertSuccess());
        Assert.Contains("first-value", results[0].Output);
        Assert.DoesNotContain("second-value", results[0].Output);
        Assert.Contains("second-value", results[1].Output);
        Assert.NotEqual(results[0].Output.Split('\n')[0], results[1].Output.Split('\n')[0]);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.RunAsync(
            ["run", "--no-build", "--file", firstApp], environment: Settings("hold"), limit: TimeSpan.FromSeconds(2)));
        (await RunPrompt(first, firstApp, Settings())).AssertSuccess();
    }

    private static string InstallPrompt(TrialWorkspace trial, string sdk) => trial.CreateProgram(sdk,
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "prompt", "app.cs")));

    private static Dictionary<string, string?> Settings(string? mode = null, bool ci = true) => new()
    {
        ["CI"] = ci ? "true" : null, ["GITHUB_ACTIONS"] = null, ["TF_BUILD"] = null,
        ["BUILDKITE"] = null, ["CIRCLECI"] = null, ["CADENZA_TRIAL_PROMPT"] = mode,
        ["CADENZA_PROMPT_CONFIRM"] = null, ["CADENZA_PROMPT_NAME"] = null,
        ["CADENZA_PROMPT_PICK"] = null, ["CADENZA_PROMPT_PASSWORD"] = null,
    };

    private static async Task<CommandResult> RunPrompt(TrialWorkspace trial, string app,
        IReadOnlyDictionary<string, string?> environment, bool closeInput = false)
    {
        using var process = trial.Start(["run", "--no-build", "--file", app], environment: environment);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var error = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await TrialWorkspace.ReadUntilAsync(process, line => line == "prompt-ready", timeout.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            if (closeInput) process.StandardInput.Close();
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            return new(process.ExitCode, await output, await error);
        }
        finally { await TrialWorkspace.StopAsync(process); }
    }
}

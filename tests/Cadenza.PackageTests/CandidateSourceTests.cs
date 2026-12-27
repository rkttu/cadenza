namespace Cadenza.PackageTests;

public sealed class CandidateSourceTests
{
    public static TheoryData<string> Sdks => new(TrialWorkspace.SdkIds);

    [Theory]
    [MemberData(nameof(Sdks))]
    public async Task RemovingCandidateFailsSdkResolution(string id)
    {
        using var trial = new TrialWorkspace(omit: id);
        var app = trial.CreateProgram(id, "return 0;");
        var result = await trial.RunAsync(["build", app, "--disable-build-servers"]);
        var log = result.Output + result.Error;
        Assert.NotEqual(0, result.ExitCode);
        Assert.True(log.Contains($"Unable to find package {id}.", StringComparison.OrdinalIgnoreCase), log);
        Assert.Contains("source(s): candidate", log, StringComparison.OrdinalIgnoreCase);
        Assert.Contains($"{id}/{trial.Version}", log, StringComparison.OrdinalIgnoreCase);
        trial.Record($"missing.{id}");
    }
}

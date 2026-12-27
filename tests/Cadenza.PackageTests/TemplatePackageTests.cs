namespace Cadenza.PackageTests;

public sealed class TemplatePackageTests
{
    [Fact]
    public async Task CandidateTemplateUsesItsOwnSdkVersionForEveryStarter()
    {
        using var trial = new TrialWorkspace();
        var hive = Path.Combine(trial.WorkingDirectory, "template-hive");
        (await trial.RunAsync(["new", "install", trial.Archive("Cadenza.Templates"), "--debug:custom-hive", hive])).AssertSuccess();
        var starters = new (string Name, string Id)[]
        {
            ("cadenza", "Cadenza"), ("cadenza-console", "Cadenza"), ("cadenza-worker", "Cadenza.Worker"),
            ("cadenza-web", "Cadenza.Web"), ("cadenza-mcp", "Cadenza.Mcp"), ("cadenza-agent", "Cadenza.Agent")
        };
        foreach (var (name, id) in starters)
        {
            var output = Path.Combine(trial.WorkingDirectory, name);
            (await trial.RunAsync(["new", name, "-o", output, "-n", "starter", "--debug:custom-hive", hive])).AssertSuccess();
            var app = Assert.Single(Directory.GetFiles(output, "*.cs"));
            Assert.Contains($"#:sdk {id}@{trial.Version}", File.ReadAllLines(app));
            if (name == "cadenza")
            {
                var proof = await trial.BuildAsync(app, id);
                (await trial.RunAsync(["run", "--no-build", "--file", app])).AssertSuccess();
                trial.Record("templates", proof);
            }
        }
    }
}

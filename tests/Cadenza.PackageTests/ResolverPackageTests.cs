using System.IO.Compression;
using System.Reflection;
using System.Xml.Linq;
using Microsoft.Build.Framework;

namespace Cadenza.PackageTests;

public sealed class ResolverPackageTests
{
    [Fact]
    public async Task CandidateResolverCanLoadAndDefersExactVersion()
    {
        using var trial = new TrialWorkspace();
        var root = Path.Combine(trial.WorkingDirectory, "resolvers");
        var directory = Directory.CreateDirectory(Path.Combine(root, "Cadenza.SdkResolver")).FullName;
        using (var archive = ZipFile.OpenRead(trial.Archive("Cadenza.SdkResolver")))
        {
            foreach (var name in new[] { "Cadenza.SdkResolver.dll", "Cadenza.SdkResolver.xml" })
            {
                var entry = archive.GetEntry("tools/net10.0/" + name);
                Assert.NotNull(entry);
                entry.ExtractToFile(Path.Combine(directory, name));
            }
        }

        var xml = XDocument.Load(Path.Combine(directory, "Cadenza.SdkResolver.xml"));
        Assert.Equal("Cadenza.SdkResolver.dll", xml.Root?.Element("Path")?.Value);
        // Load from bytes so Windows can remove the temporary package files after the test.
        var assembly = Assembly.Load(File.ReadAllBytes(Path.Combine(directory, "Cadenza.SdkResolver.dll")));
        var type = assembly.GetType("Cadenza.SdkResolver.CadenzaSdkResolver", throwOnError: true)!;
        var resolver = Assert.IsAssignableFrom<SdkResolver>(Activator.CreateInstance(type));
        Assert.Null(resolver.Resolve(new SdkReference("Cadenza", trial.Version, null), null!, null!));

        var app = trial.CreateProgram("Cadenza", """WriteLine("resolver-candidate");""");
        var proof = await trial.BuildAsync(app, "Cadenza", root);
        var result = await trial.RunAsync(["run", "--no-build", "--file", app], root);
        result.AssertSuccess();
        Assert.Contains("resolver-candidate", result.Output);
        trial.Record("resolver", proof);
    }
}

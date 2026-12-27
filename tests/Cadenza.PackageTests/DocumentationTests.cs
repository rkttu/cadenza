using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Cadenza.PackageTests;

public sealed class DocumentationTests
{
    [Fact]
    public void PackageCountAndSdkPinsMatchTheRepository()
    {
        var root = TrialWorkspace.RepositoryRoot;
        var build = XDocument.Load(Path.Combine(root, "build", "Cadenza.Packaging.proj"));
        Assert.Equal(7, build.Descendants("ProjectReference").Count());
        var version = XDocument.Load(Path.Combine(root, "Directory.Build.props")).Descendants("Version").Single().Value;
        foreach (var name in new[] { "README.md", "README.ko.md" })
        {
            var readme = File.ReadAllText(Path.Combine(root, name));
            Assert.Contains(name == "README.md" ? "Seven `.nupkg`" : "`.nupkg` 7개", readme);
            Assert.Contains("Cadenza.Templates", readme);
            Assert.Contains("Cadenza.SdkResolver", readme);
            foreach (var id in TrialWorkspace.SdkIds)
                Assert.Contains($"#:sdk {id}@{version}", readme);
        }
        Assert.DoesNotContain("1.0.155", File.ReadAllText(Path.Combine(root, "spec.md")));
    }

    [Fact]
    public void PublishedAdaptersPointToExistingRepositoryPaths()
    {
        var root = TrialWorkspace.RepositoryRoot;
        var adapters = new[]
        {
            "AGENTS.md", "CONVENTIONS.md", "skills/cadenza/SKILL.md", ".claude/skills/cadenza/SKILL.md",
            ".github/copilot-instructions.md", ".continue/rules/cadenza.md", ".cursor/rules/cadenza.mdc"
        };
        foreach (var adapter in adapters)
        {
            var text = File.ReadAllText(Path.Combine(root, adapter));
            foreach (Match match in Regex.Matches(text, @"https://github\.com/rkttu/cadenza/(?:blob|tree)/main/([^#>\s)]+)"))
            {
                var target = Path.Combine(root, Uri.UnescapeDataString(match.Groups[1].Value));
                Assert.True(File.Exists(target) || Directory.Exists(target), $"{adapter}: {match.Value}");
            }
        }
    }
}

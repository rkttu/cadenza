using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace Cadenza.PackageTests;

internal sealed class TrialWorkspace : IDisposable
{
    internal static readonly string[] SdkIds = ["Cadenza", "Cadenza.Worker", "Cadenza.Web", "Cadenza.Mcp", "Cadenza.Agent"];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private readonly string _root;
    private readonly string _cache;
    private readonly string _feed;
    private readonly string _manifestPath;
    private readonly CandidateManifest _candidate;

    public TrialWorkspace(string? omit = null)
    {
        var candidateDirectory = Path.GetFullPath(Environment.GetEnvironmentVariable("CADENZA_CANDIDATE_DIR")
            ?? throw new InvalidOperationException("Set CADENZA_CANDIDATE_DIR to a verified candidate directory."));
        _manifestPath = Path.Combine(candidateDirectory, "candidate-manifest.json");
        _candidate = JsonSerializer.Deserialize<CandidateManifest>(File.ReadAllText(_manifestPath), JsonOptions)
            ?? throw new InvalidDataException("Missing candidate manifest.");
        Assert.Equal(1, _candidate.SchemaVersion);
        Assert.Equal(SdkIds.Append("Cadenza.Templates").Append("Cadenza.SdkResolver").Order(),
            _candidate.Packages.Select(package => package.Id).Order());

        _root = Directory.CreateTempSubdirectory("cadenza-candidate-").FullName;
        try
        {
            _feed = CreateDirectory("feed");
            _cache = CreateDirectory("packages");
            WorkingDirectory = CreateDirectory("work");
            foreach (var package in _candidate.Packages)
            {
                Assert.Equal(Version, package.Version);
                Assert.Equal(_candidate.Commit, package.Commit);
                Assert.Equal(Path.GetFileName(package.File), package.File);
                var source = Path.Combine(candidateDirectory, package.File);
                Assert.Equal(package.Sha256, Hash(source));
                if (package.Id != omit)
                    File.Copy(source, Path.Combine(_feed, package.File));
            }

            var dependencies = Environment.GetEnvironmentVariable("CADENZA_DEPENDENCY_FEED");
            var dependencySource = string.IsNullOrWhiteSpace(dependencies)
                ? "https://api.nuget.org/v3/index.json" : Path.GetFullPath(dependencies);
            if (!string.IsNullOrWhiteSpace(dependencies) && !Directory.Exists(dependencySource))
                throw new DirectoryNotFoundException(dependencySource);
            var config = new XElement("configuration",
                new XElement("packageSources", new XElement("clear"),
                    new XElement("add", new XAttribute("key", "candidate"), new XAttribute("value", _feed)),
                    new XElement("add", new XAttribute("key", "dependencies"), new XAttribute("value", dependencySource))),
                new XElement("fallbackPackageFolders", new XElement("clear")),
                new XElement("packageSourceMapping", new XElement("clear"),
                    new XElement("packageSource", new XAttribute("key", "candidate"),
                        new XElement("package", new XAttribute("pattern", "Cadenza")),
                        new XElement("package", new XAttribute("pattern", "Cadenza.*"))),
                    new XElement("packageSource", new XAttribute("key", "dependencies"),
                        new XElement("package", new XAttribute("pattern", "*")))));
            config.Save(Path.Combine(_root, "NuGet.Config"));
            File.Copy(Path.Combine(RepositoryRoot, "global.json"), Path.Combine(_root, "global.json"));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public static string RepositoryRoot
    {
        get
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "global.json")))
                    return directory.FullName;
            }
            throw new DirectoryNotFoundException("Could not locate the repository.");
        }
    }

    public string Version => _candidate.Version;
    public string WorkingDirectory { get; }
    private string CreateDirectory(string name) => Directory.CreateDirectory(Path.Combine(_root, name)).FullName;

    public string CreateProgram(string id, string body)
    {
        var path = Path.Combine(WorkingDirectory, "app.cs");
        File.WriteAllText(path, $"#:sdk {id}@{Version}\n{body}");
        return path;
    }

    public string InstallFixture(string name)
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "fixtures", name);
        foreach (var file in Directory.EnumerateFiles(folder).Where(file => Path.GetFileName(file) != "app.cs"))
            File.Copy(file, Path.Combine(WorkingDirectory, Path.GetFileName(file)));
        var source = File.ReadAllText(Path.Combine(folder, "app.cs"));
        Assert.Contains("@CANDIDATE_VERSION@", source);
        var app = Path.Combine(WorkingDirectory, "app.cs");
        File.WriteAllText(app, source.Replace("@CANDIDATE_VERSION@", "@" + Version, StringComparison.Ordinal));
        return app;
    }

    public string Archive(string id) => Path.Combine(_feed, Package(id).File);
    private CandidatePackage Package(string id) => Assert.Single(_candidate.Packages, package => package.Id == id);

    public Process Start(string[] arguments, string? resolverDirectory = null,
        IReadOnlyDictionary<string, string?>? environment = null, string fileName = "dotnet")
    {
        var info = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = WorkingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);
        foreach (var key in new[] { "NUGET_FALLBACK_PACKAGES", "RestoreSources", "RestoreAdditionalProjectSources",
            "RestoreConfigFile", "RestoreFallbackFolders", "MSBuildSDKsPath", "MSBUILDADDITIONALSDKRESOLVERSFOLDER",
            "ASPNETCORE_URLS", "ASPNETCORE_HTTP_PORTS", "ASPNETCORE_HTTPS_PORTS" })
            info.Environment.Remove(key);
        info.Environment["NUGET_PACKAGES"] = _cache;
        info.Environment["NUGET_HTTP_CACHE_PATH"] = CreateDirectory("http");
        info.Environment["NUGET_PLUGINS_CACHE_PATH"] = CreateDirectory("plugins");
        info.Environment["DOTNET_CLI_HOME"] = CreateDirectory("cli");
        var temporary = CreateDirectory("tmp");
        info.Environment["TEMP"] = temporary;
        info.Environment["TMP"] = temporary;
        info.Environment["TMPDIR"] = temporary;
        info.Environment["DOTNET_NOLOGO"] = "1";
        info.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        info.Environment["DOTNET_CLI_UI_LANGUAGE"] = "en-US";
        info.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        if (resolverDirectory is not null)
            info.Environment["MSBUILDADDITIONALSDKRESOLVERSFOLDER"] = resolverDirectory;
        if (environment is not null)
        {
            foreach (var (key, value) in environment)
            {
                if (value is null) info.Environment.Remove(key);
                else info.Environment[key] = value;
            }
        }
        return Process.Start(info) ?? throw new InvalidOperationException($"{fileName} did not start.");
    }

    public async Task<CommandResult> RunAsync(string[] arguments, string? resolverDirectory = null,
        IReadOnlyDictionary<string, string?>? environment = null, TimeSpan? limit = null, string fileName = "dotnet")
    {
        using var process = Start(arguments, resolverDirectory, environment, fileName);
        using var timeout = new CancellationTokenSource(limit ?? TimeSpan.FromMinutes(3));
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var stderr = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            return new(process.ExitCode, await stdout, await stderr);
        }
        finally { await StopAsync(process); }
    }

    public async Task<RestoreProof> BuildAsync(string app, string id, string? resolverDirectory = null)
    {
        var build = await RunAsync(["build", app, "--verbosity", "diagnostic", "--disable-build-servers"], resolverDirectory,
            limit: TimeSpan.FromMinutes(5));
        build.AssertSuccess();
        var installed = Path.Combine(_cache, id.ToLowerInvariant(), Version.ToLowerInvariant());
        var props = Path.Combine(installed, "Sdk", "Sdk.props");
        Assert.Contains(props.Replace('\\', '/'), build.Output.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(props), $"Missing imported SDK: {props}");
        using var metadata = JsonDocument.Parse(File.ReadAllText(Path.Combine(installed, ".nupkg.metadata")));
        var source = metadata.RootElement.GetProperty("source").GetString();
        Assert.NotNull(source);
        Assert.Equal(Path.GetFullPath(_feed), Path.GetFullPath(source));
        var sha = Hash(Assert.Single(Directory.GetFiles(installed, "*.nupkg")));
        Assert.Equal(Package(id).Sha256, sha);
        return new(id, Version, sha, "candidate-feed", $"packages/{id.ToLowerInvariant()}/{Version.ToLowerInvariant()}/Sdk/Sdk.props");
    }

    public void Record(string test, RestoreProof? restore = null, PublicDiagnostic? diagnostic = null)
    {
        var output = Environment.GetEnvironmentVariable("CADENZA_EVIDENCE_DIR");
        if (string.IsNullOrEmpty(output))
            return;
        Directory.CreateDirectory(output);
        using var stream = File.Open(Path.Combine(output, test + ".json"), FileMode.CreateNew);
        JsonSerializer.Serialize(stream, new
        {
            test,
            result = "passed",
            _candidate.Commit,
            _candidate.Version,
            _candidate.RunId,
            _candidate.RunAttempt,
            manifestSha256 = Hash(_manifestPath),
            os = OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsLinux() ? "Linux" : "macOS",
            restore,
            diagnostic
        }, JsonOptions);
    }

    public static async Task<string> ReadUntilAsync(Process process, Func<string, bool> isMatch, CancellationToken token)
    {
        while (await process.StandardOutput.ReadLineAsync(token) is { } line)
            if (isMatch(line))
                return line;
        throw new InvalidOperationException("Process stdout closed before the expected readiness signal.");
    }

    public static async Task StopAsync(Process process)
    {
        if (!process.HasExited)
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) when (process.HasExited) { }
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await process.WaitForExitAsync(timeout.Token);
        }
    }

    public static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private sealed record CandidateManifest(int SchemaVersion, string Version, string Commit, string RunId,
        int RunAttempt, CandidatePackage[] Packages);
    private sealed record CandidatePackage(string Id, string Version, string Commit, string File, string Sha256);
}

internal sealed record RestoreProof(string Id, string Version, string Sha256, string Source, string SdkProps);
internal sealed record PublicDiagnostic(string Scenario, string Basic, string Improved);
internal sealed record CommandResult(int ExitCode, string Output, string Error)
{
    public void AssertSuccess() => Assert.True(ExitCode == 0, $"Exit code {ExitCode}\n{Output}\n{Error}");
}

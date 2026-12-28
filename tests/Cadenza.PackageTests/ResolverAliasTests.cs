using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Microsoft.Build.Framework;

namespace Cadenza.PackageTests;

public sealed class ResolverAliasTests
{
    [Fact]
    public void AliasFixtureContainsStablePreviewAndMatchingPackageMetadata()
    {
        using var index = JsonDocument.Parse(Index());
        Assert.Equal(new[] { "1.0.9", "1.0.17", "1.1.0-preview.1" }, index.RootElement.GetProperty("versions").EnumerateArray().Select(v => v.GetString()));
        using var archive = new ZipArchive(new MemoryStream(Package()), ZipArchiveMode.Read);
        Assert.NotNull(archive.GetEntry("Sdk/Sdk.targets"));
        Assert.NotNull(archive.GetEntry("Cadenza.nuspec"));
    }

    [Fact]
    public void CandidateDistinguishesAliasDownloadCacheAndFailure()
    {
        using var trial = new TrialWorkspace();
        using var archive = ZipFile.OpenRead(trial.Archive("Cadenza.SdkResolver"));
        using var packageStream = archive.GetEntry("tools/net10.0/Cadenza.SdkResolver.dll")!.Open();
        using var buffer = new MemoryStream();
        packageStream.CopyTo(buffer);
        var type = Assembly.Load(buffer.ToArray()).GetType("Cadenza.SdkResolver.CadenzaSdkResolver", throwOnError: true)!;
        var fixture = new Feed();
        using var client = new HttpClient(fixture);
        var root = Path.Combine(trial.WorkingDirectory, "alias-cache");
        var ctor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, [typeof(HttpClient), typeof(string)]);
        Assert.NotNull(ctor);
        var resolver = Assert.IsAssignableFrom<SdkResolver>(ctor.Invoke([client, root]));
        var context = new ResolverContext();
        var factory = new ResolverResults();
        SdkResult? Resolve(string? version) => resolver.Resolve(new SdkReference("Cadenza", version, null), context, factory);

        Assert.Null(Resolve("1.0.15"));
        Assert.Empty(fixture.Requests);
        fixture.IndexResponse = () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        Assert.False(Resolve(null)!.Success);
        Assert.Contains("HttpRequestException", factory.Error);
        fixture.IndexResponse = () => throw new OperationCanceledException();
        Assert.False(Resolve("latest")!.Success);
        Assert.Contains("OperationCanceledException", factory.Error);
        fixture.IndexResponse = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"versions\":[]}") };
        Assert.False(Resolve("*")!.Success);
        fixture.IndexResponse = null;

        PublicDiagnostic? diagnostic = null;
        foreach (var bytes in new[] { "broken archive"u8.ToArray(), Package(id: "Cadenza.Web"),
            Package(version: "1.0.15"), Package(targets: false) })
        {
            fixture.Payload = bytes;
            Assert.False(Resolve(null)!.Success);
            if (factory.Error.Contains("has unexpected metadata or SDK files", StringComparison.Ordinal))
                diagnostic = new("resolver-unmatched-package", "SDK resolution failed", factory.Error);
            Assert.False(Directory.Exists(Path.Combine(root, ".cadenza-sdk-resolver", "cadenza", "1.0.17")));
            Assert.Empty(Directory.EnumerateDirectories(root, ".staging-*", SearchOption.AllDirectories));
        }

        fixture.Requests.Clear();
        var expectedBytes = Package();
        fixture.Payload = expectedBytes;
        foreach (var alias in new[] { null, "latest", "*" })
        {
            var result = Resolve(alias);
            Assert.True(result!.Success, factory.Error);
            Assert.Equal("1.0.17", result.Version);
            Assert.EndsWith(Path.Combine(".cadenza-sdk-resolver", "cadenza", "1.0.17", "Sdk"), result.Path);
            Assert.Equal(expectedBytes, File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(result.Path)!, "cadenza.1.0.17.nupkg")));
        }
        Assert.Equal(3, fixture.Requests.Count(url => url.EndsWith("/index.json", StringComparison.Ordinal)));
        Assert.Single(fixture.Requests, url => url.EndsWith("/cadenza.1.0.17.nupkg", StringComparison.Ordinal));
        Assert.All(fixture.Requests, url => Assert.StartsWith("https://api.nuget.org/v3-flatcontainer/cadenza/", url));

        var shared = Directory.CreateDirectory(Path.Combine(root, "cadenza", "1.0.17")).FullName;
        using (var sharedArchive = new ZipArchive(new MemoryStream(expectedBytes), ZipArchiveMode.Read)) sharedArchive.ExtractToDirectory(shared);
        File.WriteAllText(Path.Combine(shared, ".nupkg.metadata"), """{"source":"https://api.nuget.org/v3/index.json"}""");
        Assert.Equal(Path.Combine(shared, "Sdk"), Resolve(null)!.Path);
        Assert.Single(fixture.Requests, url => url.EndsWith(".nupkg", StringComparison.Ordinal));
        Assert.NotNull(diagnostic);
        trial.Record("resolver.aliases", diagnostic: diagnostic);
    }

    private static string Index() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "resolver", "index.json"));

    private static byte[] Package(string id = "Cadenza", string version = "1.0.17", bool targets = true)
    {
        using var bytes = new MemoryStream();
        using (var archive = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            Add("Sdk/Sdk.props", "<Project />");
            if (targets) Add("Sdk/Sdk.targets", "<Project />");
            Add("Cadenza.nuspec", $"<package><metadata><id>{id}</id><version>{version}</version></metadata></package>");
            void Add(string name, string text)
            {
                var entry = archive.CreateEntry(name);
                entry.LastWriteTime = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);
                using var stream = entry.Open();
                stream.Write(Encoding.UTF8.GetBytes(text));
            }
        }
        return bytes.ToArray();
    }

    private sealed class Feed : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];
        public byte[] Payload { get; set; } = Package();
        public Func<HttpResponseMessage>? IndexResponse { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.AbsoluteUri;
            Requests.Add(url);
            if (url.EndsWith("/index.json", StringComparison.Ordinal) && IndexResponse is not null)
                return Task.FromResult(IndexResponse());
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = url.EndsWith("/index.json", StringComparison.Ordinal) ? new StringContent(Index()) : new ByteArrayContent(Payload) });
        }
    }

    private sealed class ResolverContext : SdkResolverContext;

    private sealed class ResolverResults : SdkResultFactory
    {
        public string Error { get; private set; } = "";
        public override SdkResult IndicateSuccess(string path, string version, IEnumerable<string>? warnings = null) => new Result(path, version, true);
        public override SdkResult IndicateSuccess(string path, string version, IDictionary<string, string>? propertiesToAdd,
            IDictionary<string, SdkResultItem>? itemsToAdd, IEnumerable<string>? warnings = null) => new Result(path, version, true);
        public override SdkResult IndicateFailure(IEnumerable<string> errors, IEnumerable<string>? warnings = null)
        {
            Error = string.Join("; ", errors);
            return new Result("", "", false);
        }
    }

    private sealed class Result : SdkResult
    {
        public Result(string path, string version, bool success) { Path = path; Version = version; Success = success; }
    }
}

using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Xml.Linq;
using Microsoft.Build.Framework;

namespace Cadenza.SdkResolver;

/// <summary>
/// MSBuild SDK resolver that handles version-less or `@latest` references
/// to <c>Cadenza</c>, <c>Cadenza.Worker</c>, <c>Cadenza.Web</c>,
/// <c>Cadenza.Mcp</c>, etc. by querying nuget.org for the highest stable
/// version, ensuring the package is in the user's global packages folder,
/// and returning the path to the unpacked <c>Sdk/</c> directory.
///
/// Exact versions (e.g. <c>Cadenza@1.0.15</c>) are not handled here —
/// returning <c>null</c> defers to the bundled NuGet SDK resolver.
/// </summary>
internal sealed record VersionIndex([property: JsonPropertyName("versions")] string[]? Versions);

[JsonSerializable(typeof(VersionIndex))]
internal partial class VersionIndexJsonCtx : JsonSerializerContext { }

public sealed class CadenzaSdkResolver : Microsoft.Build.Framework.SdkResolver
{
    public override string Name => "Cadenza.SdkResolver";

    // The bundled NuGet resolver sits at priority 5500. Run before it so we
    // can pre-resolve `@latest` / empty versions; defer to it for concrete
    // versions by returning null.
    public override int Priority => 4500;

    private const string PublicFeed = "https://api.nuget.org/v3/index.json";
    private const string FlatContainer = "https://api.nuget.org/v3-flatcontainer/";
    private static readonly HttpClient PublicClient = CreateHttp();
    private readonly HttpClient _http;
    private readonly string? _packagesRoot;

    public CadenzaSdkResolver() : this(PublicClient, null) { }

    internal CadenzaSdkResolver(HttpClient http, string? packagesRoot)
    {
        _http = http;
        _packagesRoot = packagesRoot;
    }

    private static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Cadenza.SdkResolver");
        return c;
    }

    public override SdkResult? Resolve(SdkReference sdkReference, SdkResolverContext resolverContext, SdkResultFactory factory)
    {
        var name = sdkReference.Name;
        if (!IsCadenzaSdk(name) || !name.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_'))
            return null;

        var requested = sdkReference.Version;
        if (HasConcreteVersion(requested)) return null;

        try
        {
            var resolved = ResolveLatestStable(name);
            if (resolved is null)
                return factory.IndicateFailure(new[] { $"Cadenza.SdkResolver: could not query nuget.org for '{name}' latest version." });

            var (sdkPath, source) = EnsurePackageOnDisk(name, resolved);
            resolverContext.Logger?.LogMessage($"Cadenza.SdkResolver resolved {name} -> {resolved} ({source})", MessageImportance.Low);
            return factory.IndicateSuccess(sdkPath, resolved);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or InvalidDataException or
            UnauthorizedAccessException or JsonException or System.Xml.XmlException)
        {
            return factory.IndicateFailure(new[] { $"Cadenza.SdkResolver: could not resolve '{name}' from nuget.org ({ex.GetType().Name}): {ex.Message}" });
        }
    }

    // ─── matching ──────────────────────────────────────────────────────────

    private static bool IsCadenzaSdk(string name) =>
        name.Equals("Cadenza", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("Cadenza.", StringComparison.OrdinalIgnoreCase);

    private static bool HasConcreteVersion(string? v) =>
        !string.IsNullOrWhiteSpace(v) &&
        !v.Equals("latest", StringComparison.OrdinalIgnoreCase) &&
        v != "*";

    // ─── nuget.org queries via the v3 flat container ──────────────────────

    private string? ResolveLatestStable(string packageId)
    {
        var idLower = packageId.ToLowerInvariant();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var stream = _http.GetStreamAsync($"{FlatContainer}{idLower}/index.json", timeout.Token).GetAwaiter().GetResult();
        var index = JsonSerializer.DeserializeAsync(stream, VersionIndexJsonCtx.Default.VersionIndex, timeout.Token)
            .AsTask().GetAwaiter().GetResult();
        if (index?.Versions is null || index.Versions.Length == 0) return null;

        return index.Versions
            .Where(v => !v.Contains('-'))
            .Select(v => (Raw: v, Parsed: TryParseVersion(v)))
            .Where(t => t.Parsed is not null)
            .OrderByDescending(t => t.Parsed!)
            .Select(t => t.Raw)
            .FirstOrDefault();
    }

    private static Version? TryParseVersion(string raw)
    {
        var hyphen = raw.IndexOf('-');
        var core = hyphen >= 0 ? raw.Substring(0, hyphen) : raw;
        return Version.TryParse(core, out var v) ? v : null;
    }

    // ─── unpack into the user's global packages folder ────────────────────

    private (string Path, string Source) EnsurePackageOnDisk(string packageId, string version)
    {
        var globalPackages = _packagesRoot ?? GetGlobalPackagesFolder();
        var idLower = packageId.ToLowerInvariant();
        var shared = Path.Combine(globalPackages, idLower, version);
        if (HasSdk(shared) && ComesFromPublicFeed(shared) && HasMatchingNuspec(shared, packageId, version))
            return (Path.Combine(shared, "Sdk"), "NuGet.org package cache");

        // Publish alias downloads separately so a partially written directory cannot satisfy a NuGet restore.
        var parent = Directory.CreateDirectory(Path.Combine(globalPackages, ".cadenza-sdk-resolver", idLower)).FullName;
        var packageDir = Path.Combine(parent, version);
        var sdkDir = Path.Combine(packageDir, "Sdk");
        if (HasSdk(packageDir) && HasMatchingNuspec(packageDir, packageId, version))
            return (sdkDir, "Resolver cache");

        var stage = Directory.CreateDirectory(Path.Combine(parent, $".staging-{Guid.NewGuid():N}")).FullName;
        var archive = Path.Combine(stage, "download.nupkg");
        var unpacked = Path.Combine(stage, "package");

        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var url = $"{FlatContainer}{idLower}/{version}/{idLower}.{version}.nupkg";
            using (var src = _http.GetStreamAsync(url, timeout.Token).GetAwaiter().GetResult())
            using (var dst = File.Create(archive))
                src.CopyToAsync(dst, timeout.Token).GetAwaiter().GetResult();

            ZipFile.ExtractToDirectory(archive, unpacked);
            if (!HasSdk(unpacked) || !HasMatchingNuspec(unpacked, packageId, version))
                throw new InvalidDataException($"The package '{packageId}@{version}' has unexpected metadata or SDK files.");
            File.Move(archive, Path.Combine(unpacked, $"{idLower}.{version}.nupkg"));
            try { Directory.Move(unpacked, packageDir); }
            catch (IOException) when (HasSdk(packageDir) && HasMatchingNuspec(packageDir, packageId, version))
            {
                return (sdkDir, "Resolver cache");
            }
            return (sdkDir, "nuget.org flat container");
        }
        finally
        {
            Directory.Delete(stage, recursive: true);
        }
    }

    private static bool HasSdk(string folder) =>
        File.Exists(Path.Combine(folder, "Sdk", "Sdk.props")) && File.Exists(Path.Combine(folder, "Sdk", "Sdk.targets"));

    private static bool HasMatchingNuspec(string folder, string id, string version)
    {
        var files = Directory.EnumerateFiles(folder, "*.nuspec").Take(2).ToArray();
        if (files.Length != 1) return false;
        try
        {
            var root = XDocument.Load(files[0]).Root;
            var ns = root?.Name.Namespace ?? XNamespace.None;
            var metadata = root?.Element(ns + "metadata");
            return string.Equals(metadata?.Element(ns + "id")?.Value, id, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(metadata?.Element(ns + "version")?.Value, version, StringComparison.OrdinalIgnoreCase);
        }
        catch (System.Xml.XmlException) { return false; }
    }

    private static bool ComesFromPublicFeed(string folder)
    {
        var path = Path.Combine(folder, ".nupkg.metadata");
        if (!File.Exists(path)) return false;
        try
        {
            using var stream = File.OpenRead(path);
            using var metadata = JsonDocument.Parse(stream);
            return metadata.RootElement.ValueKind == JsonValueKind.Object && metadata.RootElement.TryGetProperty("source", out var source) &&
                source.ValueKind == JsonValueKind.String && string.Equals(source.GetString(), PublicFeed, StringComparison.OrdinalIgnoreCase);
        }
        catch (JsonException) { return false; }
    }

    private static string GetGlobalPackagesFolder()
    {
        var explicit_ = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        if (!string.IsNullOrEmpty(explicit_)) return explicit_;

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(home, ".nuget", "packages");
    }

}

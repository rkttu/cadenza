# Cadenza.Web

> Read this in [한국어](README.ko.md).

`Cadenza.Web` is the web / Minimal API variant of the Cadenza SDK family — a single-file scripting MSBuild SDK that wraps `Microsoft.NET.Sdk.Web`.

## Cadenza routes and NativeAOT

The default publish uses the runtime compiler. For NativeAOT, use direct `Web.App.MapGet` or `MapPost` calls at the script call site and register source-generated JSON types through `Web.Services` before accessing `Web.App`. The `Web.Get`, `Post`, and other delegate wrappers require dynamic request binding. Check the publish and executable result for the target RID and keep any trimming or native compiler diagnostics when reporting support.

## Quick start

Create an `api.cs` file:

```csharp
#!/usr/bin/env dotnet run
#:sdk Cadenza.Web@1.0.15

Get("/", () => "Hello from Cadenza.Web");
Get("/health", () => new { status = "ok", time = DateTime.UtcNow });

await Run();
```

Run iteratively:

```bash
dotnet run api.cs
```

Publish as a self-contained single binary:

```bash
dotnet publish api.cs -r linux-x64 -c Release
```

See the [project repository](https://github.com/rkttu/cadenza) for the full specification.

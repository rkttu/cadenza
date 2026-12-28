#Requires -Version 7.0
param(
    [Parameter(Mandatory)] [string] $PackageDirectory,
    [Parameter(Mandatory)] [string] $EvidenceDirectory
)

$ErrorActionPreference = 'Stop'
$env:CADENZA_CANDIDATE_DIR = (Resolve-Path -LiteralPath $PackageDirectory).Path
$env:CADENZA_PUBLISH_EVIDENCE_DIR = (New-Item -Path $EvidenceDirectory -ItemType Directory -Force).FullName
if ($IsWindows) {
    $linker = Get-Command link.exe -ErrorAction Stop
    $version = (Get-Item -LiteralPath $linker.Source).VersionInfo.FileVersion
    if (!$version -or !$env:VCToolsVersion) { throw 'Initialize the x64 Visual C++ build environment first.' }
    $toolchain = "MSVC $env:VCToolsVersion / link.exe $version"
} else {
    $toolchain = (clang --version | Select-Object -First 1)
    if ($LASTEXITCODE -or !$toolchain) { throw 'Could not identify the native toolchain.' }
    if ($IsMacOS) {
        $macSdk = xcrun --sdk macosx --show-sdk-version
        if ($LASTEXITCODE -or !$macSdk) { throw 'Could not identify the macOS SDK.' }
        $toolchain += " / macOS SDK $macSdk"
    }
}
Set-Content -LiteralPath (Join-Path $env:CADENZA_PUBLISH_EVIDENCE_DIR 'native-toolchain.txt') -Value $toolchain -Encoding utf8
$project = Join-Path $PSScriptRoot '../tests/Cadenza.PublishTests/Cadenza.PublishTests.csproj'
dotnet test $project --results-directory $env:CADENZA_PUBLISH_EVIDENCE_DIR --logger 'trx;LogFileName=publish.trx'
if ($LASTEXITCODE) { exit $LASTEXITCODE }

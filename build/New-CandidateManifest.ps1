#Requires -Version 7.0
param(
    [Parameter(Mandatory)] [string] $PackageDirectory,
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [ValidatePattern('^[0-9a-f]{40}$')] [string] $Commit,
    [Parameter(Mandatory)] [string] $RunId,
    [Parameter(Mandatory)] [ValidateRange(1, 2147483647)] [int] $RunAttempt,
    [switch] $Verify
)

$ErrorActionPreference = 'Stop'
$expectedIds = @('Cadenza', 'Cadenza.Agent', 'Cadenza.Mcp', 'Cadenza.SdkResolver',
    'Cadenza.Templates', 'Cadenza.Web', 'Cadenza.Worker')
$manifestPath = Join-Path $PackageDirectory 'candidate-manifest.json'
$archives = @(Get-ChildItem -LiteralPath $PackageDirectory -File -Filter '*.nupkg')
if ($archives.Count -ne $expectedIds.Count) {
    throw "Expected seven candidate archives, found $($archives.Count)."
}

$packagesById = @{}
foreach ($file in $archives) {
    $zip = [IO.Compression.ZipFile]::OpenRead($file.FullName)
    try {
        $entries = @($zip.Entries | Where-Object { $_.FullName -match '^[^/\\]+\.nuspec$' })
        if ($entries.Count -ne 1) { throw "Expected one root nuspec in $($file.Name)." }
        $reader = [IO.StreamReader]::new($entries[0].Open())
        try { [xml] $nuspec = $reader.ReadToEnd() } finally { $reader.Dispose() }
    } finally { $zip.Dispose() }

    $metadata = $nuspec.package.metadata
    $id = [string] $metadata.id
    if ($id -cnotin $expectedIds -or $packagesById.ContainsKey($id)) {
        throw "Unexpected or duplicate package ID '$id' in $($file.Name)."
    }
    if ($metadata.version -cne $Version -or $metadata.repository.commit -cne $Commit) {
        throw "Version or repository commit mismatch in $($file.Name)."
    }
    $packagesById[$id] = [ordered]@{
        id = $id
        version = $Version
        commit = $Commit
        file = $file.Name
        sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    }
}
$packages = @($expectedIds | ForEach-Object { $packagesById[$_] })

if ($Verify) {
    $record = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($record.schemaVersion -ne 1 -or $record.version -cne $Version -or $record.commit -cne $Commit -or
        $record.runId -cne $RunId -or $record.runAttempt -ne $RunAttempt -or
        !$record.dotnetSdk -or $record.workingTreeDirty -isnot [bool] -or @($record.packages).Count -ne $packages.Count) {
        throw 'Candidate manifest identity mismatch.'
    }
    for ($i = 0; $i -lt $packages.Count; $i++) {
        foreach ($field in $packages[$i].Keys) {
            if ($record.packages[$i].$field -cne $packages[$i][$field]) {
                throw "Candidate manifest mismatch for $($packages[$i].id): $field."
            }
        }
    }
} else {
    $checkout = git --no-optional-locks rev-parse HEAD
    if ($LASTEXITCODE -ne 0 -or $checkout -cne $Commit) { throw 'Pack commit differs from checkout HEAD.' }
    $changes = @(git --no-optional-locks status --porcelain --untracked-files=normal)
    if ($LASTEXITCODE -ne 0) { throw 'Could not inspect the candidate source tree.' }
    $sdk = dotnet --version
    if ($LASTEXITCODE -ne 0 -or !$sdk) { throw 'Could not determine the pack SDK.' }
    [ordered]@{
        schemaVersion = 1
        version = $Version
        commit = $Commit
        runId = $RunId
        runAttempt = $RunAttempt
        dotnetSdk = $sdk
        workingTreeDirty = $changes.Count -gt 0
        packages = $packages
    } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifestPath -Encoding utf8
}
Write-Output "Verified $($packages.Count) candidate packages for $Version at $Commit."

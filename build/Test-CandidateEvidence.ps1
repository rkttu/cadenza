#Requires -Version 7.0
param(
    [Parameter(Mandatory)] [string] $PackageDirectory,
    [Parameter(Mandatory)] [string] $EvidenceDirectory,
    [string[]] $OperatingSystems = @('Windows', 'Linux', 'macOS'),
    [string] $SummaryPath
)

$ErrorActionPreference = 'Stop'
$requiredSystems = @('Windows', 'Linux', 'macOS')
if (!$OperatingSystems.Count -or @($OperatingSystems | Select-Object -Unique).Count -ne $OperatingSystems.Count -or
    @($OperatingSystems | Where-Object { $_ -cnotin $requiredSystems }).Count) {
    throw 'Provide a non-empty, unique subset of Windows, Linux and macOS.'
}
$manifestPath = Join-Path $PackageDirectory 'candidate-manifest.json'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$identity = @{
    PackageDirectory = $PackageDirectory
    Version = $manifest.version
    Commit = $manifest.commit
    RunId = $manifest.runId
    RunAttempt = $manifest.runAttempt
    Verify = $true
}
& (Join-Path $PSScriptRoot 'New-CandidateManifest.ps1') @identity
$manifestHash = (Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash.ToLowerInvariant()
$sdkByTest = [ordered]@{
    'sdk.console' = 'Cadenza'
    'sdk.worker' = 'Cadenza.Worker'
    'sdk.web' = 'Cadenza.Web'
    'sdk.mcp' = 'Cadenza.Mcp'
    'sdk.agent' = 'Cadenza.Agent'
    'agent.chat-completions' = 'Cadenza.Agent'
    'agent.responses' = 'Cadenza.Agent'
    'templates' = 'Cadenza'
    'resolver' = 'Cadenza'
}
$expectedTests = @($sdkByTest.Keys) +
    @($sdkByTest.Keys | Where-Object { $_ -like 'sdk.*' } | ForEach-Object { "missing.$($sdkByTest[$_])" })
$minimumTests = @{ unit = 4; package = 14 }
$documentationMethods = @('PackageCountAndSdkPinsMatchTheRepository', 'PublishedAdaptersPointToExistingRepositoryPaths')
$results = @()
foreach ($os in $OperatingSystems) {
    $folder = Join-Path $EvidenceDirectory $os
    $runner = Get-Content -LiteralPath (Join-Path $folder 'runner.json') -Raw | ConvertFrom-Json
    if ($runner.os -cne $os -or !$runner.dotnetSdk -or !$runner.image) {
        throw "Missing runner metadata for $os."
    }
    $testFolder = Join-Path $folder 'checks'
    $rows = @(Get-ChildItem -LiteralPath $testFolder -Filter '*.json' -File)
    if ($rows.Count -ne $expectedTests.Count) { throw "Expected $($expectedTests.Count) proof records for $os." }
    foreach ($test in $expectedTests) {
        $row = Get-Content -LiteralPath (Join-Path $testFolder "$test.json") -Raw | ConvertFrom-Json
        if ($row.test -cne $test -or $row.os -cne $os -or $row.result -cne 'passed' -or
            $row.manifestSha256 -cne $manifestHash -or $row.commit -cne $manifest.commit -or
            $row.version -cne $manifest.version -or $row.runId -cne $manifest.runId -or
            $row.runAttempt -ne $manifest.runAttempt) {
            throw "Candidate evidence identity mismatch: $os / $test."
        }
        if ($sdkByTest.Contains($test)) {
            $id = $sdkByTest[$test]
            $package = $manifest.packages | Where-Object { $_.id -ceq $id }
            $expectedImport = "packages/$($id.ToLowerInvariant())/$($manifest.version.ToLowerInvariant())/Sdk/Sdk.props"
            if ($row.restore.id -cne $id -or $row.restore.version -cne $manifest.version -or
                $row.restore.sha256 -cne $package.sha256 -or $row.restore.source -cne 'candidate-feed' -or
                $row.restore.sdkProps -cne $expectedImport) {
                throw "Candidate restore evidence mismatch: $os / $test."
            }
        }
    }

    $trxResults = [ordered]@{}
    foreach ($suite in 'unit', 'package') {
        [xml] $trx = Get-Content -LiteralPath (Join-Path $folder "$suite.trx") -Raw
        $counters = $trx.TestRun.ResultSummary.Counters
        $entries = @($trx.TestRun.Results.UnitTestResult)
        $uniqueIds = @($entries.testId | Select-Object -Unique)
        if ([int] $counters.total -lt $minimumTests[$suite] -or [int] $counters.passed -ne [int] $counters.total -or
            [int] $counters.failed -ne 0 -or $entries.Count -ne [int] $counters.total -or
            $uniqueIds.Count -ne $entries.Count -or @($entries | Where-Object { $_.outcome -cne 'Passed' }).Count) {
            throw "The $suite suite did not pass completely on $os."
        }
        if ($suite -eq 'package') {
            $documentation = $trx.TestRun.TestDefinitions.UnitTest | Where-Object {
                $_.TestMethod.className -ceq 'Cadenza.PackageTests.DocumentationTests' -and $_.id -cin $uniqueIds
            }
            if (@($documentationMethods | Where-Object { $_ -cnotin $documentation.TestMethod.name }).Count) {
                throw "Missing passing documentation tests on $os."
            }
        }
        $trxResults[$suite] = [int] $counters.passed
    }
    $results += [ordered]@{ os = $os; dotnetSdk = $runner.dotnetSdk; image = $runner.image; tests = $trxResults }
}

$summary = [ordered]@{
    schemaVersion = 1
    version = $manifest.version
    commit = $manifest.commit
    runId = $manifest.runId
    runAttempt = $manifest.runAttempt
    manifestSha256 = $manifestHash
    workingTreeDirty = $manifest.workingTreeDirty
    completeMatrix = $OperatingSystems.Count -eq $requiredSystems.Count
    sdkCombinations = 5 * $OperatingSystems.Count
    agentApiChecks = 2 * $OperatingSystems.Count
    results = $results
}
if ($SummaryPath) {
    $summary | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $SummaryPath -Encoding utf8
}
$summary | ConvertTo-Json -Depth 5

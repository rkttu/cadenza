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
$stabilization = $manifest.version -match '^1\.0\.17(?:-|$)'
if ($stabilization) {
    $sdkByTest['prompt.console'] = 'Cadenza'
    $sdkByTest['prompt.worker'] = 'Cadenza.Worker'
    foreach ($test in 'agent.streaming', 'agent.history', 'agent.binding', 'agent.http-contract') {
        $sdkByTest[$test] = 'Cadenza.Agent'
    }
    $expectedTests += @('prompt.console', 'prompt.worker', 'agent.streaming', 'agent.history',
        'agent.binding', 'agent.http-contract', 'resolver.aliases')
    $minimumTests = @{ unit = 13; package = 22 }
}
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
    $result = [ordered]@{ os = $os; dotnetSdk = $runner.dotnetSdk; image = $runner.image; tests = $trxResults }
    if ($stabilization) {
        $rid = @{ Windows = 'win-x64'; Linux = 'linux-x64'; macOS = 'osx-arm64' }[$os]
        $publish = Get-Content -LiteralPath (Join-Path $folder 'publish-matrix.json') -Raw | ConvertFrom-Json
        if ($runner.rid -cne $rid -or $publish.rid -cne $rid -or $publish.os -cne $os -or
            $publish.manifestSha256 -cne $manifestHash -or @($publish.rows).Count -ne 12) {
            throw "Incomplete or mismatched publish evidence for $os / $rid."
        }
        $publishFixtures = [ordered]@{
            console = 'Cadenza'; worker = 'Cadenza.Worker'; web = 'Cadenza.Web'
            'aot/web-generated' = 'Cadenza.Web'; mcp = 'Cadenza.Mcp'; agent = 'Cadenza.Agent'
        }
        foreach ($fixture in $publishFixtures.Keys) {
            foreach ($mode in 'default', 'native-aot') {
                $match = @($publish.rows | Where-Object { $_.fixture -ceq $fixture -and $_.mode -ceq $mode })
                if ($match.Count -ne 1 -or $match[0].sdk -cne $publishFixtures[$fixture] -or !$match[0].reason) {
                    throw "Missing or duplicate publish case: $os / $fixture / $mode."
                }
                $row = $match[0]
                $unsupported = $mode -ceq 'native-aot' -and $fixture -cin @('web', 'mcp', 'agent') -and
                    $row.status -ceq 'unsupported' -and @($row.warnings | Where-Object { $_ -match '^IL[23]\d+' }).Count -gt 0
                if (!$unsupported -and ($row.status -cne 'passed' -or $row.executed -ne $true -or $row.exitCode -ne 0)) {
                    throw "Publish case did not pass or establish an expected unsupported path: $os / $fixture / $mode."
                }
                $log = Join-Path $folder "$(($fixture -replace '/', '-'))-$mode.log"
                $logText = Get-Content -LiteralPath $log -Raw
                $aotCodes = @($row.warnings | Where-Object { $_ -cmatch '^IL[23]\d{3}$' })
                if ($row.exitCode -ne 0 -or
                    ($row.executed -and ($logText -cnotmatch '(?m)^Executable SHA-256: [0-9a-f]{64}\r?$' -or
                        $logText -cnotmatch '(?m)^Smoke passed\.\r?$')) -or
                    ($unsupported -and (!$aotCodes.Count -or
                        !($aotCodes | Where-Object { $logText -match "\bwarning\s+$_\b" }) -or
                        (!$row.executed -and $logText -cnotmatch '(?m)^Executable smoke test:')))) {
                    throw "Publish log does not support the recorded result: $os / $fixture / $mode."
                }
            }
        }
        [xml] $publishTrx = Get-Content -LiteralPath (Join-Path $folder 'publish.trx') -Raw
        $publishCounters = $publishTrx.TestRun.ResultSummary.Counters
        if ($publishCounters.total -ne 1 -or $publishCounters.passed -ne 1 -or $publishCounters.failed -ne 0) {
            throw "Publish matrix test did not pass on $os."
        }
        $result['rid'] = $rid
        $toolchain = (Get-Content -LiteralPath (Join-Path $folder 'native-toolchain.txt') -Raw).Trim()
        if (!$toolchain) { throw "Missing native toolchain version on $os." }
        $result['nativeToolchain'] = $toolchain
        $result['publish'] = $publish.rows
    }
    $results += $result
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

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

function Assert-Equal($Label, $Actual, $Expected) {
    if ($Actual -cne $Expected) {
        throw "$Label expected [$Expected], got [$Actual]."
    }
}

$cases = @(
    @{ Service = 'payments'; Failed = 1; Decision = 'blocked'; Code = 1 }
    @{ Service = 'payments'; Failed = 0; Decision = 'allow'; Code = 0 }
    @{ Service = 'billing'; Failed = 1; Decision = 'allow'; Code = 0 }
)
foreach ($case in $cases) {
    $name = $case.Service
    $count = $case.Failed
    $expected = $case.Decision

    $console = dotnet run --file ./check.cs --no-build -- $name $count 2
    Assert-Equal 'Console exit' $LASTEXITCODE $case.Code
    Assert-Equal 'Console output' $console "${name}: $expected"

    $worker = dotnet run --file ./worker.cs --no-build -- --once $name $count 2
    Assert-Equal 'Worker exit' $LASTEXITCODE 0
    if ($worker -notcontains "tick ${name}: $expected" -or $worker -notcontains 'worker-cleaned') {
        throw "Worker did not report the decision and cleanup for ${name}/$count."
    }

    $json = ConvertTo-Json -InputObject @{ service = $name; failed = $count; limit = 2 } -Compress
    $web = Invoke-WebRequest 'http://127.0.0.1:18765/checks' -Method Post -ContentType 'application/json' -Body $json
    Assert-Equal 'Web status' $web.StatusCode 200
    Assert-Equal 'Web decision' (ConvertFrom-Json -InputObject $web.Content).decision $expected

    $mcp = pwsh -NoProfile -File ./mcp-client.ps1 -Service $name -Failed $count
    Assert-Equal 'MCP client exit' $LASTEXITCODE 0
    if ($mcp -notcontains "decision: $expected") { throw "MCP result differed for ${name}/$count." }

    $agent = pwsh -NoProfile -File ./agent-client.ps1 -InputText "$name|$count|2"
    Assert-Equal 'Agent client exit' $LASTEXITCODE 0
    if ($agent -notcontains "chat: tool:$expected") { throw "Agent result differed for ${name}/$count." }

    "PASS ${name}/$count => $expected (Console, Worker, Web, MCP, Agent)"
}

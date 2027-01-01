param(
    [string]$Service = 'billing',
    [int]$Failed = 2,
    [int]$Limit = 2
)
$ErrorActionPreference = 'Stop'
$start = [Diagnostics.ProcessStartInfo]::new('dotnet')
$start.UseShellExecute = $false
$start.WorkingDirectory = $PSScriptRoot
$start.RedirectStandardInput = $true
$start.RedirectStandardOutput = $true
$start.RedirectStandardError = $true
$start.StandardInputEncoding = [Text.UTF8Encoding]::new($false)
$start.StandardOutputEncoding = [Text.Encoding]::UTF8
$start.Environment['DOTNET_NOLOGO'] = '1'
foreach ($argument in @('run', '--file', './mcp.cs', '--no-build')) {
    $start.ArgumentList.Add($argument)
}
$process = [Diagnostics.Process]::Start($start)
$diagnostics = $process.StandardError.ReadToEndAsync()

function Send-Frame($Frame) {
    $json = ConvertTo-Json -InputObject $Frame -Compress -Depth 12
    $process.StandardInput.WriteLine($json)
    $process.StandardInput.Flush()
}

function Invoke-Frame($Id, $Method, $Params) {
    Send-Frame @{ jsonrpc = '2.0'; id = $Id; method = $Method; params = $Params }
    $pending = $process.StandardOutput.ReadLineAsync()
    $line = $pending.WaitAsync([TimeSpan]::FromSeconds(20)).GetAwaiter().GetResult()
    if ($null -eq $line) { throw "MCP closed stdout before replying to $Method." }
    $reply = ConvertFrom-Json -InputObject $line
    if ($reply.id -ne $Id) { throw "Unexpected MCP reply to $Method." }
    $reply
}

try {
    $init = Invoke-Frame 1 'initialize' @{
        protocolVersion = '2025-11-25'
        capabilities = @{}
        clientInfo = @{ name = 'deployment-lab'; version = '1' }
    }
    if ($init.result.protocolVersion -ne '2025-11-25') { throw 'MCP protocol negotiation failed.' }
    "protocol: $($init.result.protocolVersion)"
    Send-Frame @{ jsonrpc = '2.0'; method = 'notifications/initialized' }

    $list = Invoke-Frame 2 'tools/list' @{}
    $tool = $list.result.tools | Where-Object name -eq 'deploy_check'
    if ($null -eq $tool) { throw 'deploy_check was not listed.' }
    "tool: $($tool.name)"
    "fields: $($tool.inputSchema.properties.PSObject.Properties.Name -join ', ')"

    $call = Invoke-Frame 3 'tools/call' @{
        name = 'deploy_check'
        arguments = @{ service = $Service; failed = $Failed; limit = $Limit }
    }
    if ($call.error -or $call.result.isError) { throw 'The valid MCP call failed.' }
    "decision: $($call.result.content[0].text)"

    $bad = Invoke-Frame 4 'tools/call' @{
        name = 'deploy_check'
        arguments = @{ service = $Service; failed = 'two'; limit = $Limit }
    }
    if ($bad.error) {
        "invalid argument: rpc-error $($bad.error.code)"
    }
    elseif ($bad.result.isError) {
        'invalid argument: tool-error'
    }
    else {
        throw 'The MCP call should reject a non-numeric count.'
    }
}
finally {
    $process.StandardInput.Close()
    $closed = $process.WaitForExit(5000)
    if (-not $closed) {
        $process.Kill($true)
        $process.WaitForExit()
    }
    $log = $diagnostics.GetAwaiter().GetResult()
    if ($process.ExitCode -ne 0 -and $log) { Write-Warning $log.Trim() }
    "stdio closed: $closed"
    $process.Dispose()
}

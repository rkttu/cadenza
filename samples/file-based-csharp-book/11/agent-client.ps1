param(
    [string]$InputText = 'billing|2|2',
    [string]$Base = 'http://127.0.0.1:18766'
)
$ErrorActionPreference = 'Stop'
function Send-AgentRequest($Path, $Payload) {
    $json = ConvertTo-Json -InputObject $Payload -Compress -Depth 12
    Invoke-RestMethod "$Base/$Path" -Method Post -ContentType 'application/json' -Body $json
}

$chat = Send-AgentRequest 'v1/chat/completions' @{
    model = 'deployment-lab'; stream = $false
    messages = @(@{ role = 'user'; content = $InputText })
}
"chat: $($chat.choices[0].message.content)"

$request = @{ model = 'deployment-lab'; input = $InputText; stream = $false }
$responses = Send-AgentRequest 'v1/responses' $request
"responses: $($responses.output[0].content[0].text)"

if ($responses.output[0].content[0].text -eq 'tool-unavailable') {
    $request.tools = @(@{
        type = 'function'; name = 'deploy_check'; description = 'Check one service.'
        parameters = @{
            type = 'object'
            properties = @{
                service = @{ type = 'string' }
                failed = @{ type = 'integer' }
                limit = @{ type = 'integer' }
            }
            required = @('service', 'failed', 'limit')
        }
    })
    $forwarded = Send-AgentRequest 'v1/responses' $request
    $call = $forwarded.output[0]
    "responses with schema: $($call.type) $($call.name)"
}

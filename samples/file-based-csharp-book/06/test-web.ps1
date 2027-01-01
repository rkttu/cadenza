$base = 'http://127.0.0.1:18765'
(Invoke-WebRequest "$base/health").Content
$requests = @(
    '{"service":"billing","failed":2,"limit":2}'
    '{"service":"billing","failed":3,"limit":2}'
    '{"service":"billing","failed":2}'
    '{"service":"billing","failed":-1,"limit":2}'
    '{"service":"billing","failed":"two","limit":2}'
)
foreach ($body in $requests) {
    $response = Invoke-WebRequest "$base/checks" -Method Post -ContentType 'application/json' -Body $body -SkipHttpErrorCheck
    "$($response.StatusCode) $($response.Content)".Trim()
}

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

$cases = @(
    @{ Name = 'below'; Args = @('billing', '1', '2'); Code = 0; Out = 'billing: allow'; Err = '' }
    @{ Name = 'boundary'; Args = @('billing', '2', '2'); Code = 0; Out = 'billing: allow'; Err = '' }
    @{ Name = 'above'; Args = @('billing', '3', '2'); Code = 1; Out = 'billing: blocked'; Err = '' }
    @{ Name = 'zero'; Args = @('billing', '0', '0'); Code = 0; Out = 'billing: allow'; Err = '' }
    @{ Name = 'missing'; Args = @('billing', '2'); Code = 2; Out = ''; Err = 'missing-argument' }
    @{ Name = 'negative'; Args = @('billing', '-1', '2'); Code = 2; Out = ''; Err = 'negative-count' }
    @{ Name = 'overflow'; Args = @('billing', '2147483648', '2'); Code = 2; Out = ''; Err = 'invalid-count' }
    @{ Name = 'empty limit'; Args = @('billing', '2', ''); Code = 2; Out = ''; Err = 'missing-limit' }
)
$stderrFile = New-TemporaryFile
try {
    foreach ($case in $cases) {
        $appArgs = $case.Args
        $stdout = (dotnet run --file ./check.cs -- @appArgs 2> $stderrFile.FullName | Out-String).Trim()
        $exitCode = $LASTEXITCODE
        $stderr = ([IO.File]::ReadAllText($stderrFile.FullName)).Trim()
        if ($exitCode -ne $case.Code -or $stdout -cne $case.Out -or $stderr -cne $case.Err) {
            throw "$($case.Name) failed. exit=$exitCode stdout=[$stdout] stderr=[$stderr]"
        }
        "PASS $($case.Name)"
    }
}
finally {
    Remove-Item -LiteralPath $stderrFile.FullName
}

# 13. 같은 배포 규칙을 다섯 가지 방식으로 검증하기

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528875)

이 폴더의 [DeployPolicy.cs](DeployPolicy.cs)는 12장의 **최종 수정안**입니다. [콘솔](check.cs), [Worker](worker.cs), [Web](web.cs), [MCP](mcp.cs), [Agent](agent.cs)가 이 파일을 컴파일에 포함합니다. [MCP 클라이언트](mcp-client.ps1)와 [Agent 클라이언트](agent-client.ps1)도 같은 폴더에 둡니다.

## 다섯 앱 빌드

이 폴더에서 현재 판단 함수가 포함되도록 다섯 앱을 다시 빌드합니다. 이전 장의 Web 또는 Agent가 실행 중이라면 먼저 해당 창에서 Ctrl+C를 누릅니다.

```powershell
foreach ($app in @('check', 'worker', 'mcp', 'web', 'agent')) {
    dotnet build "./$app.cs" --no-incremental --nologo --tl:off
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $app" }
}
```

## 로컬 Web 실행

첫 번째 PowerShell 창을 이 폴더에서 열고 Web 서버를 시작합니다. `http://127.0.0.1:18765`가 나타나면 창을 유지합니다.

```powershell
dotnet run --file ./web.cs --no-build
```

## 로컬 Agent 실행

두 번째 창에서 Agent를 시작합니다. `http://127.0.0.1:18766`이 나타나면 창을 유지합니다. 모델 대역이 준비된 형식의 입력을 해석합니다.

```powershell
dotnet run --file ./agent.cs --no-build
```

## 다섯 진입점의 판단 확인

세 번째 창을 같은 폴더에서 열고 [test-entrypoints.ps1](test-entrypoints.ps1)을 실행합니다. 한도 2에서 `payments/1 => blocked`, `payments/0 => allow`, `billing/1 => allow`에 대해 각각 다섯 진입점을 검사합니다. 세 줄의 `PASS`가 곧 판단 결과 비교 15건을 뜻합니다. 검사를 마치면 서버 창 두 곳에서 Ctrl+C를 누릅니다.

```powershell
pwsh -NoProfile -File ./test-entrypoints.ps1
```

## 원본과 최종 시작 상태 복구

[원본](variants/DeployPolicy.original.cs)을 적용하면 같은 `payments 1 2` 입력에 `payments: allow`와 0을 반환합니다. [최종 정책](variants/DeployPolicy.fixed.cs)을 다시 적용하면 이 장의 시작 상태로 돌아가며 `payments: blocked`와 1을 반환합니다. 다섯 앱 전체를 다시 확인할 때는 위 빌드 명령부터 실행합니다.

```powershell
Copy-Item ./variants/DeployPolicy.original.cs ./DeployPolicy.cs
dotnet clean ./check.cs
dotnet run --file ./check.cs -- payments 1 2
$LASTEXITCODE
Copy-Item ./variants/DeployPolicy.fixed.cs ./DeployPolicy.cs
dotnet clean ./check.cs
dotnet run --file ./check.cs -- payments 1 2
$LASTEXITCODE
```

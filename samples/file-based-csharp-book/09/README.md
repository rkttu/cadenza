# 09. Cadenza.Worker로 점검을 반복하고 안전하게 종료하기

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528871)

[worker.cs](worker.cs)와 [DeployPolicy.cs](DeployPolicy.cs)로 시작합니다. Worker는 1초 간격으로 판단을 호출합니다. `--once`는 첫 점검 뒤 호스트에 종료를 요청합니다.

```powershell
dotnet run --file ./worker.cs -- --once billing 2 2
$LASTEXITCODE
```

`tick billing: allow`가 한 번 나오고 `worker-cancelled`, `worker-cleaned`, 코드 0이 이어집니다. 숫자 자리에 `two`를 전달하면 사용법을 표준 오류로 출력하고 코드 2를 반환합니다.

## 반복 실행과 취소

아래 명령에서 `tick billing: blocked`가 두 번 이상 나타난 뒤 Ctrl+C를 누릅니다. 취소와 정리 메시지가 표시되고 PowerShell 프롬프트가 돌아옵니다.

```powershell
dotnet run --file ./worker.cs -- billing 3 2
```

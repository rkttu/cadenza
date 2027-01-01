# 11. Cadenza.Agent에서 도구 호출과 실행 구분하기

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528873)

[agent.cs](agent.cs)는 [판단 함수](DeployPolicy.cs)를 도구로 등록하고 결정형 모델 대역을 연결합니다. 외부 모델 호출 없이 루프백 HTTP와 C# 도구가 동작하는 과정을 확인합니다. 같은 폴더의 PowerShell 창에서 서버를 실행합니다.

```powershell
dotnet run --file ./agent.cs
```

## Chat Completions와 Responses 비교

`http://127.0.0.1:18766`에서 수신을 시작하면 두 번째 PowerShell 창을 같은 폴더에서 열고 [클라이언트](agent-client.ps1)를 실행합니다.

```powershell
pwsh -NoProfile -File ./agent-client.ps1
pwsh -NoProfile -File ./agent-client.ps1 -InputText 'billing|two|2'
```

정상 입력에는 `chat: tool:allow`, `responses: tool-unavailable`, `responses with schema: function_call deploy_check`가 나옵니다. 서버는 Chat Completions 요청에서만 `deploy_check: allow`를 기록합니다. 잘못된 입력에는 두 경로 모두 `input-error: use SERVICE|FAILED|LIMIT`를 반환합니다. 확인 후 서버 창에서 Ctrl+C를 누릅니다.

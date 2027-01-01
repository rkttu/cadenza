# 10. Cadenza.Mcp로 점검 도구를 등록하고 호출하기

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528872)

[mcp.cs](mcp.cs)는 [판단 함수](DeployPolicy.cs)를 호출하는 `deploy_check`를 등록합니다. [mcp-client.ps1](mcp-client.ps1)이 서버를 자식 프로세스로 시작하고 표준 입출력으로 JSON-RPC를 교환합니다. 서버를 별도 창에서 띄우지 않고 먼저 빌드합니다.

```powershell
dotnet build ./mcp.cs --nologo --tl:off
pwsh -NoProfile -File ./mcp-client.ps1
pwsh -NoProfile -File ./mcp-client.ps1 -Failed 3
```

프로토콜 버전 `2025-11-25`와 도구 이름, 입력 필드 `service, failed, limit`가 나타납니다. 첫 실행은 `allow`, 두 번째는 `blocked`입니다. 두 실행 모두 문자열 `two`의 호출 오류 `invalid argument: tool-error`와 `stdio closed: True`를 보여 줍니다. JSON을 읽는 데 실패하면 빌드 여부와 서버의 표준 출력에 일반 로그를 쓰는 코드가 있는지 확인합니다.

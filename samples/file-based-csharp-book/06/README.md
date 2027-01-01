# 06. Cadenza Web으로 배포 가능 여부 조회하기

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528855)

[web.cs](web.cs)가 같은 폴더의 [판단 함수](DeployPolicy.cs)를 사용합니다. 이 폴더에서 서버를 실행하고 `http://127.0.0.1:18765`에 수신을 시작한 것을 확인합니다.

```powershell
dotnet run --file ./web.cs
```

## HTTP 결과 확인

두 번째 PowerShell 창을 같은 폴더에서 열고 [요청 스크립트](test-web.ps1)를 실행합니다.

```powershell
pwsh -NoProfile -File ./test-web.ps1
```

`ready` 다음에 한도와 같을 때 200과 `allow`, 초과할 때 200과 `blocked`가 나옵니다. 한도 누락은 400과 `missing-limit`, 음수는 400과 `negative-count`를 받습니다. 숫자 대신 `two`를 보내면 ASP.NET Core가 판단 함수를 호출하기 전에 400을 반환합니다. 검사를 마치면 서버 창에서 Ctrl+C를 누릅니다.

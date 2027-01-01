# 04. Cadenza Prompt로 대화형 입력과 CI 자동화 지원하기

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528853)

[check.cs](check.cs)는 03장에 `--prompt` 분기를 추가한 완성 파일입니다. 실습용 PowerShell 창에서 명령을 실행하고 `billing`, `2`, `2`를 한 줄씩 입력합니다. 세 질문이 나타나고 `billing: allow`를 표시합니다.

```powershell
dotnet run --file ./check.cs -- --prompt
```

## CI 입력과 필수 값 누락

아래 명령의 첫 실행에서는 환경 변수에서 답을 읽고 `billing: allow`와 0을 출력합니다. 한도를 지운 다음 실행은 `CADENZA_PROMPT_ALLOWED_LIMIT`가 들어간 오류와 2를 반환합니다. 명령은 실습 창의 환경 변수를 설정하고 끝에서 해제합니다.

```powershell
$env:CI = 'true'
$env:CADENZA_PROMPT_SERVICE_NAME = 'billing'
$env:CADENZA_PROMPT_FAILED_COUNT = '2'
$env:CADENZA_PROMPT_ALLOWED_LIMIT = '2'
dotnet run --file ./check.cs -- --prompt
$LASTEXITCODE
Remove-Item Env:CADENZA_PROMPT_ALLOWED_LIMIT
dotnet run --file ./check.cs -- --prompt
$LASTEXITCODE
Remove-Item Env:CADENZA_PROMPT_SERVICE_NAME, Env:CADENZA_PROMPT_FAILED_COUNT, Env:CI
```

대화형 실행에서 질문이 생략되면 같은 이름의 응답 환경 변수와 `CI`, `GITHUB_ACTIONS`, `TF_BUILD`, `BUILDKITE`, `CIRCLECI`가 남아 있는지 확인합니다.

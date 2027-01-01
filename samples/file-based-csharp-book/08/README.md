# 08. AI가 제안한 수정안에서 경계값 오류 찾기

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528857)

[check.cs](check.cs), [DeployPolicy.cs](DeployPolicy.cs), [test-check.ps1](test-check.ps1)은 07장의 파일 기반 앱과 같습니다. [수정안](variants/DeployPolicy.exclusive.cs)은 `failed <= limit`를 `failed < limit`로 바꾼 완성 파일입니다. 실습에서는 준비한 수정안을 적용합니다.

## 의도적인 실패

첫 검사는 여덟 사례가 모두 통과합니다. 원본을 `obj`에 보관하고 수정안을 적용하면 `below`는 통과하고 `boundary`는 `billing: blocked`와 코드 1을 반환해 검사에 실패합니다.

```powershell
pwsh -NoProfile -File ./test-check.ps1
New-Item -ItemType Directory -Path ./obj -Force | Out-Null
Copy-Item ./DeployPolicy.cs ./obj/DeployPolicy.before
Copy-Item ./variants/DeployPolicy.exclusive.cs ./DeployPolicy.cs
dotnet clean ./check.cs
pwsh -NoProfile -File ./test-check.ps1
```

## 원본 복구와 재검사

백업 파일을 복사한 뒤 빌드 산출물을 정리합니다. 복사 과정에서 원본의 수정 시각을 보존하면 증분 빌드가 이전 실행 파일을 재사용할 수 있습니다. 복구 후 여덟 줄의 `PASS`를 확인합니다.

```powershell
Copy-Item ./obj/DeployPolicy.before ./DeployPolicy.cs
dotnet clean ./check.cs
pwsh -NoProfile -File ./test-check.ps1
```

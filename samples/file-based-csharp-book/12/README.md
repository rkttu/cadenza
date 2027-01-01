# 12. AI와 함께 배포 규칙을 바꾸는 법

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528874)

이 폴더의 [DeployPolicy.cs](DeployPolicy.cs)는 결제 서비스에도 사용자 한도를 적용하는 원본입니다. 요구사항은 `payments`의 실패 한도를 0으로 제한하는 것입니다. 서비스 이름의 대소문자와 앞뒤 공백을 무시하고 입력 오류 처리 순서는 유지합니다. [policy-tests.cs](policy-tests.cs)가 기대 동작을 검사합니다. AI에게 보낼 요청문은 위키독스 본문에 있고, 여기서는 준비한 수정안을 차례대로 실행합니다.

## 원본의 실패 두 건

아래 명령은 `payments-cap`과 `payments-normalized`에서 실패하고 종료 코드 1을 반환합니다. [원본 파일](variants/DeployPolicy.original.cs)을 따로 보관했습니다.

```powershell
dotnet run --file ./policy-tests.cs
$LASTEXITCODE
```

## 첫 수정안의 실패 한 건

[첫 수정안](variants/DeployPolicy.untrimmed.cs)은 `payments` 문자열을 그대로 비교합니다. 앞뒤 공백과 대문자가 들어간 `payments-normalized`만 실패하고 종료 코드 1을 반환합니다. 반려할 때는 이 입력과 기대 결과 `blocked`를 전달합니다.

```powershell
Copy-Item ./variants/DeployPolicy.untrimmed.cs ./DeployPolicy.cs
dotnet clean ./policy-tests.cs
dotnet run --file ./policy-tests.cs
$LASTEXITCODE
```

## 채택한 수정안의 통과 여섯 건

[최종 수정안](variants/DeployPolicy.fixed.cs)은 `Trim()`과 `OrdinalIgnoreCase`를 적용합니다. 여섯 사례가 통과하고 코드 0을 반환합니다. 13장에는 같은 최종 정책을 미리 적용했습니다.

```powershell
Copy-Item ./variants/DeployPolicy.fixed.cs ./DeployPolicy.cs
dotnet clean ./policy-tests.cs
dotnet run --file ./policy-tests.cs
$LASTEXITCODE
```

## 원본 복구

다음 명령으로 원래 시작 상태를 복구합니다. 최초 요구사항 검사를 다시 실행하면 결제 규칙 사례 두 건이 원래대로 실패합니다.

```powershell
Copy-Item ./variants/DeployPolicy.original.cs ./DeployPolicy.cs
dotnet clean ./policy-tests.cs
```

# 03. 명령행 인수와 종료 코드로 결과 주고받기

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528852)

[check.cs](check.cs)는 02장의 판단 함수 앞에 인수 처리를 붙인 완성 파일입니다. 서비스 이름, 실패 건수, 허용 한도 순으로 받습니다.

```powershell
dotnet run --file ./check.cs -- billing 2 2
$LASTEXITCODE
dotnet run --file ./check.cs -- billing 3 2
$LASTEXITCODE
dotnet run --file ./check.cs -- billing 2
$LASTEXITCODE
dotnet run --file ./check.cs -- billing -1 2
$LASTEXITCODE
dotnet run --file ./check.cs -- billing 2147483648 2
$LASTEXITCODE
```

정상 판단은 표준 출력에서 읽습니다. `billing: allow`는 0, `billing: blocked`는 1을 반환합니다. 나머지 세 실행은 표준 오류에 각각 `missing-argument`, `negative-count`, `invalid-count`를 기록하고 종료 코드 2를 반환합니다.

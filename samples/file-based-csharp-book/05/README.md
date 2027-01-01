# 05. 콘솔과 웹에서 함께 쓸 판단 함수 분리하기

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528854)

[check.cs](check.cs)는 `#:include ./DeployPolicy.cs`로 [판단 함수](DeployPolicy.cs)를 포함합니다. 두 파일을 같은 폴더에 둔 상태에서 실행합니다.

```powershell
dotnet run --file ./check.cs -- billing 2 2
$LASTEXITCODE
dotnet run --file ./check.cs -- billing 3 2
$LASTEXITCODE
```

출력과 종료 코드는 각각 `billing: allow`와 0, `billing: blocked`와 1입니다. `check.cs`에서 `#:include` 줄을 잠시 지우면 `DeployPolicy`를 찾을 수 없다는 `CS0103`이 나옵니다. 지시문을 원래 위치에 넣고 같은 명령을 다시 실행합니다.

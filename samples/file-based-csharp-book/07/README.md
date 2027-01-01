# 07. 회귀 검사와 실행 파일 배포, 프로젝트 전환

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528856)

[check.cs](check.cs)와 [DeployPolicy.cs](DeployPolicy.cs)는 05장 상태입니다. [test-check.ps1](test-check.ps1)은 표준 출력과 표준 오류, 종료 코드를 비교합니다.

```powershell
pwsh -NoProfile -File ./test-check.ps1
```

`PASS below`부터 `PASS empty limit`까지 여덟 줄을 확인합니다. 아래 실습에서 생성하는 배포본과 변환 사본은 `obj` 밑에 둡니다.

## Windows x64 로컬 배포본

다음 명령은 자체 포함 실행 파일을 로컬에 만듭니다. 첫 입력은 `billing: allow`와 0, 두 번째는 `billing: blocked`와 1을 반환합니다.

```powershell
dotnet publish ./check.cs -c Release -r win-x64 --self-contained -o ./obj/out-win-x64
./obj/out-win-x64/check.exe billing 2 2
$LASTEXITCODE
./obj/out-win-x64/check.exe billing 3 2
$LASTEXITCODE
```

## 자동 변환의 중복 정의 재현

변환 명령은 한 번 실행합니다. .NET SDK 10.0.405와 Cadenza 1.0.17에서 변환은 성공하지만 생성한 프로젝트의 첫 실행은 `CS0101` 또는 `CS0111`로 실패합니다. 변환 도구가 복사한 Cadenza 소스와 SDK가 가져오는 소스가 겹칩니다. 변환을 반복하려면 출력 폴더를 새 이름으로 바꿉니다.

```powershell
dotnet project convert ./check.cs -o ./obj/convert-demo
dotnet run --project ./obj/convert-demo/check.csproj -- billing 2 2
```

## 컴파일 항목을 지정한 수정본

[수정한 프로젝트 파일](project-ready/check.csproj)을 변환 사본에 적용합니다. 진입점과 판단 파일을 직접 지정하므로 복사된 Cadenza 소스는 컴파일 목록에서 빠집니다. 이제 한도와 같은 입력은 `billing: allow`와 0, 초과 입력은 `billing: blocked`와 1을 반환합니다.

```powershell
Copy-Item ./project-ready/check.csproj ./obj/convert-demo/check.csproj
dotnet run --project ./obj/convert-demo/check.csproj -- billing 2 2
$LASTEXITCODE
dotnet run --project ./obj/convert-demo/check.csproj -- billing 3 2
$LASTEXITCODE
```

변환 도구를 거치지 않으려면 작성한 소스 두 개와 수정한 프로젝트 파일만 넣은 [완성 프로젝트](project-ready/)를 바로 실행할 수 있습니다.

```powershell
dotnet run --project ./project-ready/check.csproj -- billing 2 2
```

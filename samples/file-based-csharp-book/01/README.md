# 01. C# 파일 하나로 시작하는 배포 전 점검

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528850)

[probe.cs](probe.cs)는 Cadenza 1.0.17 콘솔 SDK를 선택하고 현재 진입점 파일 이름을 출력합니다. 같은 상위 폴더의 [global.json](../global.json)과 [nuget.config](../nuget.config)가 SDK 버전과 패키지 원본을 정합니다.

```powershell
dotnet --list-sdks
dotnet --version
dotnet run --file ./probe.cs
```

`Cadenza ready: probe.cs`가 나옵니다. 호환 SDK를 찾지 못하면 설치 목록에서 .NET SDK 10.0.300 이상의 10.0 계열을 확인합니다. 패키지 복원에 실패하면 NuGet.org 접근 여부와 `probe.cs` 첫 줄의 SDK 버전을 확인합니다.

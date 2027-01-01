# 《Cadenza로 시작하는 파일 기반 C# 프로그래밍》 실습 예제

[위키독스 책](https://wikidocs.net/book/22870)의 01~13장에 맞춰 파일을 나눴습니다. 예제는 배포 전 점검 규칙을 콘솔, Web, Worker, MCP, Agent에서 호출합니다. 09~13장의 Agent 실습은 결정형 로컬 대역을 사용합니다.

## 준비와 실행

Windows의 PowerShell 7.4 이상과 .NET SDK 10.0.300 이상의 10.0 계열을 사용합니다. 검증에는 .NET SDK 10.0.405와 PowerShell 7.6.11을 사용했습니다. [global.json](global.json)은 SDK 계열을 정하고, [nuget.config](nuget.config)는 복원 원본을 NuGet.org로 지정합니다. Cadenza SDK를 쓰는 파일은 패키지 버전 1.0.17을 고정합니다.

GitHub에서 저장소를 내려받고 이 폴더 전체를 유지한 상태에서 원하는 장의 폴더로 이동합니다. 예를 들어 저장소 루트에서는 다음 명령으로 첫 장을 실행합니다. 장별 README의 명령은 해당 장의 폴더를 기준으로 합니다.

```powershell
Set-Location ./samples/file-based-csharp-book/01
dotnet run --file ./probe.cs
```

수정하는 장은 그 장에 필요한 파일을 함께 담았습니다. 07장의 실행 파일과 변환 사본은 `obj` 밑에 생성합니다. 08장과 12장에는 검수할 수정안을 넣었으며 13장은 12장의 최종 정책으로 시작합니다. Web과 Agent 실습은 각각 루프백 포트 18765와 18766을 쓰므로 이전 장의 서버를 종료한 뒤 같은 포트를 사용합니다.

## 장별 예제와 위키독스 본문

| 장 | 실습 예제 | 위키독스 |
| --- | --- | --- |
| 01 | [C# 파일 하나로 시작하는 배포 전 점검](01/) | [본문](https://wikidocs.net/528850) |
| 02 | [허용 한도를 코드로 옮기는 법](02/) | [본문](https://wikidocs.net/528851) |
| 03 | [명령행 인수와 종료 코드로 결과 주고받기](03/) | [본문](https://wikidocs.net/528852) |
| 04 | [Cadenza Prompt로 대화형 입력과 CI 자동화 지원하기](04/) | [본문](https://wikidocs.net/528853) |
| 05 | [콘솔과 웹에서 함께 쓸 판단 함수 분리하기](05/) | [본문](https://wikidocs.net/528854) |
| 06 | [Cadenza Web으로 배포 가능 여부 조회하기](06/) | [본문](https://wikidocs.net/528855) |
| 07 | [회귀 검사와 실행 파일 배포, 프로젝트 전환](07/) | [본문](https://wikidocs.net/528856) |
| 08 | [AI가 제안한 수정안에서 경계값 오류 찾기](08/) | [본문](https://wikidocs.net/528857) |
| 09 | [Cadenza.Worker로 점검을 반복하고 안전하게 종료하기](09/) | [본문](https://wikidocs.net/528871) |
| 10 | [Cadenza.Mcp로 점검 도구를 등록하고 호출하기](10/) | [본문](https://wikidocs.net/528872) |
| 11 | [Cadenza.Agent에서 도구 호출과 실행 구분하기](11/) | [본문](https://wikidocs.net/528873) |
| 12 | [AI와 함께 배포 규칙을 바꾸는 법](12/) | [본문](https://wikidocs.net/528874) |
| 13 | [같은 배포 규칙을 다섯 가지 방식으로 검증하기](13/) | [본문](https://wikidocs.net/528875) |

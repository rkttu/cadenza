# 1.0.16 구현 계획 후보 SDK의 패키징 및 실행 검증

- **상태** 초안
- **작성일** 2026년 12월 27일
- **기능 브랜치** 미지정
- **조사 기준** 로컬 `main`의 `e577c13efcf9bcf25a8f16eedcaf3538313dc7b5`
- **입력** [제품 기준선 명세](./spec.md#L55), [구현 작업 목록](./tasks.md), [Spec Kit 계획 템플릿](https://github.com/github/spec-kit/blob/main/templates/plan-template.md)

## 목표와 1.0.16 범위

릴리스 담당자는 같은 후보 빌드의 패키지 7개를 식별하고, 그중 SDK 5개를 Windows, Linux, macOS의 실제 파일 기반 앱에서 복원하고 실행할 수 있습니다. 지금은 세 OS가 패키징하고 Linux 산출물만 업로드합니다. 후속 구현에서는 이 패키징 검사를 유지하면서 세 OS의 소비 검증이 Linux 작업에서 만든 동일한 후보 산출물을 사용하도록 구성합니다. [제품 기준선의 사용자 시나리오](./spec.md#L55), [CI 구성](../../.github/workflows/ci.yml)

| 명세 연결 | 1.0.16 작업 범위 |
| --- | --- |
| `US-001`, `FR-001`, `SC-001` | 같은 커밋과 후보 버전의 7개 패키지, 산출물 목록과 SHA-256, 격리 피드 및 캐시의 복원 증거, 후보 제거 대조 시험 |
| `US-001`, `FR-002`, `SC-001` | 공통 모듈 및 Agent 요청 변환의 단위 테스트, 세 OS와 SDK 5개의 통합 테스트 15개 조합, 각 OS의 Agent 두 API 결과, Templates 생성 및 SDK 고정, Resolver 산출물 및 정확한 버전 위임의 최소 검증 |
| `US-001`, `FR-003`, `SC-001` | 한영 README, 루트 명세, 기준 스킬과 배포 대상 어댑터의 패키지 수, 버전 예시, 링크 및 CI 설명 정비 |

후속 릴리스에서 다룰 비대화형 Prompt 수정, Agent SSE 및 캐시 계약 변경, 인증 및 바인딩 변경, NativeAOT 검증 확대, Resolver의 버전 생략과 별칭 및 네트워크 오류 회귀, 실제 AI 클라이언트 및 백엔드 호환성, IDE 진단과 배포 성능 측정은 이 계획의 범위 밖에 둡니다. Templates와 Resolver는 이번 후보의 설치 및 기본 동작을 확인할 범위로 한정합니다. 기존 실행 계약을 충족하지 못하는 경우에는 해당 실패를 기록하고 1.0.16 완료를 보류합니다. [제품 기준선의 릴리스 순서](./spec.md#L170)

## 기술 맥락과 선택 근거

| 항목 | 기술 선택과 근거 |
| --- | --- |
| 언어와 런타임 | 저장소의 C# 및 `net10.0`과 `global.json`의 .NET SDK 10.0.300 기준 및 롤포워드 정책을 사용합니다. CI와 임시 작업 디렉터리에는 동일한 설정을 적용하고 실제 선택한 SDK 버전을 기록합니다. [global.json](../../global.json), [공통 빌드 속성](../../Directory.Build.props) |
| 패키징과 버전 | 기존 `dotnet pack build/Cadenza.Packaging.proj`를 재사용합니다. 검증용 후보 버전은 `1.0.16-ci.<run_id>.<run_attempt>` 형태를 제안합니다. 체크아웃한 커밋 전체 SHA는 `RepositoryCommit`과 후보 manifest에 남기고 버전과 따로 대조합니다. [패키징 프로젝트](../../build/Cadenza.Packaging.proj), [CI의 기존 버전 계산](../../.github/workflows/ci.yml#L34) |
| 테스트 도구 | `dotnet test`와 xUnit을 테스트 프로젝트에만 도입하는 안을 사용합니다. 단위 테스트는 검증 대상 소스를 링크하고, 통합 테스트는 별도 `dotnet` 자식 프로세스로 후보 SDK를 소비합니다. xUnit과 테스트 SDK의 정확한 버전은 구현 시 .NET SDK 10.0.300 호환성을 확인하고 두 테스트 프로젝트에 고정합니다. |
| 저장과 실행 환경 | 후보 피드, 추출 캐시, 파일 기반 앱의 작업 경로, 템플릿 등록 경로, 검증 로그를 실행별 임시 디렉터리로 분리합니다. 서버 시험은 루프백과 임시 포트를 사용합니다. 테스트는 실제 모델이나 사용자 계정 및 자격 증명을 요구하지 않습니다. |
| 지원 대상과 제약 | 현재 CI에 정의한 Windows, Linux, macOS 러너를 사용합니다. 성능 목표치보다 15개 실행 조합의 재현과 검증 증거를 완료 기준으로 삼습니다. 각 프로세스에는 복원 및 시작과 종료의 시간 제한을 두고 제한을 넘으면 실패를 기록한 뒤 해당 테스트 프로세스만 정리합니다. [CI 러너 구성](../../.github/workflows/ci.yml#L15), [명세의 성공 기준](./spec.md#L152) |

### 단일 후보와 산출물 출처

패키징 단계에서 5개 SDK와 `Cadenza.Templates`, `Cadenza.SdkResolver`의 ID 집합을 확인합니다. Linux 작업의 새 출력 폴더에서 생성한 `.nupkg` 7개에 대해 ZIP 안의 `.nuspec`을 읽어 ID, 정확한 버전, `repository/@commit`이 기대값과 일치하는지 확인합니다. manifest에는 워크플로 실행 및 시도 번호, 체크아웃한 전체 SHA, SDK 버전과 패키지별 파일명 및 SHA-256을 기록합니다. Windows와 macOS의 패키징은 호환성 검사로 유지하며 소비 테스트에 전달할 후보는 Linux 작업에서 올린 집합 하나로 고정합니다. [CI의 기존 업로드](../../.github/workflows/ci.yml#L48), [콘솔 패키지 메타데이터](../../packaging/Cadenza/Cadenza.nuspec), [리졸버 패키징](../../packaging/Cadenza.SdkResolver/Cadenza.SdkResolver.csproj)

`Cadenza.Templates`는 현재 소스의 스타터 파일을 직접 패키징하며 각 파일은 `1.0.15`를 고정합니다. 후보 패키징 시 중간 출력 폴더에 복사한 스타터의 SDK 버전만 `$(Version)`으로 치환하고 그 복사본을 포함합니다. `dotnet new`로 생성한 파일에 새 후보 버전이 들어 있는지는 별도 통합 테스트에서 검증합니다. 리졸버에는 기존 패키징 속성으로 전체 커밋이 전달되는지 먼저 확인하고, 값이 비거나 다를 때만 그 메타데이터 경로를 보완합니다. [템플릿 패키징](../../packaging/Cadenza.Templates/Cadenza.Templates.proj), [템플릿 파일 목록](../../packaging/Cadenza.Templates/Cadenza.Templates.nuspec), [콘솔 스타터](../../packaging/Cadenza.Templates/content/Cadenza.Console/app.cs), [리졸버 패키징](../../packaging/Cadenza.SdkResolver/Cadenza.SdkResolver.csproj)

### 후보 복원과 대조 시험

소비 러너는 아티팩트 다운로드 직후 manifest와 7개 패키지의 내용을 다시 대조합니다. 저장소 바깥 임시 루트에 `global.json`과 테스트용 `NuGet.Config`를 배치하고, 후보 피드와 일반 의존성 피드를 구분합니다. 패키지 소스 매핑에서는 `Cadenza`와 `Cadenza.*`를 로컬 피드에만 연결합니다. 빈 `NUGET_PACKAGES`와 `NUGET_HTTP_CACHE_PATH`를 테스트 프로세스에 지정하고 상속한 fallback 폴더를 제외합니다. 임시 루트에서 실행해 SDK 리졸버가 설정을 탐색하는 경로까지 격리합니다. [현재 저장소 NuGet 설정](../../nuget.config), [NuGet 패키지 소스 매핑](https://learn.microsoft.com/nuget/consume-packages/package-source-mapping), [NuGet SDK 리졸버 구현](https://github.com/NuGet/NuGet.Client/blob/dev/src/NuGet.Core/Microsoft.Build.NuGetSdkResolver/NuGetSdkResolver.cs)

각 변종의 스크립트는 렌더링한 임시 복사본에서 후보 버전을 고정합니다. MSBuild 진단에서 실제 가져온 `Sdk.props` 경로와 버전을 확인하고, 그 경로가 가리키는 격리 캐시의 `.nupkg` 해시 및 로컬 피드 공급 근거를 manifest와 대조합니다. 별도 대조 프로세스에는 같은 버전 요청과 별도의 빈 캐시를 사용하고 후보 SDK를 피드에서 제거합니다. 다섯 변종 각각에서 해당 ID와 후보 버전을 찾지 못했다는 복원 또는 SDK 해석 오류를 확인합니다. 소스 매핑, 로그, 경로 및 바이트 대조와 대조 시험을 함께 통과해야 후보 사용을 입증한 것으로 판단합니다. [파일 기반 앱 빌드](https://learn.microsoft.com/dotnet/core/sdk/file-based-apps), [명세의 후보 패키지 경계 조건](./spec.md#L117)

### 테스트 수준과 관찰 결과

단위 테스트는 `Fs`의 UTF-8 파일 왕복 및 BOM 여부, `Json`의 소스 생성 컨텍스트 왕복, Agent 요청의 메시지와 함수 결과 변환을 다룹니다. Agent는 요청 DTO와 `DefaultHttpContext`, 고정 응답 `IChatClient`로 HTTP 프로세스 없이 입력 매핑을 확인합니다. SDK 앱의 통합 테스트는 저장소 소스 참조 없이 패키지의 사용자 진입점으로 실행합니다. [Fs](../../src/core/Fs.cs), [Json](../../src/core/Json.cs), [Agent 요청 형식](../../src/agent/OpenAiWire.cs), [Responses 처리](../../src/agent/AgentResponsesEndpoint.cs)

| 통합 검증 | 각 OS에서 관찰할 결과 |
| --- | --- |
| Console | `dotnet run` 진입점에서 미리 정한 한글 UTF-8 바이트를 읽고, 정상 실행의 종료 코드 0과 지정한 실패 종료 코드를 확인합니다. |
| Worker | 작업 시작 표식을 관찰한 뒤 시험용 신호로 `IHostApplicationLifetime.StopApplication`을 호출합니다. 작업이 취소 토큰을 받고 종료 표식을 남긴 뒤 제한 시간 내에 코드 0으로 종료하는지 확인합니다. |
| Web | 시험 스크립트의 루프백 서버 주소가 준비되면 등록한 경로에 요청을 보내 HTTP 200과 고정 응답 본문을 확인합니다. |
| MCP | stdio로 `initialize`, `notifications/initialized`, `tools/list`, `tools/call` 순서의 교환을 진행합니다. 등록된 시험 도구의 결과와 표준 출력에 프로토콜 외 문자가 없는지 확인합니다. |
| Agent | 고정 응답 `IChatClient`를 설정한 루프백 서버에 `POST /v1/chat/completions`와 `POST /v1/responses`를 각각 보내 HTTP 200과 경로별 응답 구조 및 텍스트를 확인합니다. 성공 결과는 API 2개로 나누어 기록합니다. |
| Templates | manifest의 후보 `.nupkg`를 `dotnet new install`로 임시 템플릿 등록 경로에 설치합니다. 짧은 이름 5개와 콘솔 별칭을 각각 생성해 `.cs` 한 장과 예상 SDK ID 및 후보 버전을 대조하고, 생성한 콘솔 파일을 실행합니다. 별도 등록 경로에는 `--debug:custom-hive` 사용을 SDK 10.0.300에서 먼저 확인합니다. [격리된 템플릿 등록 예시](https://github.com/dotnet/aspnetcore/blob/main/src/ProjectTemplates/README.md) |
| Resolver | 후보에 담긴 `tools/net10.0/Cadenza.SdkResolver.dll`과 XML의 상대 경로를 확인합니다. 추출한 DLL을 임시 테스트 프로세스에서 로드해 정확한 버전이 `null`로 위임되는지 확인하고, 임시 `MSBUILDADDITIONALSDKRESOLVERSFOLDER`를 사용해 기본 해석기의 후보 복원이 성공하는지 대조합니다. 별칭과 온라인 조회는 이번 검사 결과에 포함하지 않습니다. [리졸버 manifest](../../packaging/Cadenza.SdkResolver/Cadenza.SdkResolver.xml), [리졸버 구현](../../packaging/Cadenza.SdkResolver/CadenzaSdkResolver.cs) |

## 헌장 적용과 저장소 지침

조사한 체크아웃의 루트 및 기능 명세 디렉터리에서 Spec Kit 헌장이나 `.specify` 설정을 찾지 못했습니다. 헌장에 따른 게이트는 해당 사항이 없으며 준비 시점과 설계 검토 시점의 판단이 같습니다. 이번 문서에는 저장소 `AGENTS.md`와 한국어 명세 관례, 기존 기능 명세의 1.0.16 범위를 적용합니다. 로컬의 미추적 `.agents/skills/cadenza/SKILL.md`는 사용자 작업으로 보존합니다. [저장소 지침](../../AGENTS.md), [기존 루트 명세](../../spec.md), [1.0.16 범위](./spec.md#L170)

## 파일 구조

신설하는 테스트는 저장소 최상위 `tests/`에 둡니다. 제품의 컴파일 경로에 테스트를 넣는 작업은 범위에 포함하지 않습니다. 템플릿 패키징 변경과 검증용 스크립트는 기존 `packaging/`, `build/` 구조를 사용합니다.

| 상태 | 파일 또는 디렉터리 | 역할 |
| --- | --- | --- |
| 작성 문서 | [spec.md](./spec.md), [plan.md](./plan.md), [tasks.md](./tasks.md) | 기존 기준선과 1.0.16 구현 계획 및 작업 목록 |
| 기존 | [패키징 프로젝트](../../build/Cadenza.Packaging.proj), [공통 빌드 속성](../../Directory.Build.props), [Templates](../../packaging/Cadenza.Templates), [Resolver](../../packaging/Cadenza.SdkResolver) | 패키징과 메타데이터 검사, 템플릿의 후보 버전 반영 |
| 기존 | [ci.yml](../../.github/workflows/ci.yml), [release.yml](../../.github/workflows/release.yml) | 후보 생성, 소비 및 증거 집계는 CI에 추가합니다. 게시 워크플로는 실행 계획의 범위에서 제외합니다. |
| 계획상 신설 | `build/New-CandidateManifest.ps1`, `build/Test-CandidateEvidence.ps1` | 산출물 대조와 소비 결과 집계 |
| 계획상 신설 | `tests/Cadenza.UnitTests/Cadenza.UnitTests.csproj`, `tests/Cadenza.PackageTests/Cadenza.PackageTests.csproj` | 단위 테스트와 후보 패키지 통합 테스트 |
| 계획상 신설 | `tests/fixtures/{console,worker,web,mcp,agent}/app.cs`, `tests/fixtures/agent/DeterministicChatClient.cs` | 실제 소비자의 단일 파일 스크립트와 시험용 백엔드 |
| 후속 정비 | [README.md](../../README.md), [README.ko.md](../../README.ko.md), [루트 spec.md](../../spec.md), [기준 스킬](../../skills/cadenza/SKILL.md)과 추적 중인 어댑터 | 7개 패키지, 유효한 버전 예시, 검증 범위 및 링크 정합성 |

## 의존성과 구현 순서

1. 테스트 프로젝트를 마련하고 패키지 7개의 기대 목록, 버전과 커밋, 해시를 대조하는 빌드 검증부터 추가합니다. 후보 버전과 생성 결과가 어긋나는 템플릿을 중간 출력 경로에서 수정하고, 후보 SDK 및 리졸버 메타데이터의 실제 값으로 출처 계약을 확인합니다.
2. 격리 피드와 캐시로 Console의 출력 및 종료 코드를 검증합니다. 별도 빈 캐시에서 후보를 뺀 대조 시험으로 실패 원인을 확인합니다. 이후 공통 모듈과 Agent 단위 테스트, 나머지 네 SDK 및 보조 패키지의 독립 통합 테스트를 연결합니다.
3. 세 OS의 패키징을 완료한 뒤 Linux의 단일 후보 아티팩트를 세 OS에서 다운로드합니다. 각 OS가 후보, 대조 시험, 단위 및 통합 테스트 결과를 업로드하면 집계 작업이 같은 빌드에 속하는 결과를 대조합니다. 실패 시에도 이용 가능한 진단 결과를 업로드합니다.
4. 동작을 확인한 CI 범위와 패키지 수를 문서에 반영합니다. 공개 시작 예시는 확인한 기존 정확한 버전을 사용하며 1.0.16을 공개 버전으로 안내하는 시점은 실제 게시 확인 이후입니다. 단계별 변경 파일과 선행 관계는 [작업 목록](./tasks.md)에 연결합니다.

## 실패 조건과 완료 기준

각 OS의 결과에는 checkout SHA, 후보 버전과 manifest 해시, OS와 러너 이미지, 실제 .NET SDK 버전, SDK별 복원 근거, 시험명, 종료 상태와 경과 시간을 기록합니다. `dotnet test` 결과는 단위 및 통합 TRX로 각각 남기고 필요했던 복원 및 프로세스 진단은 자격 증명과 개인 경로를 제외한 형태로 보관합니다. 요약 작업은 성공 여부만 집계하지 않고 필요한 결과가 모두 들어왔는지 대조합니다.

- **패키징 및 복원 실패 조건.** 누락 또는 중복 ID, 예상하지 않은 패키지, 버전이나 전체 커밋 불일치, SHA-256 불일치, 격리 경로 밖의 SDK import, 출처 확인 불가, 후보를 뺀 대조 복원의 성공이나 예상과 다른 실패를 모두 실패로 처리합니다. `FR-001`
- **테스트 및 증거 실패 조건.** 단위 또는 통합 테스트 실패, 시작이나 종료 시간 초과, 조합 및 API 결과 누락, Templates 및 Resolver 검사 누락, 다른 실행이나 시도의 산출물 혼입은 완료를 막습니다. 집계는 현재 후보 생성과 일치하는 실행 및 시도의 증거를 요구합니다. 재시도 결과가 서로 다른 시도에 걸치면 같은 후보와 증거가 다시 만들어지도록 전체 워크플로를 실행합니다. `FR-002`
- **문서 실패 조건.** 7개 패키지 목록이나 버전 예시가 구현과 다르거나, 로컬 링크가 끊겼거나, CI가 수행하지 않는 검증을 완료로 적은 경우에는 문서 검증에 실패합니다. `FR-003`

**출시 후보 완료 기준**은 패키지 7개 및 커밋 대조, OS별 5개 후보 제거 대조 시험, 세 OS의 SDK 조합 15개 전체 통과, 그 안의 Agent API 응답 6건, 각 OS의 Templates와 Resolver 통합 검사, 단위 및 통합 TRX, 검증된 CI 범위를 반영한 문서입니다. Agent API와 두 보조 패키지 검사는 SDK 조합 15개의 개수를 늘리지 않습니다. 이 계획 작성 시에는 저장소 구성과 문서만 검토했습니다. [기준선 성공 조건 `SC-001`](./spec.md#L156)

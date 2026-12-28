# 1.0.17 구현 계획 실행 안정화와 진단 검증

2026년 12월 27일에 원격 `main`의 `c3964683073eb404138b36bf7cbb020f307eb747`과 `v1.0.16`의 `22ee9f4df9f26c5dcd80718de265c6637cf45d60`을 대조했습니다. 두 지점 사이의 세 커밋은 NuGet Trusted Publishing 전환, 게시 환경 제한, 산출물 추출 경로를 다루며 변경 파일은 릴리스 워크플로 한 개입니다. 제품 소스와 테스트는 `v1.0.16`과 같습니다. 이번에 확인한 제품 동작은 코드와 기존 CI 근거에 기반합니다. [정식 릴리스](https://github.com/rkttu/cadenza/releases/tag/v1.0.16), [소스 비교](https://github.com/rkttu/cadenza/compare/v1.0.16...c3964683073eb404138b36bf7cbb020f307eb747), [main CI](https://github.com/rkttu/cadenza/actions/runs/52118385305)

1.0.17은 비대화형 Prompt와 Agent의 HTTP 계약을 안정화하고 NativeAOT 및 선택형 Resolver의 지원 경계를 실행으로 확인합니다. 1.0.16의 동일 후보 검증을 회귀 기준으로 재사용하고, 제품에서 얻은 진단 증거를 002의 자기 복구 평가에 전달합니다. 1인 집중 개발을 가정한 잠정 기간은 1~2주이며 네이티브 도구 체인과 세 OS 러너 확보를 전제로 합니다. [기준선 로드맵](../spec.md#릴리스-순서와-단계별-완료-기준), [1.0.16 계획](../plan.md), [AI-DX 연결](../spec.md#ai-dx-연구-연계)

## 1. 범위와 검증 기준

기준선의 P1인 `US-002`~`US-004`를 먼저 안정화하고 P2인 `US-005`, `US-006`의 실행 증거를 확보합니다. 제품 구현과 프로토콜 회귀에는 고정 응답과 로컬 입력을 사용합니다. 실제 Codex CLI, Aider, Continue, Cursor 및 로컬 및 원격 백엔드 조합과 MCP 오류 호환성은 1.1.0의 `US-007`, `FR-010`, `FR-011`, `SC-004`에 따릅니다. IDE와 템플릿 확장, 시작 시간 및 메모리 계측은 1.2.0의 `FR-012`, `FR-013` 범위입니다. 이 계획의 제품 완료 조건에는 정식 게시나 실제 모델 호출을 포함하지 않습니다. [사용자 시나리오](../spec.md#사용자-시나리오-및-테스트), [요구사항](../spec.md#기능-요구사항), [성공 기준](../spec.md#측정-가능한-완료-조건)

| 스토리와 ID | 구현과 기존 검증에서 확인한 상태 | 1.0.17 인수 대상 |
| --- | --- | --- |
| `US-001`, `FR-001`, `FR-002`, `FR-003`, `SC-001` | 후보 7개, 격리 복원과 후보 제거 대조, 3 OS × 5 SDK, Agent 양쪽 POST, Templates 생성, Resolver 로드와 정확 버전 위임을 검증했습니다. 각 OS에서 단위 테스트 4개와 패키지 테스트 14개를 통과했습니다. | 기존 소비 테스트를 새 후보에서 반복합니다. Templates 버전 치환, 두 API의 기본 JSON 응답, Resolver 정확 버전 경로를 회귀로 다룹니다. [1.0.16 작업과 증거](../tasks.md#세-os의-동일-후보-검증-결과), [후보 집계](https://github.com/rkttu/cadenza/actions/runs/52111598327) |
| `US-002`, `FR-004`, `SC-002` | `Text`와 `Password`는 CI를 분기합니다. `Confirm`과 `Select`는 주입 값이 없으면 입력을 읽고 `Select`는 EOF를 다시 읽을 수 있습니다. | CI의 무입력 종료, 기본값 우선순위, 예외와 종료 코드, 대화형 및 유한 파이프 입력의 호환성을 확인합니다. [Prompt](../../../src/core/Prompt.cs), [CI 감지](../../../src/core/Env.cs) |
| `US-003`, `FR-005`, `FR-006`, `SC-002` | Responses가 혼합 업데이트를 이벤트로 보내지만 완료 출력에서 텍스트를 합쳐 도구보다 앞에 둡니다. 캐시는 항목 256건을 넘으면 임의의 키를 제거합니다. 기존 통합 테스트는 두 POST의 비스트리밍 텍스트를 확인합니다. | 혼합 SSE의 항목과 순서, 양쪽 API의 도구 소유권, 이력 적중과 누락, `store=false`, 257번째 저장, 재시작 및 동시 접근을 검증합니다. [Responses](../../../src/agent/AgentResponsesEndpoint.cs), [Agent 패키지 테스트](../../../tests/Cadenza.PackageTests/AgentPackageTests.cs) |
| `US-004`, `FR-007`, `SC-002` | Agent의 기본 호스트는 `localhost`입니다. `HostName`으로 주소를 바꿀 수 있으며 서버는 요청을 인증하지 않습니다. | 로컬 무인증 호환성을 유지하고 비루프백 구성은 서버 시작 전 거부합니다. 두 POST와 `/v1/models`, `/health`의 기존 로컬 동작을 대조합니다. [Agent 설정](../../../src/agent/Agent.cs), [HTTP 호스트](../../../src/agent/AgentServer.cs) |
| `US-005`, `FR-008`, `SC-003` | SDK는 기본 `PublishAot=false`입니다. Web 단축 라우트와 Agent의 반사 기반 도구 경로에 동적 코드 및 트리밍 특성이 있습니다. CI는 후보에 대한 `run`과 HTTP를 확인합니다. | 같은 RID와 후보에서 기본 게시와 AOT를 대조하고 바이너리를 직접 실행합니다. Web 두 경로, Agent 미지원 근거와 도구 체인 차단을 구분합니다. [Web 구현](../../../src/web/Web.cs), [Web SDK 설정](../../../packaging/Cadenza.Web/Sdk/Sdk.props), [Agent 구현](../../../src/agent/Agent.cs), [현재 CI](../../../.github/workflows/ci.yml) |
| `US-006`, `FR-009`, `SC-003` | 정확한 버전은 기본 해석기에 위임합니다. 빈 버전과 두 별칭은 nuget.org를 직접 조회하고 `Sdk.props`가 있으면 해당 캐시 경로를 반환합니다. 기존 테스트는 DLL 로드와 정확 버전만 검증합니다. | 별칭으로 안정판을 선택하는 경로, 실제 임포트와 다운로드 출처, 캐시 재사용, 네트워크 및 잘못된 패키지의 실패와 재시도를 확인합니다. [Resolver 구현](../../../packaging/Cadenza.SdkResolver/CadenzaSdkResolver.cs), [기존 Resolver 테스트](../../../tests/Cadenza.PackageTests/ResolverPackageTests.cs) |

## 2. 실행 계약과 기술 결정

### Prompt 입력 우선순위와 종료

환경변수 키 정규화와 기존 Confirm 토큰을 유지합니다. CI에서 변수 없이 호출한 `Confirm`은 전달한 기본값을 반환하고, `Text`는 제공한 기본값을 반환하거나 식별 가능한 예외를 냅니다. `Select`는 0부터 시작하는 주입 인덱스를 검사하고 누락, 숫자 아님, 범위 초과를 예외로 처리합니다. `Password`는 전달한 값을 출력하지 않으며 CI에서 값이 없으면 예외를 냅니다. 빈 문자열 주입과 잘못된 Confirm 토큰의 기존 처리 규칙을 보존합니다. CI 밖에서는 기존 번호 선택과 유한 파이프 입력을 지원하고 `Select`의 EOF는 한 번의 실패로 끝냅니다. 터미널이 필요한 `Password`는 입력이 리다이렉트된 경우 값을 요구하는 진단을 냅니다. 자식 프로세스에 아무 바이트도 쓰지 않은 채 표준 입력을 열어 두어도 CI 경로는 준비 표식 뒤 5초 이내 종료하는지 검증합니다. [Prompt 구현](../../../src/core/Prompt.cs), [Prompt 인수 조건](../spec.md#us-002-비대화형-스크립트의-예측-가능한-종료-p1)

### Responses SSE와 세션 이력

이벤트로 전달한 출력 항목을 응답별 순서로 기록하고 같은 항목으로 `response.completed.output`을 구성합니다. 텍스트 구간마다 ID를 고정하고 `output_index`, `content_index`, 증가하는 `sequence_number`와 도구 `call_id`를 확인합니다. 테스트는 텍스트→도구→텍스트, 연속 두 도구, 텍스트만, 도구만, 취소를 다룹니다. Chat Completions가 서버 등록 도구를 실제 호출하고 Responses는 클라이언트에 도구 호출을 전달하는지 실행 카운터와 고정 응답으로 구분합니다. 스트림의 순서와 이력의 텍스트 및 도구 순서를 같은 스냅숏으로 대조합니다. [Responses 구현](../../../src/agent/AgentResponsesEndpoint.cs), [Chat Completions 서버](../../../src/agent/AgentServer.cs), [고정 백엔드](../../../tests/fixtures/agent/DeterministicChatClient.cs)

기존 문서의 LRU 설명에 맞춰 프로세스별 최대 256개 응답 스냅숏을 보관하고 적중 시 사용 순서를 갱신합니다. 캐시 읽기와 저장 및 제거 순서는 한 방식으로 동기화하고 백엔드 호출 중에는 잠금을 유지하지 않습니다. 초과 시 가장 오래 사용하지 않은 응답을 제거합니다. 알 수 없는 ID와 제거 또는 재시작으로 없어진 ID는 새 이력으로 시작하는 현재 계약을 유지합니다. `store=false`도 기존 ID를 조회할 수 있지만 새 ID를 보관하지 않습니다. 완료로 확정하기 전에 취소하거나 실패한 요청은 새 스냅숏을 남기지 않습니다. 재시작은 새 프로세스로 검증하며 응답 개수 상한을 이력 바이트나 토큰 상한으로 해석하지 않습니다. [Responses 처리와 저장](../../../src/agent/AgentResponsesEndpoint.cs), [기존 루트 명세](../../../spec.md)

### Agent 수신 주소와 HTTP 호환성

1.0.17의 직접 수신 범위를 `localhost`, `127.0.0.1`, `::1`로 제한합니다. 기존 루프백의 무인증 호출은 유지하고 직접 외부 공개와 서버 인증 기능의 도입은 후속 계약 검토에 남깁니다. `HostName`, URL 환경 설정과 Kestrel 엔드포인트 설정을 함께 대조해 와일드카드, 비루프백 주소 또는 혼합 엔드포인트가 유효 수신 설정으로 채택되기 전에 거부하도록 구성합니다. 거부 시험은 격리된 자식 프로세스에서 시작 실패와 준비 신호 부재를 관찰합니다. 두 POST의 일반 JSON과 SSE, 요청 바인딩, 잘못된 JSON 및 필수 값 누락의 HTTP 상태와 JSON 오류 구조, 모델 목록과 헬스 경로를 확인합니다. `ServedModelName`과 응답 모델 표기의 일치 여부를 대조하고 버전별 협상이나 다중 모델 선택을 약속하지 않습니다. [Agent 수신 설정](../../../src/agent/AgentServer.cs), [현재 클라이언트 안내](../../../packaging/Cadenza.Agent/README.ko.md), [인증 범위 인수 조건](../spec.md#us-004-agent의-수신-주소와-인증-범위-확인-p1)

### NativeAOT 경로와 Resolver 출처

SDK와 RID가 같은 기본 게시 및 NativeAOT 실행을 비교합니다. Web은 `Web.Get` 및 `Web.Post` 단축 API와 호출부 `Web.App.MapGet` 및 `MapPost` 및 `JsonSerializerContext`를 구성한 소스 생성 경로를 별도 시험합니다. 후자는 요청 바인딩과 JSON 응답을 실제로 처리한 경우에 한해 해당 RID의 지원 후보로 기록합니다. Agent는 기본 게시의 두 API를 실행하고 반사 기반 `Tool` 경로와 AOT 제한을 근거로 기록합니다. 경고를 일괄 숨기거나 빌드 성공만으로 지원 판정을 부여하지 않습니다. 사용 가능한 네이티브 링커와 Windows C++ 도구 및 macOS SDK의 버전은 첫 러너 점검 때 확정합니다. [NativeAOT 요구 도구](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/), [ASP.NET Core NativeAOT](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/native-aot?view=aspnetcore-10.0), [게시 CLI](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-publish)

Resolver의 정확 버전은 nuget.org 직접 조회 없이 기존 기본 해석기에 맡깁니다. 별칭은 패키지의 현재 nuget.org 전용 정책을 유지하고, 테스트에서는 내부 HTTP 경계에 고정 인덱스와 패키지를 공급합니다. 파일 기반 앱과 MSBuild가 실제로 Resolver에 넘기는 버전 표현을 구분해 기록합니다. 새 피드 선택 기능을 도입하지 않습니다. 안정판 인덱스 조회와 `.nupkg` 다운로드를 별도 관찰하고 캐시 적중 시 버전 조회는 하되 패키지 재다운로드는 하지 않는지 확인합니다. 누락, 손상 또는 패키지 ID와 버전 불일치로 실패한 다운로드는 완전한 캐시 항목처럼 재사용하지 않습니다. 다운로드 검증과 추출이 끝난 뒤에만 임포트할 경로를 제공하며 실패 뒤 정상 입력으로 재시도하는 시험을 둡니다. 개인 전역 캐시나 사용자 Resolver 설정에는 시험 데이터를 쓰지 않습니다. [Resolver 코드](../../../packaging/Cadenza.SdkResolver/CadenzaSdkResolver.cs), [Resolver 정책](../../../packaging/Cadenza.SdkResolver/README.ko.md)

## 3. 기술 환경과 변경 경로

저장소의 `global.json`과 .NET 10, 기존 xUnit 테스트 프로젝트, PowerShell 빌드 검증, GitHub Actions와 Python 오프라인 채점기를 사용합니다. 루트와 명세 디렉터리에 `.specify` 설정, 로컬 템플릿 및 헌장을 찾지 못했습니다. 헌장 게이트는 해당 사항이 없으며 저장소 `AGENTS.md`와 기존 두 명세의 규칙을 적용합니다. 릴리스별 하위 경로 전례가 없어 이 계획과 작업 목록은 `001-cadenza-baseline/1.0.17/`에 둡니다. [저장소 지침](../../../AGENTS.md), [SDK 설정](../../../global.json), [Spec Kit 계획 템플릿](https://github.com/github/spec-kit/blob/main/templates/plan-template.md)

- **제품과 패키징** `src/core/Prompt.cs`, `src/agent/Agent.cs`, `src/agent/AgentServer.cs`, `src/agent/AgentResponsesEndpoint.cs`, `packaging/Cadenza.SdkResolver/CadenzaSdkResolver.cs`를 대상으로 합니다. Wire DTO와 SDK 게시 설정은 시험에서 재현한 결함을 고칠 때 변경합니다.
- **테스트와 검증** `tests/Cadenza.UnitTests/`, `tests/Cadenza.PackageTests/`, `tests/fixtures/`에 기존 시험과 분리된 사례를 둡니다. `build/Test-PublishMatrix.ps1`을 신설하고 `build/Test-CandidateEvidence.ps1` 및 `.github/workflows/ci.yml`에 새 증거를 연결합니다.
- **사용 설명서** 한영 루트 README와 Agent, Web 및 Resolver의 한영 패키지 README에서 확인한 사용 범위와 예외를 설명합니다. 루트 `spec.md`의 확정 지원 문구는 실행 결과와 맞춥니다. [루트 명세](../../../spec.md), [기존 테스트 프로젝트](../../../tests/Cadenza.PackageTests/Cadenza.PackageTests.csproj)

## 4. 실행 순서와 운영체제별 증거

1. 1.0.16의 시험과 후보 공급 경로를 재사용하고 1.0.17 후보 버전과 기준 커밋을 시험 결과에 기록합니다. 각 결함을 고치기 전에 집중 시험이 기존 코드에서 예정한 이유로 실패하는지 확인합니다.
2. Prompt, Agent SSE와 캐시, HTTP 수신 제한, Resolver는 파일과 테스트 환경이 겹치지 않는 범위에서 병행합니다. SSE의 출력 항목 조립 계약을 확정한 뒤 같은 구현 파일의 캐시 기록 순서를 확정합니다. Agent HTTP 계약과 Web 경로를 고정한 뒤 대표 게시 바이너리를 시험합니다.
3. Linux에서 만든 후보 7개 하나를 각 OS에서 받습니다. 격리 피드와 캐시의 해시, `Sdk.props` 임포트 경로, 후보 제거 대조, 단위 및 통합 TRX를 남깁니다. SDK의 OS 조합 15개, Agent 두 API의 기본 점검 6건, Templates와 정확 버전 Resolver의 기존 검사도 실행합니다. 새 경계 시험에는 별도 검사 이름을 부여합니다. [후보 생성기](../../../build/New-CandidateManifest.ps1), [기존 증거 집계](../../../build/Test-CandidateEvidence.ps1)
4. Windows x64는 파이프와 프로세스 종료 및 Resolver 캐시 잠금, Linux x64는 루프백 및 잘못된 바인딩, macOS arm64는 IPv4와 IPv6와 네이티브 도구 체인을 추가로 관찰합니다. 세 OS 모두 Prompt, Agent SSE, 캐시, 바인딩, Resolver 오류 대조를 실행합니다. 네이티브 게시의 우선 RID는 `win-x64`, `linux-x64`, `osx-arm64`이며 실제 러너 아키텍처, SDK, 네이티브 도구 버전, 게시 모드, 경고 코드, 종료 및 준비 결과를 기록합니다. 해당 러너를 사용하지 못하면 대체 러너의 실제 RID와 대상 행의 차단 사유를 남깁니다.
5. 기본 게시와 AOT 결과표에는 SDK, RID, API 경로, 실제 게시 및 직접 실행, 경고 및 근거를 남깁니다. 다섯 SDK의 기본 게시 대표 경로를 확인하고 Web의 두 경로는 각각 기록합니다. AOT 실행 통과, 의도한 제한을 재현한 미지원, 환경 차단을 구분합니다. 지원을 선언하는 행에는 네이티브 아티팩트와 직접 실행 증거가 모두 필요합니다. [1.0.17 작업 목록](./tasks.md#실행-순서와-병렬-작업)

## 5. AI-DX 자기 복구 연구의 인계 경계

001은 후보 ID, 커밋, SDK 및 OS, 고정 실패 재현 명령, 기본 오류와 개선 진단의 공개 가능한 부분, 실패 및 수정 전후 스냅숏 해시, 정상 동작의 회귀 근거를 전달합니다. 예비 인계 대상으로 Prompt 입력 누락, 바인딩 거부, Resolver 출처 오류를 각 한 쌍씩 검토합니다. 002는 제품 코드가 바뀐 전후의 전체 동작을 진단 효과로 계산하지 않습니다. 같은 버전 및 동일 실패 스냅숏 두 사본에서 진단 노출만 달리합니다. SDK 통과 기록과 비공개 채점 결과는 별도 식별자로 연결하고, 채점 입력과 비밀 또는 개인 경로는 공개 진단에 포함하지 않습니다. [AI-DX 스토리](../../002-cadenza-ai-dx/spec.md#dx-us-002-진단-피드백에-따른-자기-복구-검증-p1), [연구 요구사항](../../002-cadenza-ai-dx/spec.md#기능-요구사항)

002의 `DX-US-002`, `DX-FR-003`, `DX-FR-004`, `DX-FR-006`, `DX-SC-002`, `H5`로 추적합니다. 002 `T010`, `T011`이 고정 실패의 재생과 비공개 판정을 담당합니다. 공통 지표 및 비교, 모델 연결과 승인 사전 점검은 002 `T014`, `T015`, `T016`, `T020`의 담당 범위입니다. 실제 모델 비교는 별도 예산과 실행 승인 뒤 002 `T021`에서만 진행합니다. 동일 모델과 버전 및 한도에서 성공과 실패, 시간, 수정 라운드, 성공당 비용과 회귀를 보고합니다. 합성 재생만 수행한 경우 실제 H5 판정을 보류하고 제품 완료와 연구 상태를 따로 기록합니다. [연구 계획](../../002-cadenza-ai-dx/plan.md), [오프라인 진단 작업](../../002-cadenza-ai-dx/tasks.md#3단계-고정-실패와-진단-피드백의-오프라인-비교-dx-us-002-p1), [연구 완료 기준](../../002-cadenza-ai-dx/spec.md#연구-완료-기준)

## 6. 실패 판정과 완료 기준

- **`SC-001` 회귀.** 동일 후보 7개에 대해 15개 SDK 조합, Agent 기본 API 6건, 후보 제거, Templates, 정확 버전 Resolver의 증거가 모두 일치합니다. 증거 누락과 잘못된 공급 경로는 실패 처리합니다.
- **`SC-002`.** 세 OS에서 Prompt 네 함수의 유효 주입, 기본값 또는 구분 가능한 예외를 확인합니다. 입력 대기와 EOF 반복은 0건입니다. 혼합 스트림의 모든 완료 항목을 이벤트와 대응시키고 도구 분기와 캐시 적중과 누락, `store=false`, 257번째 저장, 재시작, 비루프백 거부와 로컬 HTTP 계약을 각각 확인합니다. 기본 경계를 깨는 바인딩과 일치하지 않는 SSE 출력은 출시 차단으로 기록합니다.
- **`SC-003`.** 다섯 SDK, 세 OS의 실제 대상 RID, Web 두 경로, Agent의 지원 제한을 게시 증거표로 대조합니다. 도구 체인만 실패한 행은 제품 미지원으로 확정하지 않습니다. Resolver의 정확 및 무버전, `latest`, `*` 네 경로와 캐시 및 네트워크 및 패키지 오류는 관측 항목별로 결과를 남깁니다. 양성 사례의 실패나 부정 사례의 성공은 모두 실패입니다.
- **문서와 연구 인계.** 한영 지원 범위가 결과표와 일치하고 002의 오프라인 증거 또는 보류 사유를 제품 결과와 분리합니다. 현재 미결 항목은 러너별 도구 체인, 실행 후 확정할 AOT 지원 행, 별도 승인할 H5 모델과 비용 한도입니다. [기준선 성공 기준](../spec.md#측정-가능한-완료-조건), [작업별 근거](./tasks.md#명세-추적표)

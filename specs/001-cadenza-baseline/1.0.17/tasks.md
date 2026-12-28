# 1.0.17 작업 목록 안정화와 회귀 검증

체크박스에는 실제 검증으로 확인한 작업의 완료 상태를 표시합니다. `[P]`는 명시한 선행 작업을 마친 뒤 다른 파일과 시험 자원을 사용하는 작업과 병렬로 진행할 수 있다는 표시입니다. `T001`부터 `T023`까지는 이 문서의 번호입니다. `002 T010`처럼 명세 번호를 붙인 작업은 외부 의존입니다. 경로는 저장소 루트를 기준으로 표기합니다. [구현 계획](./plan.md), [기준선 명세](../spec.md), [Spec Kit 작업 템플릿](https://github.com/github/spec-kit/blob/main/templates/tasks-template.md)

## 1단계 후보 기준선과 공통 시험 환경

- [x] T001 [P] [US-001] `build/New-CandidateManifest.ps1`, `build/Test-CandidateEvidence.ps1`, `tests/Cadenza.PackageTests/CandidateSourceTests.cs`를 사용해 기준 SHA, 일곱 패키지와 `SC-001`의 기존 검사 ID를 대조하고 `artifacts/stabilization-1.0.17/baseline.json`에 비교 기준을 남깁니다. 선행 없음. **독립 검증** 후보 하나를 뺀 별도 캐시에서 정확한 SDK ID 및 버전의 해석이 실패하고 정상 후보의 manifest 대조는 통과합니다. `FR-001`, `FR-002`, `SC-001`
- [x] T002 [P] [US-001] `tests/Cadenza.PackageTests/TrialWorkspace.cs`에서 기존 격리 설정을 재사용해 시나리오별 환경변수, 포트, 표준 입력 개방 및 종료, 제한 시간과 빈 캐시를 제어할 시험 경계를 마련합니다. 선행 없음. **독립 검증** 두 시험 프로세스가 환경과 임시 경로를 공유하지 않고 시간 제한에 걸린 자식 프로세스가 정리되며 기존 Console 시험이 통과합니다. `FR-001`, `FR-002`, `SC-001`

**단계 완료 기준** 기준 후보의 출처와 부정 대조를 재현하고 다른 스토리가 공유하는 시험 경계에서 기존 소비 검증을 실행할 수 있습니다.

## 2단계 P1 사용자의 실행과 HTTP 안정화

### US-002 비대화형 Prompt 종료

- [x] T003 [P] [US-002] `tests/Cadenza.UnitTests/PromptTests.cs`를 신설하고 `tests/Cadenza.UnitTests/Cadenza.UnitTests.csproj`의 제품 소스 링크에 필요한 `Prompt.cs`와 `Env.cs`를 추가합니다. 키 정규화, Confirm 토큰과 기본값, Select 인덱스, Text 값과 기본값, Password 입력의 경계 시험을 작성합니다. 선행 없음. **독립 검증** 네 함수에서 유효 주입이 우선하고 기존 코드에서 새 경계의 실패가 예정한 이유로 재현됩니다. 전역 환경을 바꾸는 시험은 다른 시험에 상태를 전파하지 않습니다. `FR-004`, `SC-002`
- [x] T004 [P] [US-002] `src/core/Prompt.cs`에서 CI의 입력 읽기를 차단하고 `Select` EOF와 리다이렉트된 `Password`를 명시적으로 종료합니다. 선행 T003. **독립 검증** 빠진 값은 해당 기본값 또는 검증된 예외를 내며 범위 오류, 빈 선택지와 기존 대화형 입력 및 유한 파이프의 결과를 구분합니다. `FR-004`, `SC-002`
- [x] T005 [P] [US-002] `tests/Cadenza.PackageTests/PromptPackageTests.cs`와 `tests/fixtures/prompt/app.cs`를 신설해 Console 및 Worker 후보에서 입력을 기다리지 않는 경로를 실행합니다. 선행 T002, T004. **독립 검증** 입력을 보내지 않고 열린 파이프를 유지해도 준비 신호 뒤 5초 이내 예상 종료 코드로 끝나며, EOF에서 재시도 출력이 없고 비밀번호 표식이 출력 양쪽에 남지 않습니다. `FR-004`, `SC-002`

### US-003 Responses 스트림과 캐시

- [x] T006 [P] [US-003] `tests/Cadenza.PackageTests/AgentStreamingTests.cs`와 `tests/fixtures/agent-contract/app.cs`를 신설해 고정 백엔드의 혼합 업데이트와 두 POST의 도구 동작을 검증합니다. 선행 T002. **독립 검증** 기존 코드에서 텍스트→도구→텍스트의 완료 ID나 순서 차이를 드러내고, 단일 텍스트, 도구만, 연속 도구, 중간 취소의 기대 이벤트를 개별로 기록합니다. `FR-005`, `SC-002`
- [x] T007 [P] [US-003] `src/agent/AgentResponsesEndpoint.cs`의 SSE 출력 조립을 수정합니다. `src/agent/OpenAiResponsesWire.cs`는 부족한 직렬화 계약이 재현된 경우에만 보완합니다. 선행 T006. **독립 검증** 모든 완료 항목과 이벤트의 ID, `output_index`, 내용 인덱스, 도구 `call_id`가 일치하고 순번은 증가합니다. Chat Completions 서버 도구만 실행하며 Responses 도구 호출은 클라이언트에 전달합니다. `FR-005`, `SC-002`
- [x] T008 [P] [US-003] `tests/Cadenza.PackageTests/AgentHistoryTests.cs`를 신설하고 `tests/fixtures/agent-contract/ContractChatClient.cs`를 공유해 일반 및 스트림 요청의 후속 이력, `store=false`, 알 수 없는 ID, 257번째 저장, 동시 조회 및 새 프로세스를 검증합니다. 선행 T002. **독립 검증** 고정 백엔드가 받은 메시지와 ID로 이력 적중과 새 시작을 구분하고, 보호할 오래된 ID를 조회한 뒤 실제 제거 대상을 확인합니다. `FR-006`, `SC-002`
- [x] T009 [P] [US-003] `src/agent/AgentResponsesEndpoint.cs`에 최대 256개 응답의 동기화된 LRU와 스냅숏 확정 순서를 적용합니다. 선행 T007, T008. **독립 검증** 257번째 저장에서 선택된 ID만 누락되고 이미 적중한 ID는 유지됩니다. `store=false`, 실패 및 완료 전 취소는 새 이력을 남기지 않으며 새 프로세스의 이전 ID는 새 이력으로 처리합니다. `FR-006`, `SC-002`

### US-004 루프백 수신과 HTTP 호환성

- [x] T010 [P] [US-004] `tests/Cadenza.PackageTests/AgentBindingPackageTests.cs`를 신설하고 `tests/fixtures/agent-contract/app.cs`를 공유합니다. 선행 T002. **독립 검증** 루프백 주소는 기동하고 `0.0.0.0`, `::`, 비루프백 주소, 환경 및 Kestrel의 혼합 바인딩은 준비 신호 전에 거부하는지 자식 프로세스로 확인합니다. 기존 코드의 부정 대조는 격리 러너에서만 재현합니다. `FR-007`, `SC-002`
- [x] T011 [P] [US-004] `src/agent/AgentServer.cs`와 `src/agent/Agent.cs`에서 지원 수신 주소와 실제 Kestrel 엔드포인트를 한 경로로 검증합니다. 선행 T010. **독립 검증** 인증 없는 루프백은 기존대로 응답하고 외부 주소는 환경변수나 엔드포인트 설정으로 주입해도 서버를 시작할 수 없습니다. 거부 메시지에서 입력 유형을 구분합니다. `FR-007`, `SC-002`
- [x] T012 [P] [US-004] `tests/Cadenza.PackageTests/AgentPackageTests.cs`에서 두 POST의 JSON 및 SSE 계약, 잘못된 JSON과 필수 값 누락, `/v1/models`와 `/health`를 점검합니다. 요청을 잘못 처리하는 동작을 재현하면 `src/agent/AgentServer.cs`와 `src/agent/AgentResponsesEndpoint.cs`의 해당 요청 처리 경로를 보완합니다. 선행 T007, T009, T011. **독립 검증** 고정 클라이언트로 상태, 콘텐츠 유형, JSON 및 SSE 구조와 모델 표기를 대조합니다. 거부 대상 요청은 구조화한 HTTP 400을 반환하며 오류 뒤 같은 서버로 정상 요청을 보낼 수 있습니다. `FR-005`, `FR-006`, `FR-007`, `SC-002`

**단계 완료 기준** Prompt 네 함수, Responses의 이벤트 및 이력, Agent 루프백 계약을 서로 독립된 시험으로 통과합니다. 세 OS에서의 재검증은 T021에서 마칩니다.

## 3단계 P2 게시 지원 범위와 Resolver 출처

- [x] T013 [P] [US-005] `tests/fixtures/aot/web-generated/app.cs`에 요청 및 응답 JSON을 처리하는 Web 소스 생성 라우트를 신설합니다. `tests/fixtures/`의 Console, Worker, Web 단축 라우트, MCP와 Agent 계약 픽스처는 게시 시험에도 재사용합니다. 선행 T002. **독립 검증** 대표 파일에서 고정 표식, 정상 종료, HTTP 응답 또는 stdio 왕복을 확인합니다. `FR-008`, `SC-003`
- [x] T014 [P] [US-005] `build/Test-PublishMatrix.ps1`을 신설하고 같은 후보와 호스트 RID에서 기본 및 NativeAOT 게시를 비교합니다. SDK의 `Sdk.props`나 Web 진입점 변경은 재현된 게시 결함에 한합니다. 선행 T012, T013. **독립 검증** 게시 바이너리 자체를 실행하고 두 Web 경로와 Agent 도구 경로의 경고 및 미지원 이유를 기록합니다. 도구 체인이 없는 행은 차단으로 분류하며, 경고만 숨긴 행은 통과 처리하지 않습니다. `FR-008`, `SC-003`
- [x] T015 [P] [US-006] `tests/Cadenza.PackageTests/ResolverAliasTests.cs`와 `tests/fixtures/resolver/`를 신설해 고정 버전 인덱스와 정해진 해시의 패키지로 시험할 자료를 준비합니다. 기존 `ResolverPackageTests.cs`의 정확 버전과 실제 임포트 검증을 재사용합니다. 선행 T002. **독립 검증** 안정판과 미리 보기 혼합 목록에서 기대 버전, 빈 목록과 오류별 응답, 정상 및 잘못된 아카이브 바이트를 고정합니다. 자료와 기대값 검증은 제품 전송 경계에 의존하지 않으며 별칭 실행 검증은 T016에서 완료합니다. `FR-009`, `SC-003`
- [x] T016 [P] [US-006] `packaging/Cadenza.SdkResolver/CadenzaSdkResolver.cs`에 시험 내부 전송 경계와 검증을 마친 패키지만 재사용하는 캐시 처리를 적용합니다. 선행 T015. **독립 검증** 정확 버전은 Resolver의 인덱스 요청 0건으로 위임합니다. 빈 버전, `latest`, `*`가 같은 최신 안정판을 선택하고 캐시 적중은 추가 다운로드 0건입니다. 패키지 ID 및 버전 불일치 또는 추출 실패 후 올바른 패키지 재시도에서 경로와 해시를 확인합니다. `FR-009`, `SC-003`

**단계 완료 기준** 다섯 SDK의 게시 증거 또는 미지원 근거와 Resolver 네 입력의 결과를 재현할 수 있습니다. 실측 전에는 해당 RID와 경로의 지원을 확정하지 않습니다.

## 4단계 지원 문서와 동일 후보의 세 OS 검증

- [x] T017 [P] [US-002] `README.md`와 `README.ko.md`의 Prompt 및 CI 사용 예시를 대조합니다. 선행 T005. **독립 검증** 공개 예시의 CI 주입, 기본값, 범위 오류와 비밀번호 비출력 설명이 패키지 테스트와 일치합니다. `FR-003`, `FR-004`, `SC-001`, `SC-002`
- [x] T018 [P] [US-004] `packaging/Cadenza.Agent/README.md`와 `packaging/Cadenza.Agent/README.ko.md`의 루프백 수신, 두 HTTP 경로, SSE와 이력 계약을 맞춥니다. 선행 T012. **독립 검증** 수신 주소, 외부 공개 범위, 두 도구 경로, LRU, 이력 누락 및 `store=false` 설명을 계약 시험과 대조합니다. `FR-005`, `FR-006`, `FR-007`, `SC-002`
- [x] T019 [P] [US-005] `spec.md`, `packaging/Cadenza.Web/README.md`, `packaging/Cadenza.Web/README.ko.md`, `packaging/Cadenza.SdkResolver/README.md`, `packaging/Cadenza.SdkResolver/README.ko.md`를 확인한 결과에 맞게 정리합니다. 선행 T014, T016. **독립 검증** AOT 지원과 도구 차단, 정확 버전 및 별칭의 공급 경로, 네트워크와 캐시 예외가 시험 증거에 대응합니다. `FR-008`, `FR-009`, `SC-003`
- [x] T020 [P] [US-001] `.github/workflows/ci.yml`과 `build/Test-CandidateEvidence.ps1`에서 1.0.17 후보 버전과 새 검사 ID를 선언하고 세 OS의 기존 회귀, 새 계약 및 게시 결과를 집계합니다. 선행 T001, T005, T012, T014, T016. **독립 검증** 정상 행렬은 합격하고 아티팩트 누락, 중복, 다른 후보 해시나 물리적 OS 또는 RID가 들어간 대조 증거는 실패합니다. `FR-001`, `FR-002`, `FR-004`~`FR-009`, `SC-001`~`SC-003`
- [x] T021 [US-001] `build/Test-CandidateEvidence.ps1`과 `tests/Cadenza.PackageTests/DocumentationTests.cs`를 사용해 동일 후보의 Windows, Linux, macOS 증거를 재조회하고 `artifacts/stabilization-1.0.17/final-verification.json`에 대조 결과와 증거 위치를 남깁니다. 선행 T017, T018, T019, T020. **독립 검증** 후보 7개와 SDK 조합 15개, 기본 Agent API 6건, Templates와 정확 버전 Resolver가 통과합니다. 새 테스트의 상태와 다섯 SDK의 실제 RID별 게시 결과 및 미지원 근거를 구분하고 필수 증거의 누락은 승인하지 않습니다. `FR-001`~`FR-009`, `SC-001`~`SC-003`

**단계 완료 기준** 세 OS가 같은 후보를 사용한 근거와 각 스토리의 성공 및 부정 시험을 확인할 수 있습니다. 제품 완료 판단은 `SC-001`~`SC-003`으로 내립니다.

## 5단계 AI-DX 진단 인계와 오프라인 결과

- [x] T022 [P] [DX-US-002] `artifacts/stabilization-1.0.17/diagnostic-handoff.json`을 제품 인계 산출물로 생성합니다. 선행 T005, T012, T016, T020. **독립 검증** Prompt, 바인딩, Resolver 중 재현 가능한 실패의 후보 식별자와 환경 지문, 고정 입력과 오류 및 개선 진단의 출처를 대조합니다. 각 쌍에서 바뀌는 항목은 공개 진단으로 한정하며 비공개 검사 입력을 전달하지 않습니다. 002 `T010`이 이 산출물을 소비합니다. `DX-FR-003`, `DX-FR-004`, `DX-SC-002`, `H5`
- [x] T023 [DX-US-002] `artifacts/stabilization-1.0.17/diagnostic-handoff.json`에서 002의 `research/ai-dx/tests/test_diagnostics.py` 및 `research/ai-dx/tests/fixtures/diagnostic-pairs.json` 신설 예정 경로와 오프라인 증거를 참조합니다. 선행 T022 및 002 `T010`, `T011`. **독립 검증** 002의 기본 오류와 개선 진단을 같은 실패와 한도에서 재생한 결과로 성공과 실패, 시간, 수정 라운드, 성공당 비용과 회귀 필드를 확인합니다. 002 `T014`, `T015`, `T016`, `T020`의 공통 준비와 `T021`의 승인 필요 상태를 참조하고 오프라인 결과로 실제 H5 평가를 완료 처리하지 않습니다. `DX-FR-003`, `DX-FR-004`, `DX-FR-006`, `DX-SC-002`, `H5`

**단계 완료 기준** 제품의 회귀 증거와 연구 채점 결과의 링크가 분리됩니다. 오프라인 쌍의 검증 결과와 실제 모델 평가의 별도 승인 또는 보류 상태를 기록합니다. [002 진단 작업 원본](../../002-cadenza-ai-dx/tasks.md#3단계-고정-실패와-진단-피드백의-오프라인-비교-dx-us-002-p1), [002 실제 평가](../../002-cadenza-ai-dx/tasks.md#5단계-별도-승인-범위의-실제-모델-및-호환성-평가)

## 실행 순서와 병렬 작업

T001, T002, T003은 공통 준비에서 병행할 수 있습니다. T002 이후에는 Prompt의 나머지 경로, SSE와 캐시의 시험 작성, Agent 바인딩의 시험 작성, 게시 픽스처, Resolver 시험을 각각 시작합니다. T007과 T009는 같은 Responses 구현 파일을 편집하므로 순서를 고정합니다. T012가 두 API의 전체 결과를 모은 후 T014가 게시 바이너리의 결론을 확인합니다. T017~T020은 각 선행 결과를 받은 뒤 파일별로 진행하고 T021에서 합칩니다. T022의 제품 자료 인계는 T021과 병행할 수 있습니다. T023은 002 재생 시험이 준비된 후 진행하며 제품의 T021과 순서 의존을 두지 않습니다. [실행 순서와 운영체제별 증거](./plan.md#4-실행-순서와-운영체제별-증거)

## 명세 추적표

| 명세 스토리와 기준 | 주요 작업 | 독립 증거 |
| --- | --- | --- |
| `US-001`, `FR-001`, `FR-002`, `FR-003`, `SC-001` | T001, T002, T017, T020, T021 | manifest 및 캐시 해시, 후보 제거, 15개 SDK 조합, 기본 Agent API 6건, Templates 및 정확 버전 Resolver |
| `US-002`, `FR-004`, `SC-002` | T003, T004, T005, T017, T020, T021 | 네 함수의 입력 우선순위, 기본값, 예외, EOF, 시간 제한, 비밀번호 비출력 |
| `US-003`, `FR-005`, `FR-006`, `SC-002` | T006~T009, T012, T018, T020, T021 | SSE 항목 순서, 두 API의 도구 소유권, 이력 256건 경계 및 후속 요청 |
| `US-004`, `FR-007`, `SC-002` | T010~T012, T018, T020, T021 | 비루프백 수신 거부와 루프백의 모델 목록, 헬스 및 두 POST 호환 |
| `US-005`, `FR-008`, `SC-003` | T013, T014, T019, T020, T021 | RID별 기본 및 NativeAOT 바이너리 결과, Web 두 경로, Agent 제한 |
| `US-006`, `FR-009`, `SC-003` | T015, T016, T019, T020, T021 | 정확 버전, 빈 버전, 별칭 두 종류, HTTP 및 캐시 출처, 패키지 오류와 재시도 |
| `DX-US-002`, `DX-FR-003`, `DX-FR-004`, `DX-FR-006`, `DX-SC-002`, `H5` | T022, T023 및 002 `T010`, `T011`, `T014`, `T015`, `T016`, `T020`, `T021` | 동일 실패의 두 진단에 대한 오프라인 인계와 판정, 실제 모델 평가의 별도 승인 기록 |

## 로컬 검증과 세 OS 완료 조건

2026년 12월 28일, WSL2에서 1.0.17 후보의 패키지 7개를 빌드하고 기준 커밋 `c3964683073eb404138b36bf7cbb020f307eb747`과 후보 버전 및 SHA-256을 대조했습니다. 로컬 후보는 변경이 있는 작업 트리에서 빌드했습니다. 최종 `1.0.17-local.3`을 Windows와 WSL2에서 각각 소비해 단위 테스트 13개와 패키지 테스트 22개를 통과했습니다. WSL2에서는 격리 의존성 피드의 누락을 보완했습니다. Agent에 대해서는 루프백 제한을 적용한 상태로 Kestrel의 HTTP/2 기본값을 유지하는지 두 OS에서 확인했습니다.

Linux x64의 `1.0.17-local.1`과 Windows x64의 `1.0.17-local.2`는 각 빌드의 기본 게시 사례 6개를 직접 실행했습니다. NativeAOT에서는 Console, Worker, Web 소스 생성 라우트, MCP stdio 초기화가 두 OS에서 통과했습니다. Web 단축 라우트는 실행했지만 `IL2026`과 `IL3050`을 확인했고, Agent의 반사 기반 도구 경로는 실행 검증을 통과하지 못했습니다. Windows는 Visual Studio의 x64 개발 환경으로 `link.exe` 오류를 해소했습니다. 두 후보의 SDK 5개에서 소스와 MSBuild 설정의 해시가 일치했습니다. Linux의 `1.0.17-local.2`에서 복원 또는 시간 제한으로 실패했던 Worker 기본 게시와 Web 소스 생성 라우트의 기본 및 NativeAOT 게시는 `1.0.17-local.3`에서 다시 실행해 통과했습니다.

Resolver는 Windows의 파일 기반 앱에서 빈 버전, `latest`, `*` 요청을 각각 실행해 공개 안정판 `1.0.16`의 `Sdk.props`를 가져오는 경로와 캐시 재사용을 확인했습니다. 정확 버전의 격리 후보 복원과 HTTP 및 패키지 오류는 자동 시험으로 대조했습니다. AI-DX 오프라인 시험 24개를 두 OS에서 통과했으며 제품 진단 쌍 3개와 합성 복구 결과 4건을 따로 기록했습니다. 합성 결과는 실제 H5 판정에 사용하지 않습니다.

로컬 근거는 `artifacts/stabilization-1.0.17/final-verification.json`에 모았습니다. 인수 집계는 Windows의 실제 근거와 합성 행렬 1건을 통과했고 잘못된 OS나 RID, 후보 해시 불일치, 행 누락과 중복, 실행 로그 누락을 각각 거부했습니다.

2026년 12월 28일, `3d1c39aed89d8adb4e0d1975903dd875a99b5973`에서 빌드한 `1.0.17-ci.52208280308.1`의 패키지 7개와 소비 근거를 내려받아 원격 집계와 대조했습니다. Windows x64, Linux x64, macOS ARM64에서 SDK 조합 15개, 기본 Agent API 6건, Templates 및 정확 버전 Resolver가 통과했습니다. 각 OS에서 단위 테스트 13개와 패키지 테스트 22개를 통과했습니다. [세 OS 검증 작업](https://github.com/rkttu/cadenza/actions/runs/52208280308/job/161452509380)

세 RID에서 기본 게시 사례 18개와 NativeAOT 사례 12개를 실행해 통과했습니다. NativeAOT 통과 범위는 Console, Worker, Web 소스 생성 라우트, MCP stdio 초기화입니다. Web 단축 라우트와 Agent의 반사 기반 도구 경로 6개는 NativeAOT 지원 범위에서 제외했습니다. 각 보고서에 실행 결과와 트리밍 및 AOT 경고를 남겼습니다. [Windows x64](https://github.com/rkttu/cadenza/actions/runs/52208280308/job/161446131117), [Linux x64](https://github.com/rkttu/cadenza/actions/runs/52208280308/job/161446131131), [macOS ARM64](https://github.com/rkttu/cadenza/actions/runs/52208280308/job/161446131119)

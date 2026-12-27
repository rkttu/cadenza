# 1.0.16 작업 목록 후보 패키지 실행 검증

- **상태** 1.0.16 후보의 세 OS 검증 완료
- **입력** [기준선 명세](./spec.md), [1.0.16 구현 계획](./plan.md), [Spec Kit 작업 목록 템플릿](https://github.com/github/spec-kit/blob/main/templates/tasks-template.md)
- **대상** `US-001`, `FR-001`, `FR-002`, `FR-003`, `SC-001`

체크박스에는 작업별 완료 여부를 표시합니다. `[P]`는 명시된 선행 작업을 마친 뒤 파일 변경이 겹치지 않는 작업과 병렬로 진행할 수 있다는 뜻입니다. `[US-001]`은 기준선 스토리의 ID입니다. 파일 경로는 저장소 루트 기준입니다. [기준선의 사용자 시나리오](./spec.md#L55)

## 1단계 시험 프로젝트 준비

- [x] T001 [P] [US-001] `tests/Cadenza.UnitTests/Cadenza.UnitTests.csproj`를 신설합니다. `net10.0`, 호환성을 확인한 고정 버전의 xUnit과 테스트 SDK, 공통 및 Agent 단위 검증에 필요한 기존 소스 링크와 프레임워크 참조를 설정합니다. 선행 없음. `FR-002`
- [x] T002 [P] [US-001] `tests/Cadenza.PackageTests/Cadenza.PackageTests.csproj`를 신설합니다. 단위 테스트와 같은 테스트 도구 버전, 프로세스 및 HTTP 테스트에 필요한 참조, 리졸버 DLL을 로드할 MSBuild 프레임워크 참조를 설정합니다. 제품 소스 링크는 넣지 않습니다. 선행 없음. `FR-002`

**완료 기준** 두 프로젝트에서 별도로 `dotnet test`를 시작할 수 있으며 테스트 도구 의존성이 제품 패키지 구성에 포함되지 않습니다.

## 2단계 후보 집합과 격리 환경

- [x] T003 [P] [US-001] `build/New-CandidateManifest.ps1`을 신설합니다. 일곱 기대 ID에 대해 ZIP 메타데이터의 ID, 버전, 전체 커밋과 파일 SHA-256을 대조하고, 동일한 방식으로 내려받은 후보를 검증할 수 있게 합니다. manifest에 빌드 실행과 시도 번호, 실제 SDK 버전, 패키지별 값을 기록합니다. 선행 T001, T002. `FR-001`
- [x] T004 [US-001] `tests/Cadenza.PackageTests/TrialWorkspace.cs`를 신설합니다. 정상 시험과 후보 제거 시험에 별도 루트, 피드, 패키지 및 HTTP 캐시, `NuGet.Config`, 파일 기반 앱 작업 경로를 사용합니다. 소스 매핑과 후보 버전 렌더링, 실제 SDK import 및 캐시 해시 수집, 테스트 자식 프로세스의 시간 제한과 정리를 구현합니다. 선행 T002, T003. `FR-001`, `FR-002`
- [x] T005 [P] [US-001] `packaging/Cadenza.Templates/Cadenza.Templates.proj`와 `packaging/Cadenza.Templates/Cadenza.Templates.nuspec`에서 중간 출력에 복사한 다섯 스타터에 패키징 버전을 반영합니다. 패키지 소개의 변종 수를 5개로 맞춥니다. 선행 T001, T002. `FR-001`, `FR-002`, `FR-003`
- [x] T006 [P] [US-001] `packaging/Cadenza.SdkResolver/Cadenza.SdkResolver.csproj`가 명시한 전체 `RepositoryCommit`과 정확한 후보 버전으로 패키징하는지 확인하고, 누락이나 불일치가 있는 경우 해당 메타데이터 전달을 보완합니다. `tools/net10.0/`의 DLL과 XML을 유지합니다. 선행 T001, T002. `FR-001`
- [x] T007 [US-001] `build/Cadenza.Packaging.proj`를 통해 빈 출력 폴더에 후보를 한 번 패키징하고 `build/New-CandidateManifest.ps1`로 7개 파일을 대조합니다. 별도 검증 사본에서 아카이브 누락과 메타데이터 불일치가 각각 실패하는지 확인합니다. 선행 T003, T005, T006. `FR-001`

**완료 기준** 후보 7개를 패키징하고 독립 검사로 다시 대조할 수 있습니다. 격리 소비 환경을 생성할 수 있으며 이전 복원 상태를 재사용하지 않습니다. 3단계는 T004와 T007까지 마친 후 시작합니다.

## 3단계 US-001 후보를 실제로 소비하는 사용자 흐름 (P1)

후보 manifest와 `.nupkg` 7개를 제공하면 로컬 및 각 CI 러너에서 `dotnet test tests/Cadenza.UnitTests/Cadenza.UnitTests.csproj`와 `dotnet test tests/Cadenza.PackageTests/Cadenza.PackageTests.csproj`를 따로 수행할 수 있습니다. 후보 테스트에는 해당 빌드의 아티팩트 위치와 manifest를 명시적으로 전달합니다. OS별 실행 증거를 남기며 모델 계정과 서비스 키를 사용하지 않습니다. [계획의 검증 및 완료 기준](./plan.md#실패-조건과-완료-기준)

### 단위 및 패키지 소비 통합 테스트

- [x] T008 [P] [US-001] `tests/Cadenza.UnitTests/CoreTests.cs`를 신설해 `Fs`의 UTF-8 파일 왕복과 BOM 여부, `Json`의 소스 생성 컨텍스트 왕복을 확인합니다. 선행 T001, T004, T007. `FR-002`
- [x] T009 [P] [US-001] `tests/Cadenza.UnitTests/AgentRequestTests.cs`를 신설해 Chat Completions의 요청 DTO와 Responses의 메시지 및 함수 결과 매핑을 고정 입력으로 확인합니다. 기존 내부 경로는 요청 DTO와 인메모리 HTTP 문맥으로 검증합니다. 선행 T001, T004, T007. `FR-002`
- [x] T010 [P] [US-001] `tests/Cadenza.PackageTests/CandidateSourceTests.cs`를 신설해 각 변종의 후보 SDK를 제외한 피드와 별도 빈 캐시에서 후보 버전 복원이 실패하는지 확인합니다. 작업별 로그의 SDK ID와 버전을 대조해 일반 컴파일 또는 네트워크 오류를 구분합니다. 선행 T004, T007. `FR-001`
- [x] T011 [P] [US-001] `tests/fixtures/console/app.cs`와 `tests/Cadenza.PackageTests/ConsolePackageTests.cs`를 신설합니다. 후보를 고정해 파일 기반 앱에서 UTF-8 출력, 성공 코드와 지정한 실패 코드, 실제 SDK 복원 근거를 확인합니다. 선행 T004, T007. `FR-001`, `FR-002`
- [x] T012 [P] [US-001] `tests/fixtures/worker/app.cs`와 `tests/Cadenza.PackageTests/WorkerPackageTests.cs`를 신설합니다. 시작 표식 후 호스트 정상 종료를 요청해 취소 토큰, 종료 표식, 종료 코드 0과 실제 SDK 복원 근거를 확인합니다. 선행 T004, T007. `FR-001`, `FR-002`
- [x] T013 [P] [US-001] `tests/fixtures/web/app.cs`와 `tests/Cadenza.PackageTests/WebPackageTests.cs`를 신설합니다. 루프백의 임시 포트에서 HTTP 상태 200과 고정 본문, 실제 SDK 복원 근거를 확인합니다. 선행 T004, T007. `FR-001`, `FR-002`
- [x] T014 [P] [US-001] `tests/fixtures/mcp/app.cs`와 `tests/Cadenza.PackageTests/McpPackageTests.cs`를 신설합니다. 초기화와 초기화 완료 알림, 목록 조회와 시험 도구 호출을 실행해 결과, 표준 출력 채널과 실제 SDK 복원 근거를 확인합니다. 선행 T004, T007. `FR-001`, `FR-002`
- [x] T015 [P] [US-001] `tests/fixtures/agent/app.cs`, `tests/fixtures/agent/DeterministicChatClient.cs`, `tests/Cadenza.PackageTests/AgentPackageTests.cs`를 신설합니다. 고정 응답 백엔드를 써서 Chat Completions와 Responses의 HTTP 상태, 응답 구조와 텍스트를 각각 검증하고 실제 SDK 복원 근거를 기록합니다. 선행 T004, T007. `FR-001`, `FR-002`
- [x] T016 [P] [US-001] `tests/Cadenza.PackageTests/TemplatePackageTests.cs`를 신설합니다. 후보 Templates를 별도 등록 경로에 설치해 짧은 이름 5개와 콘솔 별칭의 `.cs` 생성, 대상 SDK ID 및 후보 버전을 확인하고 생성한 Console을 실행합니다. 선행 T004, T005, T007. `FR-001`, `FR-002`
- [x] T017 [P] [US-001] `tests/Cadenza.PackageTests/ResolverPackageTests.cs`를 신설합니다. 후보 Resolver의 DLL과 XML을 대조하고 추출 DLL을 로드해 정확한 버전을 위임하는 동작을 확인합니다. 임시 MSBuild 리졸버 디렉터리를 사용한 후보 복원에서 기본 해석 경로가 성공하는지 확인합니다. 선행 T004, T006, T007. `FR-001`, `FR-002`

**완료 기준** 대상 OS 한 곳의 통합 결과에서 다섯 SDK, Agent 두 API, 후보 제거 대조와 보조 패키지 결과를 각각 구별할 수 있습니다. 단위 테스트는 후보 피드 구성과 독립적으로 실행할 수 있습니다.

### 3개 OS의 CI 연결과 실행 증거

- [x] T018 [P] [US-001] `build/Test-CandidateEvidence.ps1`을 신설해 패키지 manifest의 해시와 실행, 시도, 전체 커밋, 조합 ID 및 OS별 시험 결과를 대조합니다. 누락, 중복, 혼입, 테스트 실패 또는 근거 미첨부를 실패 처리합니다. 선행 T003, T004, T007. `FR-001`, `FR-002`, `SC-001`
- [x] T019 [US-001] `.github/workflows/ci.yml`에 후보 업로드, 동일 후보 다운로드, 세 OS 테스트와 종료 집계를 연결합니다. 기존 세 OS 패키징을 유지하고 Linux에서 검사한 후보만 소비 작업에 공급합니다. OS별 증거와 단위 및 통합 TRX를 업로드하며 게시 없이 후보 결과를 집계합니다. 선행 T008, T009, T010, T011, T012, T013, T014, T015, T016, T017, T018. `FR-001`, `FR-002`, `SC-001`

**완료 기준** 동일 후보의 SDK와 OS 조합 15개를 모두 통과합니다. Agent 두 API 결과 합계 6건과 각 OS의 Templates, Resolver 및 후보 제거 대조 결과를 확인합니다. 필요한 결과가 누락되거나 후보 식별자가 다르면 집계가 실패합니다.

## 4단계 사용 문서 정비와 최종 대조

- [x] T020 [P] [US-001] `README.md`, `README.ko.md`를 정비합니다. 패키지 7개의 구성, 확인한 정확한 버전 예시, CI의 단일 후보 소비 검증, Templates와 Resolver 검증 범위를 맞춥니다. 선행 T019. `FR-003`
- [x] T021 [P] [US-001] 루트 `spec.md`에서 `1.0.155` 예시와 기존 배포 CI 설명을 현재 버전 및 실제 실행 범위와 맞춥니다. `specs/001-cadenza-baseline/spec.md`는 구현 전 조사 근거로 보존합니다. 선행 T019. `FR-003`
- [x] T022 [P] [US-001] `skills/cadenza/SKILL.md`, `AGENTS.md`, `CONVENTIONS.md`, `.claude/skills/cadenza/SKILL.md`, `.github/copilot-instructions.md`, `.continue/rules/cadenza.md`, `.cursor/rules/cadenza.mdc`의 버전 안내와 명세, 샘플, 위키 링크를 대조하고 차이가 있는 곳만 정비합니다. 선행 T019. `FR-003`
- [x] T023 [US-001] `tests/Cadenza.PackageTests/DocumentationTests.cs`를 신설해 한영 README의 패키지 수, 루트 명세의 버전 오기, 기준 스킬과 어댑터의 저장소 링크를 대조합니다. 외부 문서 링크는 별도 검토 결과를 기록합니다. 선행 T020, T021, T022. `FR-003`
- [x] T024 [US-001] `.github/workflows/ci.yml` 실행 결과와 `build/Test-CandidateEvidence.ps1`의 최종 집계로 7개 산출물, 15개 SDK 조합, Agent API 6건, 보조 패키지, 단위 및 통합 테스트, 문서 검증을 대조합니다. 단계별 산출물과 실패 기록의 접근 경로를 남깁니다. 선행 T019, T023. `FR-001`, `FR-002`, `FR-003`, `SC-001`

**완료 기준** 한영 설명이 확인한 후보와 CI의 시험 범위에 일치하며, 최종 증거 집계가 `SC-001`과 대조됩니다. 공개 패키지 게시와 GitHub 릴리스 생성은 이 작업 목록에 포함하지 않습니다. [기준선 성공 조건](./spec.md#L156)

## 실행 순서와 추적표

T001과 T002를 준비한 뒤 2단계의 후보 manifest 및 패키징과 격리 환경을 구성합니다. T011의 콘솔 실행과 T010의 후보 제거 대조를 먼저 검증하면 패키지 공급 경로를 확인한 상태에서 나머지 시험을 추가할 수 있습니다. T008부터 T018까지는 각 체크박스의 선행 작업을 마친 뒤 파일이 겹치지 않는 그룹으로 진행할 수 있습니다. T019는 전체 시험을 CI에 연결하며 T020부터 T022까지는 CI 범위를 확인한 뒤 독립적으로 정비할 수 있습니다. T023의 문서 검증과 T024의 전체 집계로 마무리합니다.

| 명세 ID | 작업 연결 | 검증 결과 |
| --- | --- | --- |
| `US-001`, `FR-001` | T003, T004, T005, T006, T007, T010, T011, T012, T013, T014, T015, T016, T017, T018, T019, T024 | 패키지 7개의 출처, 격리 캐시의 후보 사용, 후보 제거 시 복원 실패 |
| `US-001`, `FR-002` | T001, T002, T004, T005, T008, T009, T011, T012, T013, T014, T015, T016, T017, T018, T019, T024 | 단위 및 통합 TRX, SDK 조합 15개와 Agent API 6건의 결과, Templates와 Resolver |
| `US-001`, `FR-003` | T005, T020, T021, T022, T023, T024 | 패키지 수, 유효한 버전, 문서 링크와 검증 범위 |
| `SC-001` | T018, T019, T024 | 후보 식별자와 OS별 시험 결과 및 문서 완료 증거의 최종 대조 |

## 로컬 검증 결과와 전체 행렬 대기 조건

2026년 12월 27일, 기준 커밋 `e577c13efcf9bcf25a8f16eedcaf3538313dc7b5`의 작업 트리에 구현을 더해 로컬 후보 `1.0.16-local.20261227180001`을 만들었습니다. `artifacts/candidate-20261227180001/candidate-manifest.json`에서 패키지 7개의 버전, 전체 커밋 및 SHA-256을 대조했습니다. manifest는 작업 트리 변경 여부를 `true`로 기록합니다.

Windows와 WSL2의 Linux에서 동일 후보를 사용했습니다. 각 OS의 단위 테스트 4개와 패키지 및 문서 테스트 14개가 통과했습니다. `artifacts/evidence-20261227180001-verified/summary-local.json`은 SDK 조합 10개와 Agent API 4건을 기록합니다. 같은 폴더의 OS별 `unit.trx`, `package.trx`와 `checks/`에서 각 결과를 확인할 수 있습니다. 양쪽 OS에서 후보 SDK를 하나씩 제거한 복원이 다섯 차례씩 실패했습니다. 패키지 누락, 커밋 불일치, 증거 누락 및 중복, 다른 manifest 해시와 실패 TRX는 검증기가 거부했습니다.

Linux에서도 별도로 일곱 패키지를 빌드해 `artifacts/candidate-linux-pack-20261227180001/candidate-manifest.json`과 대조했습니다. OS별 소비 집계에는 이 별도 빌드를 합산하지 않았습니다.

T019의 워크플로 연결은 actionlint 1.7.11로 검사했습니다. T023에서 저장소 내부 링크는 문서 테스트로 대조하고 수정한 외부 위키 링크는 별도로 확인했습니다. [편집기 설정](https://github.com/rkttu/cadenza/wiki/Editor-Setup), [문제 해결](https://github.com/rkttu/cadenza/wiki/Troubleshooting), [단일 바이너리 배포](https://github.com/rkttu/cadenza/wiki/Deployment-Single-Binary)

로컬 실행에서는 macOS 증거를 수집하지 않았습니다. 기본 집계 명령은 macOS 실행 결과가 빠지면 전체 행렬 확인을 실패 처리합니다.

## 세 OS의 동일 후보 검증 결과

`validation/cadenza-1.0.16`의 `bf8d0adda4e73428058095625277a91d088ef8ba`에서 GitHub Actions가 Linux에서 만든 후보 `1.0.16-ci.52110654750.1`의 패키지 7개를 세 OS에서 검증했습니다. 내려받은 manifest, 패키지, 개별 검증 기록과 TRX를 재집계해 각 OS에서 단위 테스트 4개와 패키지 및 문서 테스트 14개, 총 SDK 조합 15개와 Agent API 6건을 확인했습니다. [원격 검증과 산출물](https://github.com/rkttu/cadenza/actions/runs/52110654750)

같은 실행의 AI-DX 검증도 후보의 manifest 해시와 전체 커밋을 대조했습니다. 연구 판정은 [AI-DX 작업 목록](../002-cadenza-ai-dx/tasks.md#원격-격리-실행과-후보-증거의-대조)에 기록했습니다.

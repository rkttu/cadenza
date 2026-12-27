# Cadenza AI-DX 오프라인 검증

합성 예비 기록을 재생하거나 001의 후보 패키지 및 검증 요약을 읽습니다. Python 3.12 이상 표준 라이브러리를 사용합니다. 아래 명령의 실행 위치는 이 디렉터리입니다.

```text
python -B -m unittest discover -s tests
python -B -m cadenza_ai_dx replay --config config/study.example.json --cases tests/fixtures/pilot/cases.json
python -B -m cadenza_ai_dx verify-pilot-sources --cases tests/fixtures/pilot/cases.json --source-root ../../tests/fixtures
python -B -m cadenza_ai_dx grade-record --observations PATH_TO_SYNTHETIC_OBSERVATIONS --rubric PATH_TO_SEPARATE_SYNTHETIC_RUBRIC
python -B -m cadenza_ai_dx verify-candidate PATH_TO_CANDIDATE_DIRECTORY --summary PATH_TO_CANDIDATE_SUMMARY
python -B -m cadenza_ai_dx verify-registration PATH_TO_PROTECTED_PREREGISTRATION_JSON
```

로컬 요약은 확인한 OS만 기록합니다. 후보 검증 상태와 합성 생성물 채점 결과는 각각 별도 필드에 남습니다. 재생은 저장된 관찰값을 판정하며 모델이나 Docker를 호출하지 않습니다. 실제 생성 코드의 컨테이너 실행은 격리와 리소스 제한을 검증한 뒤 진행할 후속 작업입니다. [AI-DX 계획](../../specs/002-cadenza-ai-dx/plan.md), [001 후보 검증 계획](../../specs/001-cadenza-baseline/plan.md)

사전 등록 검사도 오프라인으로 실행합니다. `origin`이 `registered`인 설정에는 후보 버전과 커밋, 고정 모델 스냅숏, 실행 환경, 예산 및 자원 한도를 적습니다. `inputs`에는 `candidate`, `corpus`, `hidden`, `materials`, `pricing`, `tool`, `settings`의 등록 파일을 상대 경로와 SHA-256으로 지정합니다. 검사 결과에는 등록 식별자, 설정 해시와 대조한 파일 수만 남깁니다.

## 예비 과제의 고정 소스와 판정 기록

`verify-pilot-sources`는 001의 정상 소스와 [예비 과제 목록](tests/fixtures/pilot/cases.json)에 지정한 경계 변형을 읽어 과제별 파일 목록과 두 소스 해시를 출력합니다. `--candidate`를 지정하면 검증한 패키지 버전을 소스 지시문에 반영한 뒤 해시를 계산합니다. 입력은 Console 인자 `0`, Worker 시작 후 표준 입력 `stop`, Web의 `GET /candidate`, MCP의 `echo_candidate("ping")`, Agent 두 API의 `ping`입니다. 구체적인 호출 형식은 [001 패키지 테스트](../../tests/Cadenza.PackageTests/)에서 확인할 수 있습니다.

`grade-record`는 합성 관찰과 합성 채점 기준을 서로 다른 디렉터리에서 읽습니다. 두 파일에 `schemaVersion: 1`, `origin: synthetic`, 동일한 `taskId`를 기록합니다. 관찰 기록의 `snapshots.initial`과 `snapshots.final`에는 각각 `sha256`과 `fields`를, 채점 파일의 `expected`에는 기능 및 적용 가능한 회귀와 비기능 기준을 넣습니다. 출력은 단계별 해시와 판정, 후보 검증 상태를 기록합니다. 실제 비공개 채점 환경의 검증과 C# 코드 실행은 [격리 확인 작업](../../specs/002-cadenza-ai-dx/tasks.md#후속-로컬-검증과-컨테이너-실행-조건)에서 따로 추적합니다.

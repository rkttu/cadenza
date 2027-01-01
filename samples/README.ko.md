# Cadenza 샘플

> [English](README.md)로 보기.

《Cadenza로 시작하는 파일 기반 C# 프로그래밍》의 01~13장 예제는 [책 실습 폴더](file-based-csharp-book/)에서 확인할 수 있습니다. 책 예제는 Cadenza 1.0.17을 사용합니다.

각 `.cs` 파일은 file-based 프로그램 한 장으로 완결된 예시입니다 — 다음 명령으로 실행:

```bash
dotnet run <file>.cs
```

각 샘플의 `#:sdk` 줄에는 최신 게시 버전을 정확히 핀해야 합니다 (현재 이 폴더의 파일들은 `Cadenza@1.0.15`, `Cadenza.Worker@1.0.15`, `Cadenza.Web@1.0.15`, `Cadenza.Mcp@1.0.15`, `Cadenza.Agent@1.0.15`로 고정). MSBuild SDK 참조는 정확한 버전만 받습니다 — 자세한 내용은 위키 [Troubleshooting](https://github.com/rkttu/cadenza/wiki/Troubleshooting) 페이지 참고.

## 콘솔 스크립트 (`#:sdk Cadenza@...`)

| 샘플 | 보여주는 것 |
| --- | --- |
| [`console-hello.cs`](console-hello.cs) | 최소 — `Glob`, `ReadText`, `WriteLine` |
| [`console-count-files.cs`](console-count-files.cs) | 재귀 `Glob` + LINQ grouping |
| [`console-deploy-guard.cs`](console-deploy-guard.cs) | git 상태 읽는 `Capture`, 빌드 단계 `Run`, 실패 분기 `Env.Exit` |
| [`console-http-fetch.cs`](console-http-fetch.cs) | source-generated `JsonSerializerContext` 기반 `Http.GetJson` (AOT-clean) |
| [`console-prompt-setup.cs`](console-prompt-setup.cs) | 네 가지 `Prompt.*` 헬퍼 + CI fallback 패턴 |

## 워커 스크립트 (`#:sdk Cadenza.Worker@...`)

| 샘플 | 보여주는 것 |
| --- | --- |
| [`worker-heartbeat.cs`](worker-heartbeat.cs) | 우아한 종료 가능한 최소 주기 루프 |
| [`worker-polling.cs`](worker-polling.cs) | 타입화된 `Worker.Config<T>`, 주기 HTTP probe, `Log.Info/Warn/Debug` |

## 웹 스크립트 (`#:sdk Cadenza.Web@...`)

| 샘플 | 보여주는 것 |
| --- | --- |
| [`web-minimal.cs`](web-minimal.cs) | Minimal API record binding으로 hello + health + echo |
| [`web-todo-api.cs`](web-todo-api.cs) | in-memory store 위 `Get`/`Post`/`Put`/`Delete` 풀 CRUD |

## MCP 서버 스크립트 (`#:sdk Cadenza.Mcp@...`)

| 샘플 | 보여주는 것 |
| --- | --- |
| [`mcp-files.cs`](mcp-files.cs) | 최소 MCP 서버 — `Tool` 등록 + stdio transport `Run` |
| [`mcp-extended.cs`](mcp-extended.cs) | 풀 primitive 세트 — `Tool` (외부 API), `Resource` (고정 URI), `Prompt` (템플릿), `Log.Info` (stderr) |

Cadenza.Mcp 서버는 Claude Desktop 설정에 다음을 추가해 등록:

```json
{
  "mcpServers": {
    "cadenza-files": {
      "command": "dotnet",
      "args": ["run", "/absolute/path/to/mcp-files.cs"]
    }
  }
}
```

**중요**: Cadenza.Mcp는 의도적으로 `WriteLine` / `Write` / `ReadLine`을 Tier 1 bare name으로 노출하지 않습니다. stdio MCP 서버는 stdout으로 JSON-RPC를 보내므로, 사용자 코드가 stdout에 무언가 적으면 클라이언트 연결이 끊깁니다. 진단 출력은 `Log.*`를 사용하세요 — `ILogger`를 통해 stderr로 라우팅됩니다.

## AI 에이전트 스크립트 (`#:sdk Cadenza.Agent@...`)

| 샘플 | 보여주는 것 |
| --- | --- |
| [`agent-basic.cs`](agent-basic.cs) | 최소 에이전트 — `Tool` 등록 + `UseOllama` + `Run` (`localhost:8080`의 OpenAI 호환 HTTP 서버) |
| [`agent-rag-folder.cs`](agent-rag-folder.cs) | 폴더 위 RAG 패턴 — 모델이 호출 시점을 결정하는 `search_docs` / `read_doc` 도구 |
| [`agent-codex-backend.cs`](agent-codex-backend.cs) | Codex CLI 백엔드 — `wire_api = "responses"` config 스니펫 포함, 모델은 Ollama |
| [`agent-codex-openrouter.cs`](agent-codex-openrouter.cs) | [OpenRouter](https://openrouter.ai/)의 임의 모델(Claude / GPT / Gemini / Llama / …) 위에 Codex CLI 얹기 — Cadenza 통해 프록시 |
| [`agent-multi-llm.cs`](agent-multi-llm.cs) | `LLM_BACKEND` 환경변수로 시작 시 `Ollama` / `OpenAI` / `Anthropic` / `Azure OpenAI` 선택 |
| [`agent-openrouter.cs`](agent-openrouter.cs) | [OpenRouter](https://openrouter.ai/)를 통한 라우팅 (API 키 하나로 수백 개 모델) — `UseChatClient` + 커스텀 OpenAI endpoint 패턴 |
| [`agent-console-repl.cs`](agent-console-repl.cs) | `Run()` 대신 `ChatLoop()` — HTTP 서버 없는 대화형 콘솔 |

`Cadenza.Agent`에 OpenAI 호환 클라이언트를 연결:

```bash
export OPENAI_BASE_URL=http://localhost:8080/v1
export OPENAI_API_KEY=any-non-empty-string
codex      # 또는 aider, continue, cursor, sgpt, …
```

## 단일 바이너리 배포

이 샘플들 중 어느 것이든 self-contained 바이너리로 배포할 수 있습니다:

```bash
dotnet publish console-deploy-guard.cs -r linux-x64 -c Release
```

전체 배포 매트릭스(압축, AOT opt-in, 컨테이너 packaging)는 위키 [Deployment — Single Binary](https://github.com/rkttu/cadenza/wiki/Deployment-Single-Binary)와 [Deployment — Container](https://github.com/rkttu/cadenza/wiki/Deployment-Container) 페이지 참고.

# Cadenza.Web

> [English](README.md)로 보기.

`Cadenza.Web`은 Cadenza SDK 가족의 웹 / Minimal API 변종입니다 — `Microsoft.NET.Sdk.Web` 위에 얹은 단일 파일 스크립팅 MSBuild SDK.

## 라우트 구성과 NativeAOT

기본 게시는 런타임 컴파일 경로를 사용합니다. NativeAOT를 선택할 때는 스크립트의 호출부에서 `Web.App.MapGet` 또는 `MapPost`를 직접 호출하고, `Web.App`에 접근하기 전에 `Web.Services`에서 소스 생성 JSON 형식을 등록합니다. `Web.Get`과 `Post` 등의 단축 API는 동적으로 요청 인자를 바인딩합니다. 지원 범위는 대상 RID의 게시와 바이너리 실행 결과 및 트리밍 경고를 기준으로 확인합니다.

## 빠르게 시작

`api.cs` 파일 생성:

```csharp
#!/usr/bin/env dotnet run
#:sdk Cadenza.Web@1.0.15

Get("/", () => "Hello from Cadenza.Web");
Get("/health", () => new { status = "ok", time = DateTime.UtcNow });

await Run();
```

iteration 실행:

```bash
dotnet run api.cs
```

자체 포함 단일 바이너리로 publish:

```bash
dotnet publish api.cs -r linux-x64 -c Release
```

전체 명세는 [프로젝트 저장소](https://github.com/rkttu/cadenza) 참고.

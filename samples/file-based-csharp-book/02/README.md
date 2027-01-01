# 02. 허용 한도를 코드로 옮기는 법

[전체 예제 목차](../README.md) | [위키독스 본문](https://wikidocs.net/528851)

[check.cs](check.cs)는 한 파일에서 입력 사례 아홉 개를 검사하고 판단 함수까지 정의합니다. 이 스냅샷의 명령행 인수에는 의미를 부여하지 않습니다.

```powershell
dotnet run --file ./check.cs
```

아홉 줄 중 처음 네 줄은 `allow`, `allow`, `blocked`, `allow`입니다. 나머지 다섯 줄은 서비스 이름 누락, 건수 누락, 한도 누락, 음수 건수, 음수 한도를 구분합니다.

## 의도적인 경계값 오류

[오류 예제](variants/check.exclusive.cs)는 `<=`를 `<`로 바꾼 완성 파일입니다. 아래 실행에서는 두 번째 사례가 `Expected allow; got blocked.` 예외를 일으킵니다. 정상 예제를 다시 실행하면 아홉 사례를 모두 확인할 수 있습니다.

```powershell
dotnet run --file ./variants/check.exclusive.cs
```

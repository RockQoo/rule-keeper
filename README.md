# rule-keeper

Claude Code가 작업을 끝내기 직전에 C#·C++ 코딩 컨벤션을 검사하는 도구다.
위반이 있으면 작업을 끝내지 못하게 막고, 위반 목록을 에이전트에게 돌려줘 고치게 한다.

```text
rule-keeper: D:\src\MyGame에서 막는 위반 2건 (1/3번째). 고친 뒤 다시 끝낸다. 보고서: .rule-keeper\report.md

- Server/Session.cs:12 RKCS014 error: 필드 'count'는 '_' 접두사 다음에 camelCase 이름을 쓴다
- Server/Session.cs:20 RKCS011 warning: 'int' 대신 'Int32'를 쓴다

고치는 법:
- RKCS014: 인스턴스 필드는 _camel, static은 s_camel, [ThreadStatic]은 t_camel로 바꾸고 모든 참조를 함께 바꾼다.
- RKCS011: 진단이 말한 크기 있는 이름(Int32, Int64, Byte 등)으로 바꾼다.
```

## 무엇을 해 주나

- **새로 생긴 위반만 막는다.** 이미 있던 위반은 baseline에 적어 두고 넘어간다.
- **켠 저장소만 검사한다.** 저장소 최상위에 `rule-keeper.json`이 있을 때만 돈다.
- **고칠 수 없는 문제는 막지 않는다.** 도구가 없거나 빌드가 실패하면 사람에게 알리기만 한다.
- **규칙을 끄려면 이유가 필요하다.** 이유를 적고 끈 곳은 작업이 끝날 때 사람에게 알린다.

## 사용법

.NET 10 SDK가 필요하다. C++을 검사하려면 LLVM(clang-tidy, libclang)도 필요하다.

**1. 설치** — `dist/rule-keeper/`에 실행 파일을 만든다.

```powershell
powershell -File tools/publish.ps1
```

**2. 훅 걸기** — `~/.claude/settings.json`에 Stop 훅 하나를 건다.

```json
{
  "hooks": {
    "Stop": [
      { "hooks": [ { "type": "command", "command": "<rule-keeper 경로>/rule-keeper.exe hook", "timeout": 900 } ] }
    ]
  }
}
```

**3. 저장소 켜기** — 검사할 저장소 최상위에 `rule-keeper.json`을 둔다.

```json
{
  "csharp": { "targets": ["Server/Server.slnx"] },
  "cpp": { "vcxproj": ["Server/**/*.vcxproj"] }
}
```

**4. 기존 위반 적어 두기** — 처음 켤 때 한 번 baseline을 만들어 커밋한다.

```powershell
rule-keeper baseline --repo <대상 경로>
```

이제 Claude Code가 그 저장소에서 작업을 끝낼 때마다 검사한다. 직접 돌리려면 `rule-keeper check --repo <대상 경로>`를 쓴다.

## 규칙

- **이름**: 필드 `_camel`·`s_camel`, bool은 `is`/`has`/`can`…, 컬렉션은 복수형(사전형을 키로 하나씩만 쓰면 단수도), 인터페이스 `I...`, 추상 클래스 `...Base`
- **크기**: 메서드 30줄, 타입 300줄, 파일 500줄, 줄 120자
- **모양**: 크기가 드러나는 정수(`Int32`, `int32_t`), 접근 한정자 명시, 매직 넘버 금지, 줄 끝 주석 금지
- **C#**: `var`, `readonly`, `sealed`, MS 기본 공백 서식
- **C++**: `const`, `[[nodiscard]]`, `explicit`, `override`, `#pragma once`, `enum class`

전체 규칙은 [C# 규칙](docs/rules-csharp.md), [C++ 규칙](docs/rules-cpp.md)에 있다.

## 더 보기

| 문서 | 내용 |
|---|---|
| [docs/hook.md](docs/hook.md) | 명령, 종료 코드, 훅이 하는 일 |
| [docs/config.md](docs/config.md) | `rule-keeper.json` 항목, baseline, 규칙 끄기 |
| [docs/development.md](docs/development.md) | 구조, 빌드, 자기 검사 |

## 라이선스

MIT. [LICENSE](LICENSE)를 본다.

C# 분석기와 빌드 주입 방식 일부는 MIT 라이선스로 공개된 CSharpRuleKeeper에서 가져와 고쳤다. 원본 저작권 고지는 LICENSE에 있다.

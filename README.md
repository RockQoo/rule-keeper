# rule-keeper

rule-keeper는 코딩 에이전트(Claude Code)가 작업을 끝내기 직전에 코딩 컨벤션을 검사하는 도구다.
Stop 훅으로 불리고, 새로 생긴 위반이 있으면 작업을 끝내지 못하게 막고 위반 목록을 에이전트에게 돌려준다. 에이전트는 그 목록을 보고 코드를 고친다.

- 검사기는 언어마다 하나씩 붙는다. 지금은 C# 검사기와 C++ 검사기가 있다.
- 검사는 opt-in이다. 저장소 최상위에 `rule-keeper.json`이 있을 때만 검사한다.
- 기존 위반은 `rule-keeper-baseline.json`에 적어 두고, 새로 생긴 위반에만 막는다.
- 막는 기준은 warning 이상이다. info(suggestion)는 보고서에만 적는다.
- 도구가 없거나 빌드가 실패하거나 시간을 넘기는 등 에이전트가 고칠 수 없는 문제는 막지 않고 사람에게만 알린다.

## 구조

```
rule-keeper (명령 하나)
 ├─ RuleKeeper.Core               대상 저장소 찾기, 바뀐 파일, 설정, baseline, 보고서, 종료 코드, Stop 훅
 ├─ RuleKeeper.CSharp             C# 검사기: 대상을 한 번 빌드하며 분석기와 .NET 내장 검사를 붙인다
 ├─ RuleKeeper.CSharp.Analyzers   Roslyn 분석기(규칙 RKCS###)
 ├─ RuleKeeper.Cpp                C++ 검사기: clang-tidy + libclang 자작 규칙(RKCPP###) + 텍스트 규칙
 └─ RuleKeeper.Cli                rule-keeper 명령
rules/csharp.globalconfig         C# 규칙 기본값(한 벌만 둔다)
rules/cpp.clang-tidy, cpp.json    C++ 규칙 기본값(clang-tidy 설정, 자작 규칙 설정)
samples/SampleApp                 C# 규칙을 지킨 코드와 어긴 코드 예제
samples/CppSample                 C++ 규칙 예제(줄마다 기대하는 위반을 표시했다)
```

C# 검사기는 대상 프로젝트 파일을 고치지 않는다. 검사 빌드 한 번에만 분석기, 규칙 설정, 결과 기록 target을 붙이고, 빌드 결과(SARIF)를 읽어 위반을 모은다.
검사 빌드의 출력(bin, obj)은 `<대상>/.rule-keeper/csharp-build`에 따로 두므로 대상의 bin, obj를 지우거나 덮어쓰지 않는다. 대상 앱이 실행 중이어도 검사할 수 있다.
진단이 0개라는 것만으로 통과라고 하지 않는다. 프로젝트마다 분석기가 실제로 돌았는지 확인하고, 돌지 않은 프로젝트가 있으면 실행하지 못한 것(종료 코드 2)으로 본다.

C++ 검사기는 `compile_commands.json`(없으면 vcxproj를 MSBuild로 평가해 만든다)의 컴파일 단위마다 clang-tidy와 libclang을 동시에 돌리고, 파일마다 텍스트 규칙을 본다.
대상 저장소의 `.clang-tidy`는 읽지 않고 rule-keeper의 설정 파일을 넘긴다. 컴파일 오류가 있으면 실행하지 못한 것(종료 코드 2)으로 본다.
LLVM(clang-tidy, libclang)이 필요하다. 자세한 것은 [docs/rules-cpp.md](docs/rules-cpp.md)에 적었다.

## 빌드

.NET 10 SDK가 필요하다. C++ 검사기 테스트는 LLVM(clang-tidy, libclang)이 없으면 건너뛴다.

```powershell
dotnet build RuleKeeper.slnx
dotnet test RuleKeeper.slnx
```

실행 파일은 다음 명령으로 `dist/rule-keeper/`에 만든다. 이 폴더에는 `rule-keeper.exe`와 함께 `analyzers/`, `rules/`, `build/`가 들어간다.

```powershell
powershell -File tools/publish.ps1
```

## 명령

| 명령 | 하는 일 |
|---|---|
| `rule-keeper check [--repo <경로>] [--changed-only]` | 검사한다. `--changed-only`면 git에서 바뀐 파일의 위반만 막는다 |
| `rule-keeper baseline [--repo <경로>]` | 지금 있는 warning 이상 위반을 `rule-keeper-baseline.json`에 적는다 |
| `rule-keeper hook` | Claude Code Stop 훅. stdin으로 훅 JSON을 받고 stdout으로 답 JSON을 쓴다 |
| `rule-keeper doctor [--repo <경로>]` | 설치 파일, git, dotnet SDK, LLVM, 대상 설정을 확인한다 |
| `rule-keeper version` | 버전을 쓴다 |

`--repo`가 없으면 지금 폴더에서 위로 올라가며 `rule-keeper.json`이 있는 첫 폴더를 쓴다.
결과는 `<대상>/.rule-keeper/report.md`와 `report.json`에 쓴다. 이 폴더에는 `*`만 든 `.gitignore`를 함께 만든다.

## 종료 코드

| 코드 | 뜻 |
|---|---|
| `0` | 통과. 검사가 끝까지 돌았고 막을 위반이 없다 |
| `1` | 위반. warning 이상의 새 위반이 있다 |
| `2` | 실행하지 못함. 설정 오류, 도구 없음, 빌드 실패, 컴파일 오류, 시간 초과 등 |

`hook` 명령은 언제나 0으로 끝나고, 막을지 여부는 답 JSON으로 알린다.

## 훅 설정

사용자 전역 `~/.claude/settings.json`에 Stop 훅 하나만 건다. 훅은 어느 세션에서나 불리므로 할 일이 없으면 곧바로 끝난다.

```json
{
  "hooks": {
    "Stop": [
      {
        "hooks": [
          {
            "type": "command",
            "command": "<rule-keeper 경로>/rule-keeper.exe hook",
            "timeout": 900
          }
        ]
      }
    ]
  }
}
```

훅이 하는 일은 다음과 같다.

1. 환경 변수 `RULE_KEEPER_DISABLE=1`이면 아무것도 하지 않는다(비상 스위치).
2. 세션 위치(`cwd`)가 git 저장소 안이면 그 저장소를 본다. 저장소가 아닌 작업 공간이면 아래 두 단계까지의 하위 저장소를 찾는다.
3. `rule-keeper.json`이 없는 저장소와 코드 파일이 바뀌지 않은 저장소는 건너뛴다.
   다만 훅 상태(`<대상>/.rule-keeper/hook-state.json`)는 남았는데 `rule-keeper.json`이 없어진 저장소는 검사하지 않고 막지도 않지만,
   "검사 설정이 없어졌다"를 저장소 경로와 함께 사람에게 한 번 알린다(`systemMessage`). 파일이 있는지만 보고 git은 부르지 않는다.
   같은 상황은 다시 알리지 않고, `rule-keeper.json`이 다시 생기면 기억을 지워 또 없어지면 다시 알린다. 작업 공간에서 연 세션도 하위 저장소마다 같다.
   바뀐 파일은 작업 트리의 변경과, 마지막으로 확인한 커밋(없으면 push하지 않은 커밋의 시작점) 뒤에 커밋된 변경이다.
   마지막으로 확인한 커밋이 amend나 rebase로 HEAD의 조상이 아니게 됐으면 두 커밋이 갈라진 곳부터 본다.
4. 마지막으로 통과한 뒤 바뀐 것이 없으면 다시 검사하지 않는다. 도구 버전, 규칙 파일, HEAD, 설정, baseline, 바뀐 파일 내용,
   검사기가 읽는 설정 파일(`.editorconfig`, 프로젝트 파일, `.clang-tidy` 등 git이 아는 것)을 묶은 지문으로 판단한다.
5. 바뀐 파일의 위반 중 baseline에 없는 warning 이상 위반이 있으면 막고 목록과 고치는 법을 돌려준다.
6. 같은 세션에서 연속 3번 막은 뒤에는 더 막지 않고, 남은 위반을 사람에게 알린다(`systemMessage`). 횟수는 세션마다 따로 센다.
7. 이유를 적고 규칙을 끈 곳(아래 "규칙 끄기")이 이번 작업에서 새로 생겼거나, 설정 파일로 규칙을 끄거나 낮춘 변경이 있으면 막지 않고 사람에게 알린다(`systemMessage`).
8. 검사를 끝내지 못하면(종료 코드 2에 해당) 막지 않고 사람에게만 알린다. 일부 언어 검사만 끝까지 돈 경우에는 끝까지 돈 언어의 위반만 막는다.
   baseline 파일을 읽지 못한 경우처럼 core가 실패했으면 아무것도 막지 않는다.
9. 같은 저장소의 검사(훅, `check`, `baseline`)는 `<대상>/.rule-keeper/check.lock`으로 하나씩 돈다. 훅은 다른 검사를 60초까지 기다리고, 그래도 끝나지 않으면 막지 않고 알린다.

훅 상태는 `<대상>/.rule-keeper/hook-state.json`에 남는다. 검사 빌드가 오래 걸리는 저장소는 `timeout`을 넉넉하게 둔다.

## rule-keeper.json

대상 저장소 최상위에 둔다. 이 파일이 있어야 검사한다.

```json
{
  "exclude": ["**/Gen/**"],
  "timeoutSeconds": 600,
  "csharp": {
    "targets": ["Server/Server.slnx", "Tools/Bot/Bot.csproj"],
    "configuration": "Debug",
    "formatCheck": true
  },
  "cpp": {
    "vcxproj": ["Server/**/*.vcxproj"],
    "configuration": "Release"
  }
}
```

| 키 | 기본값 | 뜻 |
|---|---|---|
| `languages` | 언어 구역이 있는 언어 | 켤 언어 목록(`["csharp", "cpp"]`) |
| `exclude` | `[]` | 보고하지 않을 경로 패턴. `**`, `*`, `?`를 쓴다. `/`가 없는 패턴은 어느 폴더에서나 맞는다 |
| `timeoutSeconds` | 600 | 검사 한 번의 시간 상한(1-86400) |
| `csharp` | - | C# 검사기 설정. 이 구역이 있으면 C# 검사를 켠다 |
| `csharp.targets` | 최상위의 `.sln`/`.slnx` 하나, 없으면 `.csproj` 하나 | 검사 빌드할 솔루션이나 프로젝트 |
| `csharp.configuration` | `Debug` | 검사 빌드의 구성 |
| `csharp.formatCheck` | `true` | `dotnet format whitespace`로 공백 서식도 확인한다(규칙 ID `WHITESPACE`). 기준은 대상 `.editorconfig`이고 거기 없는 값은 MS 기본 서식이다. `false`면 끈다 |
| `cpp` | - | C++ 검사기 설정. 이 구역이 있으면 C++ 검사를 켠다 |
| `cpp.compileCommands` | 최상위·`build/` 등에서 찾는다 | `compile_commands.json` 파일이나 그 파일이 든 폴더 |
| `cpp.vcxproj` | - | `compileCommands` 대신 MSBuild로 평가할 vcxproj 패턴 |
| `cpp.configuration`, `cpp.platform` | `Debug`, `x64` | vcxproj 평가 구성과 플랫폼 |
| `cpp.llvmPath` | 찾는다 | `clang-tidy`와 `libclang`이 든 폴더 |
| `cpp.jobs` | 논리 코어 수 | 동시에 돌릴 clang-tidy 수 |
| `cpp.clangTidy` | - | clang-tidy 검사 더하기·끄기(`checks`)와 옵션(`options`) |
| `cpp.rules` | - | `rules/cpp.json`과 같은 모양으로 그 프로젝트만 다른 값 |

모르는 키가 있으면 설정 오류(종료 코드 2)로 본다. 언어는 최상위에 언어 이름의 구역을 하나 더해서 늘린다.

생성 코드(`**/obj/**`, `**/bin/**`, `*.g.cs`, `*.designer.cs`, `**/Gen/**`, `*.pb.h` 등)와 외부 코드(`**/vcpkg_installed/**`, 시스템 헤더)는 언제나 보고하지 않는다.
바뀐 파일만 볼 때는 바뀐 파일이 든 폴더의 대상만 검사 빌드한다. 바뀐 파일 중 하나라도 어느 대상 폴더에도 들지 않으면 모든 대상을 빌드한다.
C++은 바뀐 파일만 읽는다. 바뀐 헤더는 가까운 소스의 컴파일 명령을 빌려 따로 읽는다([헤더를 읽는 방법](docs/rules-cpp.md#헤더를-읽는-방법)).

## baseline

규칙을 처음 켤 때 이미 있는 위반은 baseline에 적어 둔다.

```powershell
rule-keeper baseline --repo <대상 경로>
```

`rule-keeper-baseline.json`은 대상 저장소에 커밋한다. 위반마다 지문을 남기고, 지문은 규칙 ID, 파일 경로, 그 줄의 내용(앞뒤 공백을 자르고 연속 공백을 하나로 줄인 것)으로 만든다.
줄 번호는 지문에 넣지 않으므로 위에 줄이 늘거나 줄어도 같은 위반으로 알아본다. 같은 지문이 여러 번 나오면 개수를 세고, baseline에 적힌 개수보다 많아진 만큼을 새 위반으로 본다.
이유를 적고 규칙을 끈 곳도 같은 방법(규칙 자리에 `SUPPRESSION:<모양>:<끈 규칙>`)으로 적어 둔다. 그래서 훅은 baseline에 없는, 새로 끈 곳만 사람에게 알린다.
여러 줄로 쓴 `[assembly: SuppressMessage(`처럼 보고 줄이 같아도 끈 규칙이 다르면 다른 끄기로 알아보고, 끈 규칙을 바꾸면 새로 끈 것으로 본다.

rule-keeper를 새 버전으로 바꾸면 규칙이 늘거나 지문 모양이 바뀌어, 손대지 않은 줄의 기존 위반과 끈 곳이 새것으로 잡힐 수 있다. 버전을 올린 뒤에는 `rule-keeper baseline`으로 baseline을 다시 만들고, 늘어난 항목을 사람이 확인한 뒤 커밋한다.
baseline에 항목이 늘어난 변경은 훅이 사람에게 알린다(막지는 않는다).

## 규칙 끄기

코드는 규칙에 맞게 고치는 것이 먼저다. 이름이나 모양이 외부 계약(공개 API, 직렬화, 프로토콜, 외부 라이브러리)으로 정해져 있을 때만 코드 안에서 규칙을 끄고, **끌 때는 이유를 적는다.**
이유 없이 끄면 위반(C# `RKCS016`, C++ `RKCPP019`, warning)이라 막는다. 이유를 적고 끈 곳은 막지 않고, 이번 작업에서 새로 끈 곳을 작업이 끝날 때 사람에게 알린다. 보고서(`report.md`의 "이유를 적고 규칙을 끈 곳", `report.json`의 `suppressions`)에도 모은다.

| 언어 | 모양 | 이유 |
|---|---|---|
| C# | `#pragma warning disable <ID>` | 바로 위 줄의 `//` 주석. 줄 끝 주석은 RKCS009가 막으므로 이유로 보지 않는다 |
| C# | `[SuppressMessage(..., "<ID>...", Justification = "...")]`, `[assembly: SuppressMessage(...)]`, `[UnconditionalSuppressMessage(...)]`(별칭으로 써도 같다) | `Justification`(빈 값과 `<Pending>`은 이유가 아니다) |
| C++ | `// NOLINT(<검사>): 이유`, `// NOLINTNEXTLINE(<검사>): 이유`, `// NOLINTBEGIN(<검사>): 이유` ... `// NOLINTEND` | 표시 뒤의 글. 괄호 없는 `// NOLINT`도 모든 검사를 끄므로 이유가 필요하다 |

대상은 rule-keeper가 보고하는 규칙뿐이다(RKCS·RKCPP 규칙, 켠 .NET 내장 검사, 켠 clang-tidy 검사). `#pragma warning disable CS0618`처럼 관계없는 컴파일러 경고를 끈 곳, 비활성 `#if` 구역 안의 `#pragma`는 보지 않는다.
C++의 켠 검사는 `clang-tidy --list-checks`가 설정에서 푼 목록이다. `// NOLINT(readability-magic-*)`처럼 와일드카드를 써도 켠 검사 하나라도 끄면 대상이다.
설정 파일로 끈 변경도 사람에게 알린다(막지는 않는다): `.editorconfig`·`.globalconfig`에서 보고하는 규칙의 심각도를 `none`·`silent`·`suggestion`으로 바꾼 줄(끈 곳 기록 `RKCS901`은 `none`·`silent`), `generated_code = true`(한 구역에 여러 번 적으면 마지막 값), 프로젝트 파일의 `NoWarn`,
`rule-keeper.json`의 `exclude` 추가, 언어 끄기, `csharp.formatCheck: false`, `cpp.rules.severity`의 `none`·`info`, `cpp.clangTidy.checks`에서 새로 꺼진 `-검사`(차례만 바꿔 꺼진 것, 켜져 있던 검사를 와일드카드로 끈 것 포함), `rule-keeper-baseline.json`에 더한 항목(기존 위반과 끈 곳을 나눠 센다).
서드 파티 코드는 끄기가 아니라 `exclude`로 빼고, `exclude`는 사람만 고친다.

## 규칙

C# 규칙은 [docs/rules-csharp.md](docs/rules-csharp.md)에 자세히 적었다.

| ID | 규칙 | 기본 심각도 |
|---|---|---|
| RKCS001 | public 인스턴스 필드 금지(struct는 예외) | error |
| RKCS002 | bool 이름은 is/has/can/should/needs로 시작(bool 메서드는 Exists/Contains/Try도) | warning |
| RKCS003 | 컬렉션 이름은 복수형(사전형 변수를 키로 하나씩만 꺼내 쓰면 단수도 된다) | warning |
| RKCS004 | 식별자 문자열 대신 `nameof` | warning |
| RKCS005 | 매직 넘버 금지 | warning |
| RKCS006 | 메서드 길이 30줄 초과 warning, 100줄 초과 error | |
| RKCS007 | 타입 길이 300줄 초과 warning, 500줄 초과 error | |
| RKCS008 | 접근 한정자를 항상 적는다(기본값이어도 `private`, `internal`) | warning |
| RKCS009 | 코드 줄 끝 주석 금지 | warning |
| RKCS010 | 연속된 빈 줄 금지 | warning |
| RKCS011 | `int`→`Int32`, `long`→`Int64`, `short`→`Int16`, `byte`→`Byte` 등 | warning |
| RKCS012 | 줄 길이 120자 초과 | warning |
| RKCS013 | 인터페이스 `I...`, 특성 `...Attribute`, 추상 클래스 `...Base`, 비동기 메서드 `...Async` | warning |
| RKCS014 | 필드 접두사: 인스턴스 `_camel`, static `s_camel`, thread static `t_camel` | error |
| RKCS015 | 소스 파일 길이 500줄 초과 warning, 1000줄 초과 error | |
| RKCS016 | 규칙을 끌 때는 이유를 적는다(`#pragma warning disable` 위 줄 주석, `Justification`) | warning |
| IDE0007 | 지역 변수는 어디서나 `var` | warning |
| IDE0044 | 바뀌지 않는 필드는 `readonly` | warning |
| IDE0250, IDE0251 | `readonly struct`, `readonly` 멤버 | warning |
| CA1852 | 상속하지 않는 internal 클래스는 `sealed` | warning |

| WHITESPACE | `dotnet format whitespace`가 고칠 공백 서식(MS 기본 서식) | warning |

규칙 기본값은 `rules/csharp.globalconfig`에만 있다. 대상 프로젝트의 `.editorconfig`에 같은 키를 적으면 프로젝트 값이 이긴다.
공백 서식은 예외다: `dotnet format`은 대상의 `.editorconfig`만 읽고 다른 설정 파일을 받는 입력이 없다. 그래서 rule-keeper는 서식 값을 따로 두지 않고,
대상 `.editorconfig`에 없는 값은 .NET 서식 옵션의 기본값(MS 기본 서식)을 쓴다. 자세한 것은 [docs/rules-csharp.md](docs/rules-csharp.md#whitespace).

C++ 규칙은 [docs/rules-cpp.md](docs/rules-cpp.md)에 자세히 적었다. clang-tidy 검사는 검사 이름을 규칙 ID로 그대로 보고한다.

| ID | 규칙 | 기본 심각도 |
|---|---|---|
| RKCPP001 | `class`의 public 데이터 멤버 금지(struct는 예외) | error |
| RKCPP002 | bool 이름은 is/has/can/should/needs로 시작 | warning |
| RKCPP003 | 컬렉션 이름은 복수형 | warning |
| RKCPP006 | 함수 길이 30줄 초과 warning, 100줄 초과 error | |
| RKCPP007 | 타입 길이 300줄 초과 warning, 500줄 초과 error | |
| RKCPP008 | `class`의 첫 구역에도 접근 한정자(`private:`) | warning |
| RKCPP009 | 코드 줄 끝 주석 금지(`NOLINT`, `alias-ok:` 등 도구 표시는 예외) | warning |
| RKCPP010 | 연속된 빈 줄 금지 | warning |
| RKCPP011 | `int`→`int32_t`, `long long`→`int64_t`, `unsigned`→`uint32_t` 등 | warning |
| RKCPP012 | 줄 길이 120자 초과 | warning |
| RKCPP013 | 인터페이스 `I...`, 추상 클래스 `...Base` | warning |
| RKCPP014 | 변수 접두사: 전역 `g_`, 파일 안 `s_`, thread_local `t_` | error |
| RKCPP015 | 소스 파일 길이 500줄 초과 warning, 1000줄 초과 error | |
| RKCPP016 | `std::shared_ptr<X>` 대신 `X::SPtr` 같은 별칭 | warning |
| RKCPP017 | 헤더에 `#pragma once` | warning |
| RKCPP018 | 헤더에 `using namespace` 금지 | warning |
| RKCPP019 | `NOLINT`로 검사를 끌 때는 이유를 적는다(`// NOLINT(검사): 이유`) | warning |
| readability-identifier-naming | 이름 모양(멤버 `_camel`, static `s_camel`, 상수 `kPascal`, enum `EPascal` 등) | error |
| readability-magic-numbers | 매직 넘버 금지(테스트 파일은 뺀다) | warning |
| cppcoreguidelines-use-enum-class | `enum class`만 | warning |
| readability-make-member-function-const, misc-const-correctness | 멤버 함수와 지역 변수 `const` | warning |
| modernize-use-auto | 타입이 드러날 때만 `auto` | warning |
| modernize-use-nodiscard, google-explicit-constructor, modernize-use-override | `[[nodiscard]]`, `explicit`, `override`/`final` | warning |

C++ 규칙 기본값은 `rules/cpp.clang-tidy`와 `rules/cpp.json`에만 있다. 대상 프로젝트는 `rule-keeper.json`의 `cpp.clangTidy`, `cpp.rules`에 다른 값만 적는다.

## 자기 검사

rule-keeper 자신의 C# 코드도 같은 규칙을 지킨다. 저장소 최상위의 `rule-keeper.json`이 자기 솔루션을 대상으로 하고, `samples/`는 뺀다(C++ 예제는 테스트가 따로 검사한다).

```powershell
dotnet run --project src/RuleKeeper.Cli -- check --repo .
```

## 라이선스

MIT. [LICENSE](LICENSE)를 본다.

C# 분석기와 빌드 주입 방식 일부는 MIT 라이선스로 공개된 CSharpRuleKeeper에서 가져와 고쳤다. 원본 저작권 고지는 LICENSE에 있다.

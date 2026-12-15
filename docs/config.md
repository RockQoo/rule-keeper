# 설정

대상 저장소에 두는 rule-keeper.json, baseline, 코드 안에서 규칙을 끄는 방법이다.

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
C++은 바뀐 파일만 읽는다. 바뀐 헤더는 가까운 소스의 컴파일 명령을 빌려 따로 읽는다([헤더를 읽는 방법](rules-cpp.md#헤더를-읽는-방법)).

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

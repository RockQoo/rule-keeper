# rule-keeper

코딩 에이전트(Claude Code)가 작업을 끝내기 직전에 Stop 훅으로 코딩 컨벤션을 검사하고, 위반이 있으면 에이전트에게 돌려보내 고치게 하는 도구.
C#과 C++을 검사하고, 다른 언어는 검사기를 하나 더 붙여 늘린다. 공개 저장소(GitHub `RockQoo/rule-keeper`, public).

## 공통 규칙

- 사용자에게 보이는 글(README, docs, 보고서 안내 문구)은 한국어로 쓴다. 코드 식별자, 명령, 경로, 규칙 ID는 원문 그대로 둔다.
- **참고한 사람이나 다른 프로젝트의 이름을 README, docs, 코드 주석, 커밋 메시지에 쓰지 않는다.** 기능은 자체 용어로 설명한다. 가져온 코드의 MIT 라이선스 고지는 `LICENSE`에 유지한다(법적 의무). 예외: C# 분석기와 빌드 주입은 원본 코드를 가져와 고쳤으므로 README "라이선스" 절에 그 사실을 한 줄 적는다(2026-12-14 사용자 결정). 그 밖의 곳에는 쓰지 않는다.
- 내 PC 경로(`D:\Work\...`), 개인정보, 다른 프로젝트의 소스 코드를 커밋하지 않는다. 테스트 예제 코드는 새로 쓴 것만 넣는다.
- 커밋 계정 `RockQoo <kn3515@gmail.com>`. push는 사용자가 승인할 때만 한다. push 전에는 리뷰(새 Claude 1 + Codex 1) → TC로 사실 확인 → 수정 → 기본 QA(`qa.json`) 순서를 거친다.
- `STATUS.md`, `QA-LOG.md`, `.qa/`, `.review/`, `code-review/`, `.rule-keeper/`(검사 결과)는 로컬 전용(`.gitignore`).
- **rule-keeper 자신의 C# 코드도 rule-keeper의 C# 규칙을 지킨다.** 이 저장소의 C# 코드가 자기 검사에 걸리면 안 된다.

## 구조 (2026-12-14 결정)

```
rule-keeper (명령 하나)
 ├─ core: 대상 저장소 찾기, 바뀐 파일의 언어 고르기, 결과 형식(JSON/Markdown), 종료 코드, baseline, Stop 훅
 ├─ C# 검사기: Roslyn Analyzer(규칙 RKCS###) + .NET 내장 검사(IDE/CA)를 이번 빌드에만 붙여 돌린다
 └─ C++ 검사기: clang-tidy(내장 검사 설정) + libclang 자작 규칙(RKCPP###) + 텍스트 규칙
```

- 실행기는 **C# 콘솔 도구**(.NET 10)다. PowerShell 스크립트로 만들지 않는다.
- **규칙 기본값은 rule-keeper 안에 한 벌만 둔다**(`rules/`). 프로젝트에는 그 프로젝트만 다른 값만 둔다.
- 대상 프로젝트는 최상위에 `rule-keeper.json`(커밋)을 두어 검사를 켠다. 이 파일이 없는 저장소는 검사하지 않는다(opt-in).
- 종료 코드: `0` 통과, `1` 위반, `2` 실행하지 못함(도구 없음, 빌드 실패, 시간 초과 등). 진단 0개만으로 "통과"라고 하지 않는다. 검사가 실제로 끝났는지를 결과에 함께 적는다.
- **baseline**: 기존 위반은 `rule-keeper-baseline.json`(대상 저장소에 커밋)에 기록해 두고, 새로 생긴 위반에만 실패한다. 줄 번호가 밀려도 같은 위반으로 알아보게 지문은 줄 번호가 아니라 규칙 ID + 파일 + 그 줄 내용으로 만든다.
- **막는 기준은 경고 이상**(warning, error). info는 보고만 한다.

## Stop 훅 (2026-12-14 결정)

- 사용자 전역 `~/.claude/settings.json`에 Stop 훅 **하나**만 건다. 프로젝트마다 `.claude/settings.json`에 넣지 않는다(세션을 `D:\Work\RockQ` 루트에서 여는 경우가 많아 프로젝트 설정이 읽히지 않는다).
- 훅은 어느 세션에서나 불리므로, 할 일이 없으면 곧바로 통과해야 한다:
  - 세션 위치(`cwd`)가 저장소 안이면 그 저장소, 저장소가 아닌 작업 공간이면 아래 하위 저장소들 중 바뀐 파일이 있는 것을 찾는다.
  - `rule-keeper.json`이 없는 저장소, 코드 파일(`.cs`, `.h`, `.hpp`, `.cpp`, `.cc`)이 바뀌지 않은 저장소는 건너뛴다.
  - 단, 훅 상태 `.rule-keeper/hook-state.json`은 있는데 `rule-keeper.json`이 없어진 저장소는 막지 않고 사람에게 **한 번** 알린다(2026-12-14 사용자 결정 B). 파일 존재만 보고 git 호출은 늘리지 않는다. 알린 것은 훅 상태에 기억해 되풀이하지 않고, 설정이 다시 생기면 기억을 지운다. 작업 공간 루트 세션도 하위 저장소마다 같다.
  - 에이전트를 막을 때 안내에 "검사를 피하려고 rule-keeper.json·baseline을 지우거나 고치지 말고 코드를 고친다"를 넣는다.
  - 마지막으로 통과한 뒤 바뀐 것이 없으면 다시 검사하지 않는다.
- 위반이 있으면 막고 위반 목록을 에이전트에게 돌려준다. **연속 3번 막히면 더 막지 않고 끝내게 두고, 남은 위반을 사람에게 알린다.**
- 에이전트가 고칠 수 없는 문제(도구 없음, 빌드 실패, 시간 초과)는 막지 않고 사람에게만 알린다.
- 환경 변수 `RULE_KEEPER_DISABLE=1`이면 훅은 아무것도 하지 않는다(비상 스위치).
- Codex에는 훅을 걸지 않는다(Codex는 읽기 전용 리뷰만 한다).

## C# 규칙 (2026-12-14 결정)

규칙 ID는 `RKCS###`. 설정 키 접두사는 `rule_keeper.`.

| ID | 규칙 | 기본 |
|---|---|---|
| RKCS001 | public 인스턴스 필드 금지. **struct는 예외**(패킷, 데이터 행) | error |
| RKCS002 | bool 이름은 `is`/`has`/`can`/`should`/`needs`로 시작. bool 메서드는 `Exists`/`Contains`/`Try`도 된다(`Try`는 out 매개변수가 없어도 된다, 2026-12-15 사용자 결정) | warning |
| RKCS003 | 컬렉션 이름은 복수형. 단, 사전형 타입 변수를 키로 하나씩만 꺼내 쓰면 단수 이름도 된다(쓰임으로 판단, 2026-12-15 사용자 결정) | warning |
| RKCS004 | 식별자 문자열 대신 `nameof` | warning |
| RKCS005 | 매직 넘버 금지 | warning |
| RKCS006 | 메서드 길이 30줄 초과 warning, 100줄 초과 error | |
| RKCS007 | 타입 길이 300줄 초과 warning, 500줄 초과 error | |
| RKCS008 | **접근 한정자를 항상 명시**(기본값이어도 `private`를 쓴다) | warning |
| RKCS009 | 코드 줄 끝 주석 금지(주석은 따로 한 줄로) | warning |
| RKCS010 | 연속된 빈 줄 금지 | warning |
| RKCS011 | 크기가 드러나는 정수 타입: `int`→`Int32`, `long`→`Int64`, `short`→`Int16`, `byte`→`Byte`, `sbyte`→`SByte`, `uint`→`UInt32`, `ulong`→`UInt64`, `ushort`→`UInt16`. `float`, `double`, `bool`, `string` 등 다른 키워드는 그대로 둔다 | warning |
| RKCS012 | 줄 길이 120자 초과 | warning |
| RKCS013 | 인터페이스 `I...`, 특성 `...Attribute`, 추상 클래스 `...Base`, 비동기 메서드 `...Async` | warning |
| RKCS014 | 필드 접두사: private·internal 인스턴스 `_camel`, static `s_camel`, thread static `t_camel` | error |
| RKCS015 | 소스 파일 길이 500줄 초과 warning, 1000줄 초과 error | |
| RKCS016 | 이유 없는 규칙 끄기(`#pragma warning disable` 바로 위 줄 주석, `[SuppressMessage]`의 `Justification`) | warning |

.NET 내장 검사도 규칙 묶음에 넣어 켠다: `var`는 어디서나(IDE0007, `csharp_style_var_*` = true), 바뀌지 않는 필드 `readonly`(IDE0044), `readonly struct`(IDE0250, IDE0251), 상속하지 않는 클래스 `sealed`(CA1852). 이 규칙의 값 기준은 MS 공식 + game-servers 실제 코드다.

## C++ 규칙 (2026-12-14 결정)

규칙 ID는 `RKCPP###`(자작 규칙), clang-tidy 내장 검사는 원래 이름 그대로 보고한다. **기준은 game-servers의 실제 모양**이다(멤버 `_camel` 211곳, static `s_`, 상수 `kPascal`).

- C#과 같은 의도: 필드 접두사(`_`, `s_`, `t_`, 전역 `g_`), bool 이름(bool 함수는 `Try`도, 출력 매개변수가 없어도 된다. 2026-12-16 C#에 맞춤), 컬렉션 복수형(RKCS003처럼 쓰임으로 판단, 아래 "규칙 기준과 예외"), 매직 넘버, 함수·타입·파일 줄 수, 줄 길이 120, 연속 빈 줄, 줄 끝 주석, public 필드 금지(`struct`는 예외).
- C++에서 모양이 달라지는 것:
  - 접근 한정자 명시 → `class`는 첫 구역도 `private:`를 쓴다.
  - 크기가 드러나는 정수 → `int32_t`, `int64_t`, `int16_t`, `int8_t`, `uint32_t` 등. `size_t`, `ptrdiff_t`, `main`의 `int`는 허용.
  - `auto`는 **타입이 드러날 때만**(game-servers `.clang-tidy`의 `modernize-use-auto`). C#의 "어디서나 `var`"와 다르게 둔다.
  - 상수는 `kPascal`(C#은 `Pascal`).
  - 줄 끝 주석 금지에서 도구가 읽는 표시는 예외: `// NOLINT...`, `// alias-ok: ...`, `// clang-format off/on`.
  - 인터페이스와 추상 클래스 이름은 C#과 같게: 순수 가상 함수만 있고 데이터가 없으면 `I...`, 순수 가상 함수가 있고 데이터·구현도 있으면 `...Base`. `virtual`만 있고 `= 0`이 없는 클래스는 대상이 아니다.
  - pImpl은 안쪽 이름 `Impl`, 멤버 `_impl`(검사는 하지 않는다).
- 이유 없는 규칙 끄기(`// NOLINT(...)` 뒤 `: 이유`가 없음)는 RKCPP019(warning).
- C++에만 있는 것: `const`(멤버 함수, 지역 변수), `[[nodiscard]]`, `explicit`, `override`/`final`, 스마트 포인터 별칭(`X::SPtr` 등, `std::shared_ptr<X>` 직접 사용 금지), `#pragma once`, 헤더에 `using namespace` 금지, 매크로 이름 `UPPER_CASE`, `enum class`만.
- 컴파일 정보: `compile_commands.json`을 쓴다. 없으면 vcxproj를 MSBuild로 평가만 해서(`-getItem:ClCompile`) 만든다. 생성 코드(`Gen/`)와 외부 헤더는 검사하지 않는다.

## 규칙 기준과 예외 (2026-12-14 결정)

- **규칙 기본값은 C#은 MS 기본값, C++은 대중적 관례를 따른다.** 사용자가 고른 엄격 규칙(위 표)은 그대로 둔다.
- **두 언어가 같이 가져갈 수 있는 규칙은 같이 바꾼다**(2026-12-16 사용자 결정). 한쪽 규칙(이름 규칙의 접두사·예외, 쓰임 판단 등)을 바꾸면 다른 언어 검사기에도 같은 기준을 넣는다. 언어 특성 때문에 안 되는 것만 빼고, 뺀 것은 이유를 이 문서에 적는다. 12-15에 C#만 바꾼 RKCS002 `Try` 허용과 RKCS003 쓰임 판단이 C++에 빠진 일이 있어 정했다.
- **공백 서식 검사(`dotnet format whitespace`)는 기본으로 켠다.** 서식 기준은 MS 기본값이다: switch의 case는 한 단계 들여쓰고, case 아래 블록은 case보다 한 단계 안, `break`는 블록 안. object initializer는 여러 줄.
- **규칙 표에 예외를 더하지 않는다**(원본 동작 그대로). 매직 넘버는 이름 붙은 인수·속성 대입도 걸리고, 복수형은 바이트 버퍼·다차원 배열도 걸리고, `abstract record`도 `...Base`다. 예외를 두면 더 헷갈린다는 사용자 판단.
  - 이 결정 뒤 더한 예외(2026-12-16 사용자 결정, C#·C++ 같음): bool 이름 규칙은 변환 함수(`To`·`Read`·`Write`·`Parse`·`Opt`로 시작하고 `Bool`·`Boolean`으로 끝남, `ReadBool`·`WriteBool`·`OptBool`)와 그 매개변수를 보지 않는다. `ReadBool`을 `IsReadBool`·`TryReadBool`로 바꾸면 뜻이 틀어지고, 이름을 바꾸지 않고 코드마다 끄기를 달면 다른 프로젝트에서도 같은 끄기가 계속 생긴다. C++은 `main`·`wmain`의 매개변수(`argv`)도 보지 않는다(언어 관례 이름).
- **RKCS003은 선언 타입이 아니라 쓰임으로 판단한다**(2026-12-15 사용자 결정). 타입 이름 예외 목록은 두지 않는다.
  - 여러 개로 다루는 쓰임이 하나라도 있으면 복수형: `foreach` 대상, 컬렉션 인터페이스나 배열을 받는 확장 메서드(LINQ), `Count`·`Length`·`Add`·`Remove`처럼 컬렉션 인터페이스 멤버, 인터페이스에 없어도 여러 항목을 다루는 멤버(`ToArray`·`IsEmpty`·`RemoveAt`·`IndexOfValue`·`ContainsValue`·`TryAdd`·`TryRemove`, 정수 위치로 읽고 쓰는 `GetKeyAtIndex`·`GetValueAtIndex`·`SetValueAtIndex`·`GetAt`·`SetAt`), 다른 컬렉션 타입 매개변수로 넘김, spread(`..x`), 범위 인덱스(`x[1..]`), 컬렉션 초기화(`{ 1, 2 }`, `[a, b]`).
  - 단건 접근: 인덱서, `TryGetValue`·`ContainsKey`·`GetValueOrDefault`, 키 초기화(`{ ["id"] = 1 }`), 컬렉션 인터페이스에서 오지 않은 그 타입 고유 멤버(`AsObject`, `ToJsonString` 등).
  - 세지 않는 쓰임: 같은 타입이나 object 매개변수로 넘김, 반환, 대입, 패턴 검사 등. **단건 접근이 하나 이상 있고** 여러 개로 다루는 쓰임이 없어야 단수 이름이 된다(세지 않는 쓰임만 있으면 복수형).
  - 쓰임을 아는 범위: 지역 변수(그 멤버 안), 본문이 있는 메서드·람다·지역 함수의 매개변수(그 본문), private 필드·속성(partial이 아닌 그 타입 안). 공개 필드·속성, 위치 record 매개변수, 본문 없는 매개변수는 쓰임을 몰라 복수형을 요구한다. 이름이 `_`뿐인 버림 매개변수는 보지 않는다.
  - 완화는 `IDictionary`·`IReadOnlyDictionary`를 구현한 사전형 타입(`JsonObject`, `Dictionary` 등)만 받는다. `List`·배열처럼 정수 위치로 읽는 컨테이너는 인덱서만 써도 복수형이다(`CollectionUsage.CanRelax` 한 곳에서 바꾼다).
- **RKCPP003도 같은 기준으로 쓰임을 본다**(2026-12-16, C#에 맞춤). 자세한 목록은 `docs/rules-cpp.md` RKCPP003.
  - 완화는 `std::map`·`std::unordered_map`·`std::flat_map`(pmr 포함)만. multimap 계열·set·vector·array·배열은 복수형(`Cpp/Ast/CollectionUsage.cs`의 정규식 한 곳에서 바꾼다).
  - 단건: `x[k]`·`at`·`find`·`contains`·`count`·`insert_or_assign`(인덱서 대입과 같은 일). 여러 개: range-for, `begin`·`size`·`empty`·`clear`·`insert`·`emplace`·`try_emplace`(C# `TryAdd`와 같이)·`erase`·`extract`·`merge`·`lower_bound` 등, 범위 알고리즘·`std::size`·`std::erase_if`에 넘김, 원소가 있는 초기화 목록. 세지 않음: 같은 타입으로 넘김, 반환, 대입, move, swap.
  - 판단해서 정한 것: `end`·`cend`는 세지 않는다(`find` 결과와 비교하는 단건 조회 관용구라 여러 개로 세면 C#의 `TryGetValue`에 해당하는 모양이 늘 복수형이 된다). `reserve`·`rehash`는 C#의 `EnsureCapacity`·`TrimExcess`가 지금 단건으로 세지는 것에 맞춰 단건(사용자 결정 대기).
  - 쓰임을 아는 범위: 지역 변수(둘러싼 함수·람다), 본문 있는 함수·람다의 매개변수, private 멤버는 **멤버 함수 정의가 모두 class와 같은 파일에 있고 friend가 없을 때만**(정의가 .cpp에 흩어지면 바뀐 파일만 보는 훅과 전체 검사의 결과가 달라지므로 C#의 partial처럼 모르는 것으로 둔다). public·protected 멤버, 전역 변수, 본문 없는 선언의 매개변수는 복수형.
  - 언어 특성으로 뺀 것: C#의 키 초기화(`{ ["id"] = 1 }`)와 "그 타입 고유 멤버는 단건"은 C++ 표준 사전형에 해당하는 것이 없다. C#의 "다른 컬렉션 타입 매개변수로 넘김"은 C++에서 사전형이 다른 컨테이너 타입으로 암시 변환되지 않아 범위 알고리즘에 넘김으로 대신한다(규칙은 같은 자리에 두었다).
- **C#·C++ 규칙 짝 대조**(2026-12-16). C#에만 있던 것 중 `Try` 함수의 bool 출력 매개변수(C# `out bool`) 예외, 버림 이름(`_`)은 C++에도 넣었다. 언어 특성으로 C++에 넣지 않은 것과 이유:
  - RKCS001의 특성으로 허용(`public_field_allowed_attributes`), RKCS016의 `[SuppressMessage]`, RKCS013의 `...Attribute`: C++에는 사용자가 만드는 특성(attribute) 타입이 없다.
  - RKCS002·RKCS003의 속성(property)·위치 record 매개변수: C++에는 속성과 record가 없다(멤버 함수와 데이터 멤버로 나뉜다).
  - RKCS004 `nameof`: C++에 해당하는 연산자가 없다.
  - RKCS013의 `...Async`: C++ 표준에 비동기 메서드의 반환 타입 관례(`Task`)가 없다. `abstract` 키워드도 없어 추상 클래스는 순수 가상 함수로 판단한다.
  - RKCS014의 `internal`: C++에 어셈블리 단위 접근이 없다(`[ThreadStatic]`은 `thread_local`로 같게 본다).
  - C++에만 있는 예외(언어가 정한 모양): RKCPP011의 `main`·override 시그니처·후위 `operator++(int)`·리터럴 연산자, RKCPP003의 문자 배열(C 문자열), RKCPP002의 `std::atomic<bool>`(C#에 같은 타입이 없다), RKCPP009의 도구 표시 주석(`NOLINT` 등, C#은 `#pragma`가 주석이 아니다).
- **static readonly도 `s_`**(C#, MS 규칙). C++은 바뀌지 않는 static은 `kPascal`, 바뀌는 static은 `s_`.
- **규칙 끄기(suppression)**: 코드 안에서 검사를 끄는 것은 허용하되 **이유가 없으면 막는다.** 이유를 적고 끈 곳은 **작업이 끝날 때 사람에게 바로 알린다**(보고서에도 모은다). 대상: C# `#pragma warning disable`(바로 위 줄 주석에 이유), `[SuppressMessage]`(`Justification`), C++ `// NOLINT(규칙): 이유`·`NOLINTNEXTLINE`·`NOLINTBEGIN/END`. 설정 파일로 규칙을 끈 변경(`.editorconfig`, `rule-keeper.json`)도 사람에게 알린다.
  - C++ 이유는 **끄는 줄 안에 한 줄로** 쓴다(`// NOLINTBEGIN(검사): 이유`). 위 줄 주석은 이유로 보지 않는다(2026-12-14 사용자 결정: 한 줄이 깔끔하다). C#은 `#pragma`가 주석이 아니고 줄 끝 주석이 RKCS009에 걸리므로 바로 위 줄 주석이다. 서드 파티 코드는 끄기가 아니라 `rule-keeper.json`의 `exclude`로 뺀다.

## 이후 일

- C++ 검사기가 끝나면 game-servers의 `Scripts/check-style.ps1`을 rule-keeper로 바꾼다(사용자 결정). 대상 프로젝트에 `rule-keeper.json`과 baseline을 넣는 일은 사용자 확인 뒤에 한다.

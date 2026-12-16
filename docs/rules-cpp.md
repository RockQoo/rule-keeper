# C++ 규칙

rule-keeper의 C++ 검사기는 세 가지 검사를 함께 돌린다.

| 엔진 | 하는 일 | 규칙 ID |
|---|---|---|
| clang-tidy | 내장 검사를 rule-keeper의 설정 파일(`rules/cpp.clang-tidy`)로 돌린다 | 검사 이름 그대로(`readability-identifier-naming` 등) |
| libclang | 컴파일 단위를 파싱해 AST와 토큰으로 rule-keeper 자작 규칙을 본다 | `RKCPP###` |
| 텍스트 | 파일 내용만 보고 줄 길이, 빈 줄, 줄 끝 주석, 파일 길이, 헤더 규칙을 본다 | `RKCPP###` |

clang-tidy와 libclang은 컴파일 단위마다 따로 돌고, 둘을 동시에 돌린다. clang-tidy는 `jobs`개, libclang은 그 절반을 동시에 돌린다.
대상 저장소에 `.clang-tidy`가 없어도 된다. 있어도 rule-keeper는 자기 설정 파일을 `--config-file`로 넘기므로 그 파일을 읽지 않는다.

규칙 기본값은 rule-keeper 안의 두 파일에만 있다.

- `rules/cpp.clang-tidy`: clang-tidy 검사 목록과 검사 옵션(이름 모양, 매직 넘버 등).
- `rules/cpp.json`: 자작 규칙의 심각도와 기준값(줄 수, 접두사 목록, 테스트 경로 등).

대상 프로젝트에는 그 프로젝트만 다른 값을 `rule-keeper.json`의 `cpp` 구역에 적는다.

## 규칙 표

| ID | 엔진 | 규칙 | 기본 심각도 |
|---|---|---|---|
| [RKCPP001](#rkcpp001) | libclang | `class`의 public 데이터 멤버 금지(`struct`는 예외) | error |
| [RKCPP002](#rkcpp002) | libclang | bool 이름은 is/has/can/should/needs로 시작(bool 함수는 Exists/Contains/Try도) | warning |
| [RKCPP003](#rkcpp003) | libclang | 컬렉션 이름은 복수형(사전형 변수를 키로 하나씩만 꺼내 쓰면 단수도 된다) | warning |
| [RKCPP006](#rkcpp006) | libclang | 함수 길이 | 30줄 초과 warning, 100줄 초과 error |
| [RKCPP007](#rkcpp007) | libclang | 타입 길이 | 300줄 초과 warning, 500줄 초과 error |
| [RKCPP008](#rkcpp008) | libclang | `class`의 첫 구역에도 접근 한정자를 적는다 | warning |
| [RKCPP009](#rkcpp009) | 텍스트 | 코드 줄 끝 주석 금지 | warning |
| [RKCPP010](#rkcpp010) | 텍스트 | 연속된 빈 줄 금지 | warning |
| [RKCPP011](#rkcpp011) | libclang 토큰 | 크기가 드러나는 정수 타입(`int32_t` 등) | warning |
| [RKCPP012](#rkcpp012) | 텍스트 | 줄 길이 120자 초과 | warning |
| [RKCPP013](#rkcpp013) | libclang | 인터페이스 `I...`, 추상 클래스 `...Base` | warning |
| [RKCPP014](#rkcpp014) | libclang | 변수 접두사: 전역 `g_`, 파일 안 `s_`, thread_local `t_` | error |
| [RKCPP015](#rkcpp015) | 텍스트 | 소스 파일 길이 | 500줄 초과 warning, 1000줄 초과 error |
| [RKCPP016](#rkcpp016) | libclang 토큰 | `std::shared_ptr<X>` 대신 `X::SPtr` 같은 별칭 | warning |
| [RKCPP017](#rkcpp017) | 텍스트 | 헤더에 `#pragma once` | warning |
| [RKCPP018](#rkcpp018) | 텍스트 | 헤더에 `using namespace` 금지 | warning |
| [RKCPP019](#rkcpp019) | 텍스트 | `NOLINT`로 검사를 끌 때는 이유를 적는다 | warning |
| `readability-identifier-naming` | clang-tidy | 이름 모양(아래 표) | error |
| `readability-magic-numbers` | clang-tidy | 매직 넘버 금지(테스트 파일은 뺀다) | warning |
| `cppcoreguidelines-use-enum-class` | clang-tidy | `enum class`만 | warning |
| `readability-make-member-function-const` | clang-tidy | 바꾸지 않는 멤버 함수는 `const` | warning |
| `misc-const-correctness` | clang-tidy | 바꾸지 않는 지역 변수는 `const`(잠금 가드는 예외) | warning |
| `modernize-use-auto` | clang-tidy | 타입이 드러날 때만 `auto` | warning |
| `modernize-use-nodiscard` | clang-tidy | `[[nodiscard]]` | warning |
| `google-explicit-constructor` | clang-tidy | 인자 하나인 생성자는 `explicit` | warning |
| `modernize-use-override` | clang-tidy | `override`/`final`(둘을 같이 쓰지 않는다) | warning |

ID에 빈 번호(RKCPP004, RKCPP005)가 있는 것은 C# 규칙과 번호를 맞추었기 때문이다. C#의 `nameof`(RKCS004)는 C++에 없고, 매직 넘버(RKCS005)는 clang-tidy 검사로 본다.

## C#과 같은 의도, 다른 모양

- 접근 한정자 명시: C#은 멤버마다 적고, C++은 `class` 본문이 접근 한정자로 시작해야 한다(첫 구역도 `private:`).
- 크기가 드러나는 정수: `int`→`int32_t`, `long long`→`int64_t`, `unsigned`→`uint32_t` 등. `size_t`, `ptrdiff_t`, `char`, `main`의 `int`는 그대로 둔다.
- `auto`: C#은 어디서나 `var`지만 C++은 타입이 드러날 때만 `auto`를 쓴다.
- 상수: C#은 `Pascal`, C++은 `kPascal`.
- 필드 접두사는 같다(`_camel`, `s_camel`, `t_camel`). C++은 전역 변수 `g_`가 더 있다.

## 이름 모양 (readability-identifier-naming)

| 대상 | 모양 | 예 |
|---|---|---|
| 네임스페이스, 클래스, 구조체, 공용체, 타입 별칭, 템플릿 타입 매개변수, concept | `CamelCase` | `Session`, `TValue` |
| enum | `E` + `CamelCase` | `EErrorCode` |
| enum class 값 | `CamelCase` | `EErrorCode::NotFound` |
| 범위 없는 enum 값 | `k` + `CamelCase` | `kSlotCount` |
| 함수, 멤버 함수 | `CamelCase`(STL 모양 이름 `begin`, `size`, `get` 등은 예외) | `Send` |
| 매개변수, 지역 변수, 지역 상수 | `camelBack` | `packetId` |
| private·protected 멤버 | `_` + `camelBack` | `_sessions` |
| public 멤버(struct) | `camelBack` | `maxHp` |
| static 멤버 | `s_` + `camelBack` | `s_instance` |
| 클래스 상수, 전역 상수, constexpr 변수 | `k` + `CamelCase` | `kMaxBodySize` |
| 함수 안 static 상수 | `s_` + `camelBack`(`kName`도 허용) | `s_empty` |
| 전역 변수 | `g_`/`s_`/`t_` + `camelBack`(어느 것인지는 RKCPP014가 본다) | `g_config` |
| 값 템플릿 매개변수 | `CamelCase` 또는 `kCamelCase` | `N`, `kKind` |
| 매크로 | `UPPER_CASE` | `LOG_INFO` |

## 규칙 설명

### RKCPP001

`class`로 선언한 타입의 public 데이터 멤버를 막는다. 상태는 private 멤버로 두고 함수로 드러낸다.
`struct`로 선언한 타입(패킷, 데이터 행)은 예외다. static 멤버는 보지 않는다.

### RKCPP002

bool 변수, 멤버, 매개변수는 `is`, `has`, `can`, `should`, `needs`로 시작한다. `std::atomic<bool>`도 bool로 본다.
bool을 돌려주는 함수는 `Is`, `Has`, `Can`, `Should`, `Needs`, `Exists`, `Contains`, `Try`로 시작한다.
함수의 `Try`는 출력 매개변수가 없어도 된다(`TryRemove(id)`, 템플릿 함수도 같다). C#의 RKCS002와 같다. 변수·멤버 bool은 `Try`로 시작할 수 없다(C#에서 속성의 `TryX`가 위반인 것과 같다).
접두사 `_`, `s_`, `t_`, `g_`, `k`는 떼고 본다. 접두사 뒤가 단어 경계여야 한다(`island`는 `is`로, `Tryhard`는 `Try`로 보지 않는다).
override 함수와 그 매개변수, 연산자, STL 모양 이름, 매크로에서 나온 선언은 예외다.
`Try` 함수가 결과를 내보내는 bool 매개변수(const가 아닌 참조, `bool TryOpen(bool& opened)`)는 이름을 보지 않는다(C#에서 `Try` 메서드의 `out bool`과 같다). 값이나 const 참조로 받는 bool은 그대로 본다.
변환 함수는 대상이 아니다: `To`, `Read`, `Write`, `Parse`, `Opt`로 시작하고 `Bool`·`Boolean`으로 끝나는 함수(`ReadBool()`, `WriteBool(bool value)`, `OptBool(key, bool fallback)`)와 그 매개변수. C#의 RKCS002와 같다(2026-12-16 사용자 결정).

### RKCPP003

`std::vector`, `std::map`, `std::span`, `std::array` 같은 표준 컨테이너와 배열 변수는 복수형 이름을 쓴다(`s`로 끝나거나 `children`, `data`, `indices` 같은 불규칙 복수형).
문자 배열(`char buf[64]`)은 문자열로 보고 뺀다. `main`·`wmain`의 매개변수(`argv`, `envp`)는 언어 관례 이름이라 이름 규칙을 보지 않는다(2026-12-16 사용자 결정. C#의 `Main(string[] args)`는 원래 복수형이라 따로 둘 것이 없다). C#에서 `byte[]`를 컬렉션으로 보는 것과 같이 바이트 버퍼(`std::vector<byte>`)도 컬렉션으로 본다.

다만 C#의 RKCS003과 같이 선언 타입만 보지 않고 변수를 실제로 어떻게 쓰는지 본다. 사전형(`std::map`, `std::unordered_map`, `std::flat_map`, `std::pmr::` 변형 포함)의 변수를 키로 하나씩만 꺼내 쓰면 단수 이름도 된다.

```cpp
// 단건 접근만 한다: lookup 그대로 둔다
const auto found = lookup.find(key);
return found != lookup.end() ? found->second : lookup.at(other);

// 여러 개로 다룬다: entries처럼 복수형이 필요하다
for (const auto& [key, value] : entries)
{
}
```

- 여러 개로 다루는 쓰임(하나라도 있으면 복수형): range-for 대상, 전체·크기·순서를 다루는 멤버(`begin`·`cbegin`·`rbegin`·`rend`, `size`·`empty`·`max_size`, `clear`, `insert`·`emplace`·`emplace_hint`·`try_emplace`·`insert_range`, `erase`·`extract`·`merge`, 순서 위치를 돌려주는 `lower_bound`·`upper_bound`·`equal_range`, `bucket_count`·`load_factor`, `flat_map`의 `keys`·`values`·`replace`), 범위 알고리즘(`std::ranges::*`, `std::views::*`, 파이프 `x | std::views::values`)에 넘김, 컨테이너 전체를 보는 표준 함수(`std::size`·`std::ssize`·`std::empty`·`std::data`·`std::begin`·`std::erase_if`)에 넘김, 다른 컬렉션 타입 매개변수로 넘김, 원소가 있는 초기화 목록(`std::map<K, V> m{{1, 2}}`, `= {{1, 2}}`).
- 단건 접근: `x[key]`, `at`, `find`, `contains`, `count(key)`, `insert_or_assign`(`x[key] = value`와 같은 일).
- 세지 않는 쓰임: 같은 타입(참조·const 포함) 매개변수로 넘김, 반환, 대입·복사, `std::move`·`std::swap`·`x.swap(y)`, 주소(`&x`), `end`·`cend`(`found != x.end()`처럼 `find` 결과와 비교하는 단건 조회에 쓰인다). 단건 접근이 하나 이상 있어야 단수 이름이 되므로, 세지 않는 쓰임만 있으면 복수형이 필요하다.
- `reserve`·`rehash`(용량)는 C#의 `EnsureCapacity`·`TrimExcess`가 지금 단건 접근으로 세지는 것에 맞춰 단건 접근으로 센다.
- 괄호, 캐스트(`static_cast`, C 캐스트), 암시 변환, 조건 식의 결과 쪽(`a ? x : y`), `std::move`·`std::forward`·`std::as_const`는 값을 그대로 넘기므로 그 바깥 쓰임으로 본다(`(cond ? x : y).size()`는 여러 개로 다루는 쓰임).
- 쓰임을 보는 범위: 지역 변수는 그것을 둘러싼 함수나 람다 안, 매개변수는 본문이 있는 함수 정의나 람다의 본문, private 멤버(static 포함)는 그 class 본문과 멤버 함수 정의. 같은 멤버를 가리키면 `this->_map`, `other._map`, `Owner::s_map`도 쓰임으로 센다.
- 쓰임을 모르는 선언은 복수형을 요구한다: public·protected 멤버, 전역 변수, 본문 없는 선언(헤더의 함수 선언, 순수 가상 함수)의 매개변수, friend가 있는 class의 private 멤버, **멤버 함수 정의가 class와 다른 파일(.cpp)에 있는** class의 private 멤버. 정의가 다른 파일에 있으면 바뀐 파일만 보는 검사(훅)와 저장소 전체 검사의 결과가 달라지므로 쓰임을 모르는 것으로 둔다(C#에서 partial로 나뉜 타입과 같다). 멤버 함수가 모두 헤더 안(본문 안 정의나 같은 헤더의 `inline` 정의)에 있으면 쓰임을 안다.
- 이름이 밑줄뿐인 매개변수(`_`)는 보지 않는다(C#의 버림 이름과 같다).
- `std::vector`·`std::array`·배열처럼 정수 위치로 읽는 컨테이너, 키가 겹치는 `multimap` 계열, `set` 계열은 단건 접근만 해도 복수형이다(C#에서 `List`·배열이 복수형인 것과 같은 이유).

### RKCPP006

함수 정의의 줄 수(선언 시작부터 닫는 중괄호까지)가 30줄을 넘으면 warning, 100줄을 넘으면 error다. 테스트 매크로가 만든 함수는 `클래스::TestBody`로 보고한다.

### RKCPP007

class·struct·union 정의의 줄 수가 300줄을 넘으면 warning, 500줄을 넘으면 error다.

### RKCPP008

`class` 본문이 접근 한정자 없이 멤버로 시작하면 기본값(private)에 기대는 것이다. 맨 위에 `private:`을 적는다.
`friend`, `static_assert`, 템플릿 매개변수, 부모 클래스, `requires` 절은 멤버로 보지 않는다. `struct`는 보지 않는다.

### RKCPP009

코드가 있는 줄 끝에 `//` 주석을 달지 않는다. 주석은 따로 한 줄로 쓴다.
도구가 읽는 표시는 예외다: `// NOLINT...`, `// alias-ok: ...`, `// clang-format off/on`. 전처리 지시문 줄(`#define A 1 // ...`)도 예외다.

### RKCPP010

빈 줄이 두 줄 이상 이어지면 안 된다. 여러 줄 문자열과 주석 안의 빈 줄은 보지 않는다.

### RKCPP011

`int`, `long`, `short`, `unsigned`, `signed`(와 그 조합)를 쓰지 않고 `int32_t`, `int64_t`, `int16_t`, `uint32_t` 등을 쓴다.
`unsigned char`, `signed char`는 `uint8_t`, `int8_t`로 바꾼다. 그냥 `char`(글자), `long double`, 전처리 지시문, `main`·`WinMain`·`DllMain`의 시그니처, 사용자 정의 리터럴 연산자, override 함수의 시그니처, 후위 `operator++(int)`는 예외다.

### RKCPP012

줄이 120자(문자 수)를 넘으면 안 된다. 기준은 `maxLineLength`로 바꾼다.

### RKCPP013

순수 가상 함수(`= 0`)가 있는 타입만 본다.

- 순수 가상 함수만 있고 데이터와 구현한 함수가 없으면 인터페이스다. 이름은 `I` + 대문자로 시작한다(`ISink`).
- 순수 가상 함수와 함께 데이터나 구현한 함수가 있으면 추상 클래스다. 이름은 `Base`로 끝난다(`HandlerBase`).

생성자, 소멸자, `= default`·`= delete`인 함수는 구현으로 세지 않는다. `virtual`만 있고 `= 0`이 없는 클래스는 보지 않는다.

### RKCPP014

멤버가 아닌 변수의 접두사를 본다(멤버 접두사는 `readability-identifier-naming`이 본다).

- `thread_local` 변수는 `t_`로 시작하고, `thread_local`이 아닌 변수는 `t_`로 시작하지 않는다.
- 네임스페이스 범위의 const가 아닌 변수: 다른 파일에서 보이면(외부 링크) `g_`, 파일 안에서만 보이면(`static`, 이름 없는 네임스페이스) `s_`.

### RKCPP015

소스 파일 줄 수가 500줄을 넘으면 warning, 1000줄을 넘으면 error다. 위반은 파일 첫 줄에 보고한다.

### RKCPP016

저장소 안에서 정의한 class·struct를 가리키는 `std::shared_ptr<X>`, `std::weak_ptr<X>`, `std::unique_ptr<X>`를 직접 쓰지 않는다.
클래스 안에 `using SPtr = std::shared_ptr<X>;`(`WPtr`, `UPtr`) 별칭을 두고 밖에서는 `X::SPtr`를 쓴다.
별칭을 정의하는 줄, `// alias-ok: 이유`가 붙은 줄, 표준 라이브러리와 외부 라이브러리 타입은 예외다.

### RKCPP017

헤더(`.h`, `.hh`, `.hpp`, `.hxx`, `.h++`)에 `#pragma once`가 있어야 한다. 위반은 파일 첫 줄에 보고한다.

### RKCPP018

헤더에서 `using namespace`를 쓰지 않는다. 그 헤더를 include한 모든 파일로 퍼진다.

### RKCPP019

`NOLINT`, `NOLINTNEXTLINE`, `NOLINTBEGIN`으로 검사를 끌 때는 표시 뒤에 이유를 적는다: `// NOLINT(검사): 이유`. 이유가 없으면 그 표시가 있는 줄에 이 위반이 난다.
괄호 없는 `// NOLINT`도 모든 검사를 끄므로 이유가 필요하다. `NOLINTEND`는 끄기를 닫을 뿐이라 이유를 요구하지 않는다.
이 위반은 `NOLINT`로 끌 수 없다(이유 없는 `// NOLINT`가 자기 위반까지 끄지 않게).

대상은 rule-keeper가 보고하는 검사뿐이다: `RKCPP` 규칙과 rule-keeper가 켠 clang-tidy 검사(`rules/cpp.clang-tidy` + `cpp.clangTidy.checks`).
켜지 않은 검사(`cppcoreguidelines-avoid-magic-numbers` 등)나 컴파일 경고(`clang-diagnostic-*`)를 끈 표시는 보지 않는다. 켠 검사는 `clang-tidy --list-checks`가 설정의 와일드카드와 차례를 푼 목록이다.
표시에 `*`가 있으면(`readability-*`) 그 목록의 검사 하나라도 맞을 때 대상이다(`-*,readability-*,-readability-magic-numbers`에서 `readability-magic-*`는 대상이 아니다).

이유를 적고 끈 곳은 위반이 아니라 보고서의 끄기 목록(`suppressions`)에 남고, 이번 작업에서 새로 끈 곳은 Stop 훅이 사람에게 알린다.

## clang-tidy 검사

clang-tidy 검사의 위반은 검사 이름을 규칙 ID로 그대로 보고한다. 심각도는 `rules/cpp.json`의 `severity`에 검사 이름으로 적으면 그 값, 없으면 `defaultTidySeverity`(기본 warning)다.
`readability-magic-numbers`는 테스트 파일(`testPaths`)에서 보지 않는다(`skipInTests`). 0, 1, 2와 0.0, 1.0, 2.0은 매직 넘버로 보지 않는다.
컴파일 경고(`clang-diagnostic-*`)는 끈다. 컴파일 오류는 위반이 아니라 "검사하지 못함"(종료 코드 2)으로 본다.

## 위반 막기 표시 (NOLINT)

clang-tidy와 같은 표시를 자작 규칙에도 쓴다. **끌 때는 표시 뒤에 이유를 적는다**([RKCPP019](#rkcpp019)).

```cpp
int legacy = 0; // NOLINT(RKCPP011): 외부 API가 int를 돌려준다

// NOLINTNEXTLINE(RKCPP011, RKCPP002): 직렬화 필드 이름
int flag = 0;

// NOLINTBEGIN(RKCPP0*): 외부 헤더의 선언을 옮겨 왔다
...
// NOLINTEND(RKCPP0*)
```

괄호가 없으면 모든 규칙을 막는다. 규칙 이름에 `*`를 쓸 수 있다. clang-tidy 검사는 clang-tidy가 직접 같은 표시를 읽는다(표시 뒤의 이유는 clang-tidy가 무시한다).

## rule-keeper.json의 cpp 구역

```json
{
  "cpp": {
    "vcxproj": ["Src/Server/**/*.vcxproj"],
    "configuration": "Release",
    "platform": "x64",
    "jobs": 8,
    "clangTidy": {
      "checks": "-modernize-use-nodiscard",
      "options": { "readability-magic-numbers.IgnoredIntegerValues": "1;2;10" }
    },
    "rules": {
      "severity": { "RKCPP011": "suggestion", "RKCPP016": "none" },
      "functionLines": { "warning": 40, "error": 120 },
      "testPaths": ["**/Tests/**"]
    }
  }
}
```

| 키 | 기본값 | 뜻 |
|---|---|---|
| `compileCommands` | - | `compile_commands.json` 파일이나 그 파일이 든 폴더(CMake 빌드 폴더). 저장소 기준 경로 |
| `vcxproj` | - | MSBuild로 평가할 vcxproj 패턴(`**`, `*` 사용). `compileCommands`가 없을 때 쓴다 |
| `configuration` | `Debug` | vcxproj 평가 구성 |
| `platform` | `x64` | vcxproj 평가 플랫폼 |
| `llvmPath` | 찾는다 | `clang-tidy.exe`와 `libclang.dll`이 든 폴더 |
| `jobs` | 논리 코어 수 | 동시에 돌릴 clang-tidy 수(libclang은 그 절반) |
| `clangTidy.checks` | - | 기본 검사 목록 뒤에 덧붙일 검사(`-이름`이면 끈다) |
| `clangTidy.options` | - | 검사 옵션을 바꾸거나 더한다(`"검사.옵션": "값"`) |
| `rules` | - | `rules/cpp.json`과 같은 모양. 적은 키만 바꾼다(`severity`는 규칙마다 합친다) |

`rules`에 쓰는 키는 다음과 같다. 목록과 숫자는 통째로 바꾼다.

| 키 | 기본값 | 뜻 |
|---|---|---|
| `severity` | `rules/cpp.json` | 규칙 ID나 clang-tidy 검사 이름 → `error`/`warning`/`suggestion`(info)/`none`(끔) |
| `defaultTidySeverity` | `warning` | `severity`에 없는 clang-tidy 검사의 심각도 |
| `functionLines`, `typeLines`, `fileLines` | 30/100, 300/500, 500/1000 | `{ "warning": N, "error": M }` |
| `maxLineLength` | 120 | RKCPP012 기준 |
| `booleanPrefixes`, `booleanFunctionPrefixes` | is/has/can/should/needs(함수는 exists/contains/try 더) | RKCPP002 |
| `commentMarkers` | NOLINT, `alias-ok:`, `clang-format off/on` | RKCPP009에서 빼는 줄 끝 주석 |
| `precompiledHeaders` | `pch.h`, `stdafx.h` | 미리 컴파일된 헤더로 보는 이름 |
| `testPaths` | `**/Tests/**`, `**/tests/**`, `**/test/**`, `*Test.cpp`, `*Tests.cpp`, `*_test.cpp` | 테스트 파일 |
| `skipInTests` | `readability-magic-numbers` | 테스트 파일에서 보지 않을 clang-tidy 검사 |
| `integerExemptFunctions` | `main`, `wmain`, `WinMain`, `wWinMain`, `DllMain` | RKCPP011에서 시그니처를 빼는 함수 |
| `stlNames` | `begin`, `end`, `size`, `empty`, `data`, `swap`, `get` 등 | RKCPP002에서 빼는 STL 모양 함수 이름 |

모르는 키가 있으면 설정 오류(종료 코드 2)로 본다.

## 컴파일 명령 찾기

clang-tidy와 libclang은 파일마다 컴파일 명령(include 경로, 정의, 언어 표준)이 있어야 한다. 다음 차례로 찾는다.

1. `compileCommands`를 적었으면 그 파일(폴더면 그 안의 `compile_commands.json`).
2. `vcxproj`를 적었으면 MSBuild로 그 프로젝트를 평가만 해서(빌드하지 않는다, `-getItem:ClCompile`) 명령을 만든다.
   - Visual Studio의 MSBuild를 `vswhere`로 찾는다. 프로젝트마다 동시에 평가한다.
   - 소스마다 언어 표준, 전처리 정의, include 폴더, 강제 include, 미리 컴파일된 헤더 설정을 `clang-cl` 명령으로 옮긴다. vcpkg 폴더와 Windows SDK 폴더는 시스템 헤더로 둔다.
   - 결과는 `.rule-keeper/cpp/vcxproj-compile_commands.json`에 캐시한다. git이 아는 `*.vcxproj`, `*.props`, `*.targets`의 내용, 소스 목록, 구성, MSBuild 경로가 바뀌면 다시 평가한다.
3. 둘 다 없으면 저장소 최상위, `build/`, `out/`, `cmake-build-debug/`, `cmake-build-release/`에서 `compile_commands.json`을 찾는다.

없으면 "검사하지 못함"(종료 코드 2)이다.
같은 소스가 여러 프로젝트에 있으면 테스트 프로젝트가 아닌 쪽의 명령을 쓴다. 명령에서 미리 컴파일된 헤더를 만들거나 쓰는 인자(`/Yu`, `/Yc`, `/Fp`)는 빼고, 컴파일 경고는 끈다.

## 헤더를 읽는 방법

헤더는 혼자 컴파일되지 않으므로 다음과 같이 읽는다.

- **저장소 전체를 볼 때**: 소스(컴파일 단위)를 모두 읽고, 그 소스가 include한 저장소 안 헤더를 같이 본다. 한 헤더를 여러 소스가 include해도 자작 규칙은 처음 읽은 소스에서 한 번만 본다.
  어느 소스도 include하지 않은 헤더(git이 아는 것)는 다음 줄의 방법으로 따로 읽는다.
- **바뀐 파일만 볼 때**: 바뀐 헤더를 따로 읽는다. 폴더가 가장 많이 겹치는 소스의 컴파일 명령을 빌려 헤더로 컴파일한다(`/TP` 또는 `-x c++`).
  그 소스의 첫 `#include`가 미리 컴파일된 헤더(`pch.h`, `stdafx.h`, vcxproj의 `PrecompiledHeaderFile`)면 그 헤더를 강제 include해서(`/FI`, `-include`) 헤더가 기대는 include를 채운다.
  컴파일 명령이 없는 새 소스도 같은 방법으로 명령을 빌린다.
- `.inl`, `.ipp`, `.tpp` 같은 조각 파일은 따로 컴파일할 수 없으므로, 바뀐 파일만 볼 때는 텍스트 규칙만 본다. 저장소 전체를 볼 때는 그것을 include한 헤더를 통해 본다.
- 빌릴 명령이 없는 파일은 텍스트 규칙만 보고, 그 사실을 보고서의 알림에 적는다.

## 보지 않는 파일

- 생성 코드: `**/Gen/**`, `*.pb.h`, `*.pb.cc`, `*.generated.h`.
- 외부 코드: `**/vcpkg_installed/**`, 시스템 헤더(`-isystem`, `/imsvc`, `/external:I`로 준 폴더 아래), 저장소 밖 파일.
- `rule-keeper.json`의 `exclude`에 맞는 파일.

## 도구 찾기

clang-tidy와 libclang이 필요하다(LLVM 22로 확인했다). 다음 차례로 찾는다.

1. `cpp.llvmPath`
2. `PATH`의 `clang-tidy`
3. `C:\Program Files\LLVM\bin`
4. Visual Studio의 LLVM(`VC\Tools\Llvm\x64\bin`, "C++ Clang 도구" 구성 요소)

`clang-tidy`와 같은 폴더의 `libclang.dll`(Windows가 아니면 `libclang.so`)을 쓴다. 못 찾으면 "검사하지 못함"(종료 코드 2)이다. `rule-keeper doctor`가 찾은 도구와 버전을 보여 준다.
vcxproj를 평가하려면 Visual Studio(MSBuild)도 있어야 한다.

## 검사하지 못함으로 보는 경우

- 도구가 없거나 libclang을 불러오지 못했다.
- 컴파일 명령을 찾지 못했거나 vcxproj 평가가 실패했다.
- 컴파일 오류가 있다(include를 못 찾음 등). 처음 20개를 보고서에 적는다.
- clang-tidy가 오류를 내거나 시간을 넘겼다.

진단이 0개라는 것만으로 통과라고 하지 않는다. 보고서의 `analyzedUnits`에 읽은 컴파일 단위와 텍스트 규칙 파일 수를 적는다.

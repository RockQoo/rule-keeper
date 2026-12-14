# C# 규칙

rule-keeper의 C# 검사기는 대상 프로젝트를 한 번 빌드하면서 두 가지 검사를 붙인다.

- rule-keeper가 직접 만든 Roslyn 분석기(규칙 ID `RKCS###`).
- .NET에 들어 있는 코드 스타일·품질 검사(`IDE####`, `CA####`) 중 규칙 묶음에 넣은 것.

빌드가 끝나면 `dotnet format whitespace`로 공백 서식도 확인한다(규칙 ID `WHITESPACE`).

규칙 기본값은 rule-keeper 안의 `rules/csharp.globalconfig` 한 곳에만 있다. 검사 빌드는 이 파일을 전역 분석기 설정으로 붙인다.
대상 프로젝트의 `.editorconfig`에 같은 키가 있으면 프로젝트 값이 이긴다. 그래서 프로젝트에는 그 프로젝트만 다른 값만 적는다.

```ini
# 대상 프로젝트 .editorconfig 예
[*.cs]
# 메서드 길이 기준을 40줄로 늘린다.
rule_keeper.method_lines_warning = 40
# 이 프로젝트에서는 RKCS005를 끈다.
dotnet_diagnostic.RKCS005.severity = none
# var 규칙을 보고만 하고 막지 않는다.
dotnet_diagnostic.IDE0007.severity = suggestion
```

막는 기준은 warning 이상이다. `suggestion`(info)으로 내린 규칙은 보고서에만 나오고 막지 않는다.
검사 빌드에서 `error` 규칙도 warning으로 보고해 빌드가 중간에 멈추지 않게 한다. 보고서에는 원래 심각도(error)를 적는다.

## 규칙 표

| ID | 규칙 | 기본 심각도 |
|---|---|---|
| [RKCS001](#rkcs001) | public 인스턴스 필드 금지(struct는 예외) | error |
| [RKCS002](#rkcs002) | bool 이름은 is/has/can/should/needs로 시작 | warning |
| [RKCS003](#rkcs003) | 컬렉션 이름은 복수형 | warning |
| [RKCS004](#rkcs004) | 식별자 문자열 대신 `nameof` | warning |
| [RKCS005](#rkcs005) | 매직 넘버 금지 | warning |
| [RKCS006](#rkcs006) | 메서드 길이 | 30줄 초과 warning, 100줄 초과 error |
| [RKCS007](#rkcs007) | 타입 길이 | 300줄 초과 warning, 500줄 초과 error |
| [RKCS008](#rkcs008) | 접근 한정자를 항상 적는다 | warning |
| [RKCS009](#rkcs009) | 코드 줄 끝 주석 금지 | warning |
| [RKCS010](#rkcs010) | 연속된 빈 줄 금지 | warning |
| [RKCS011](#rkcs011) | 크기가 드러나는 정수 타입 이름 | warning |
| [RKCS012](#rkcs012) | 줄 길이 120자 초과 | warning |
| [RKCS013](#rkcs013) | `I...`, `...Attribute`, `...Base`, `...Async` | warning |
| [RKCS014](#rkcs014) | 필드 접두사 `_camel`, `s_camel`, `t_camel` | error |
| [RKCS015](#rkcs015) | 소스 파일 길이 | 500줄 초과 warning, 1000줄 초과 error |
| [RKCS900](#rkcs900) | rule-keeper 설정 값 오류 | warning(알림만) |
| IDE0007 | 지역 변수는 어디서나 `var` | warning |
| IDE0044 | 바뀌지 않는 필드는 `readonly` | warning |
| IDE0250 | 상태를 바꾸지 않는 struct는 `readonly struct` | warning |
| IDE0251 | 상태를 바꾸지 않는 struct 멤버는 `readonly` | warning |
| CA1852 | 상속하지 않는 internal 클래스는 `sealed` | warning |
| WHITESPACE | `dotnet format whitespace`가 고칠 공백 서식 | warning |

## 설정 키

모든 키는 `rule_keeper.`으로 시작한다. `.editorconfig`의 `[*.cs]` 구역에 적는다.

| 키 | 기본값 | 뜻 |
|---|---|---|
| `rule_keeper.method_lines_warning` / `_error` | 30 / 100 | RKCS006 기준 줄 수 |
| `rule_keeper.type_lines_warning` / `_error` | 300 / 500 | RKCS007 기준 줄 수 |
| `rule_keeper.file_lines_warning` / `_error` | 500 / 1000 | RKCS015 기준 줄 수 |
| `rule_keeper.max_line_length` | 120 | RKCS012 기준 글자 수 |
| `rule_keeper.allow_magic_numbers` | `-1,0,1,2` | RKCS005가 허용하는 숫자 |
| `rule_keeper.analyze_test_projects` | `false` | RKCS005를 테스트 프로젝트에도 적용할지 |
| `rule_keeper.public_field_allowed_attributes` | 비어 있음 | RKCS001을 면제할 특성 이름(쉼표로 구분) |
| `rule_keeper.type_length_excluded_suffixes` | 비어 있음 | RKCS007을 면제할 타입 이름 끝(쉼표로 구분) |

값이 양의 정수가 아니거나 warning 기준이 error 기준보다 작지 않으면 RKCS900으로 알린다. RKCS900은 막지 않고 사람에게만 알린다.

## 규칙별 설명

### RKCS001

class와 record class의 public 인스턴스 필드를 금지한다. 필드는 속성으로 바꾼다.
struct의 public 필드는 패킷이나 데이터 행처럼 값 묶음으로 쓰는 일이 많아 대상이 아니다. static 필드와 const도 대상이 아니다.

```csharp
public sealed class Player
{
    public Int32 Level;              // 위반
    public Int32 Hp { get; set; }    // 준수
}
```

### RKCS002

bool 필드, 지역 변수, 매개변수는 `is`, `has`, `can`, `should`, `needs`로 시작한다.
속성은 `Is`, `Has`, `Can`, `Should`, `Needs`로 시작하고, bool을 돌려주는 메서드는 여기에 `Exists`, `Contains`도 쓸 수 있다.
필드 접두사(`_`, `s_`, `t_`)는 떼고 본다. override와 인터페이스 구현처럼 이름을 바꿀 수 없는 곳은 대상이 아니다.

### RKCS003

배열과 `IEnumerable`을 구현한 타입(`string`은 빼고)의 이름은 복수형으로 쓴다. `items`, `players`, `entries`는 준수이고 `list`, `found`, `selected`는 위반이다.

### RKCS004

`ArgumentNullException("value")`처럼 매개변수나 멤버 이름을 문자열로 적는 곳에서 `nameof(value)`를 쓴다.
외부 프로토콜 문자열은 고치지 않고 사용자에게 알린다.

### RKCS005

이름 없는 숫자를 금지한다. 다음은 대상이 아니다.

- 허용 목록(`-1,0,1,2`)의 숫자
- const 선언의 값, enum 멤버 값, 특성 인수, 비트 시프트(`1 << 5`)의 숫자
- 이름이 값을 설명하는 선언의 초기값 전체가 숫자 하나인 경우(`var maxRetries = 3;`), 그리고 그런 초기값 호출의 인수(`s_timeout = TimeSpan.FromSeconds(30)`)

테스트 프로젝트는 기본으로 보지 않는다.

### RKCS006

메서드, 생성자, 접근자, 지역 함수의 줄 수(선언부터 닫는 중괄호까지)가 30줄을 넘으면 warning, 100줄을 넘으면 error다.

### RKCS007

class, struct, record, interface 선언의 줄 수가 300줄을 넘으면 warning, 500줄을 넘으면 error다.

### RKCS008

접근 한정자를 언제나 적는다. 기본값과 같아도 멤버와 중첩 타입은 `private`, 최상위 타입은 `internal`을 쓴다.
한정자를 쓸 수 없거나 쓰면 뜻이 바뀌는 곳은 대상이 아니다: 인터페이스 멤버, 명시적 인터페이스 구현, static 생성자, partial 메서드, 소멸자, 연산자.
partial 타입은 한 부분에만 한정자가 있어도 된다.

```csharp
class Inventory              // 위반: internal class Inventory
{
    Int32 _count;            // 위반: private Int32 _count;
    private void Clear() { } // 준수
}
```

### RKCS009

코드 뒤에 붙인 주석을 금지한다. 주석은 바로 위에 따로 한 줄로 쓴다.
`#endif // DEBUG`처럼 전처리 지시문 줄의 주석은 대상이 아니다.

### RKCS010

빈 줄을 두 줄 이상 잇지 않는다. 여러 줄 문자열 안의 빈 줄은 대상이 아니다.

### RKCS011

크기가 드러나는 정수 타입 이름을 쓴다.

| 키워드 | 쓸 이름 |
|---|---|
| `int` | `Int32` |
| `long` | `Int64` |
| `short` | `Int16` |
| `byte` | `Byte` |
| `sbyte` | `SByte` |
| `uint` | `UInt32` |
| `ulong` | `UInt64` |
| `ushort` | `UInt16` |

`float`, `double`, `bool`, `string`, `char`, `decimal`, `object`는 그대로 둔다.

### RKCS012

한 줄이 120자를 넘지 않는다. 글자 수는 바이트가 아니라 문자 수로 센다.

### RKCS013

- 인터페이스 이름은 `I`와 대문자로 시작한다.
- 특성 클래스 이름은 `Attribute`로 끝난다.
- 추상 클래스 이름은 `Base`로 끝난다.
- `Task`, `ValueTask`를 돌려주는 메서드 이름은 `Async`로 끝난다(`Main`, override, 인터페이스 구현은 빼고).

### RKCS014

private과 internal 필드는 접두사를 붙인 camelCase로 쓴다. 인스턴스 필드는 `_camel`, static 필드는 `s_camel`, `[ThreadStatic]` 필드는 `t_camel`이다.
const는 대상이 아니다(PascalCase).

### RKCS015

소스 파일 하나가 500줄을 넘으면 warning, 1000줄을 넘으면 error다.

### RKCS900

`rule_keeper.*` 설정 값이 잘못됐다. 같은 문제는 컴파일 하나에 한 번만 알린다. 막지 않는다.

## 생성 코드

다음 파일은 언제나 보고하지 않는다: `**/obj/**`, `**/bin/**`, `*.g.cs`, `*.g.i.cs`, `*.designer.cs`, `*.generated.cs`.
`.editorconfig`에서 `generated_code = true`로 표시한 파일은 분석기가 보지 않는다. 그 밖의 경로는 `rule-keeper.json`의 `exclude`로 뺀다.

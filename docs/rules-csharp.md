# C# 규칙

rule-keeper의 C# 검사기는 대상 프로젝트를 한 번 빌드하면서 두 가지 검사를 붙인다.

- rule-keeper가 직접 만든 Roslyn 분석기(규칙 ID `RKCS###`).
- .NET에 들어 있는 코드 스타일·품질 검사(`IDE####`, `CA####`) 중 규칙 묶음에 넣은 것.

빌드가 끝나면 `dotnet format whitespace`로 공백 서식도 확인한다(규칙 ID `WHITESPACE`, 기본으로 켠다). 기준은 [WHITESPACE](#whitespace)에 적었다.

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
| [RKCS002](#rkcs002) | bool 이름은 is/has/can/should/needs로 시작(bool 메서드는 Exists/Contains/Try도) | warning |
| [RKCS003](#rkcs003) | 컬렉션 이름은 복수형(사전형 변수를 키로 하나씩만 꺼내 쓰면 단수도 된다) | warning |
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
| [RKCS016](#rkcs016) | 규칙을 끌 때는 이유를 적는다 | warning |
| [RKCS900](#rkcs900) | rule-keeper 설정 값 오류 | warning(알림만) |
| [RKCS901](#rkcs901) | 이유를 적고 규칙을 끈 곳의 기록 | info(위반이 아니다) |
| IDE0007 | 지역 변수는 어디서나 `var` | warning |
| IDE0044 | 바뀌지 않는 필드는 `readonly` | warning |
| IDE0250 | 상태를 바꾸지 않는 struct는 `readonly struct` | warning |
| IDE0251 | 상태를 바꾸지 않는 struct 멤버는 `readonly` | warning |
| CA1852 | 상속하지 않는 internal 클래스는 `sealed` | warning |
| [WHITESPACE](#whitespace) | `dotnet format whitespace`가 고칠 공백 서식 | warning |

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
속성은 `Is`, `Has`, `Can`, `Should`, `Needs`로 시작하고, bool을 돌려주는 메서드는 여기에 `Exists`, `Contains`, `Try`도 쓸 수 있다.
메서드의 `Try`는 out 매개변수가 없어도 된다(`TryRemove(string id)`, `TryAdd(key, value)`). `Tryhard`처럼 `Try` 뒤가 대문자로 이어지지 않으면 앞말로 보지 않는다. 속성의 `TryX`는 여전히 위반이다.
필드 접두사(`_`, `s_`, `t_`)는 떼고 본다. override와 인터페이스 구현처럼 이름을 바꿀 수 없는 곳은 대상이 아니다.
변환 메서드는 대상이 아니다: `To`, `Read`, `Write`, `Parse`, `Opt`로 시작하고 `Bool`·`Boolean`으로 끝나는 메서드(`ReadBool()`, `WriteBool(bool value)`, `OptBool(key, bool fallback)`, `ToBoolean(int)`)와 그 매개변수. 이 이름은 "값이 bool이다"라는 뜻이지 "읽었는가"를 묻지 않는다(2026-12-16 사용자 결정, C++ RKCPP002와 같다). `ReadFlag()`, `CheckBool(bool value)`처럼 한쪽만 맞으면 그대로 본다.

### RKCS003

배열과 `IEnumerable`을 구현한 타입(`string`은 빼고)의 이름은 복수형으로 쓴다. `items`, `players`, `entries`는 준수이고 `list`, `found`, `selected`는 위반이다.

다만 선언 타입만 보지 않고 변수를 실제로 어떻게 쓰는지 본다. `IDictionary`·`IReadOnlyDictionary`를 구현한 사전형 타입(`JsonObject`, `Dictionary` 등)의 변수를 키로 하나씩만 꺼내 쓰면 단수 이름도 된다.

```csharp
// 단건 접근만 한다: item 그대로 둔다
JsonObject item = reply["result"]![0]!.AsObject();
var name = item["name"]!.GetValue<string>();

// 여러 개로 다룬다: fields처럼 복수형이 필요하다
JsonObject fields = reply["result"]![1]!.AsObject();
foreach (var pair in fields)
{
}
```

- 여러 개로 다루는 쓰임(하나라도 있으면 복수형): `foreach` 대상, 컬렉션 인터페이스나 배열을 받는 확장 메서드(LINQ의 `Select`, `Any`, `Count()` 등), LINQ 쿼리 구문(`from x in map`, `join y in map`), `Count`·`Length`·`LongLength`와 컬렉션 인터페이스에 같은 이름이 있는 멤버(`Add`, `Remove`, `Clear`, `Contains`, `Keys`, `Values` 등. `Dictionary.Keys`처럼 인터페이스를 명시적으로 구현하고 공개 멤버를 따로 둔 것도 같다), 컬렉션 인터페이스에 없어도 여러 항목을 다루는 멤버(`ContainsValue`·`IndexOfValue`·`ToArray`·`IsEmpty`·`TryAdd`·`TryRemove`·`RemoveAt`, 정수 위치로 읽고 쓰는 `GetKeyAtIndex`·`GetValueAtIndex`·`SetValueAtIndex`·`GetAt`·`SetAt`. `IsEmpty`는 `Count == 0`과 같은 뜻이다), 자기와 다른 컬렉션 타입 매개변수로 넘김(`IEnumerable<T>` 등), spread(`[.. x]`), 범위 인덱스(`x[1..]`), 컬렉션 초기화(`new() { 1, 2 }`, `[a, b]`).
- 단건 접근: 인덱서(`x["key"]`, `x?["key"]`), `TryGetValue`·`ContainsKey`·`GetValueOrDefault`, 키 초기화(`new JsonObject { ["id"] = 1 }`), 컬렉션 인터페이스에서 오지 않은 그 타입 고유 멤버(`AsObject()`, `ToJsonString()`, `DeepClone()` 등).
- 세지 않는 쓰임: 같은 타입이나 `object` 매개변수로 넘김, 반환, 대입, 패턴 검사, `object` 멤버(`ToString`·`Equals`·`GetHashCode`, 재정의한 것도). 단건 접근이 하나 이상 있어야 단수 이름이 되므로, 세지 않는 쓰임만 있으면 복수형이 필요하다.
- 쓰임을 보는 범위: 지역 변수·패턴 변수·out 변수는 선언한 멤버 안, 매개변수는 본문이 있는 메서드·생성자·지역 함수·람다의 본문(record가 아닌 타입의 기본 생성자 매개변수는 그 타입 안), private 필드·속성은 한 곳에만 선언된(partial로 나뉘지 않은) 그 타입 안.
- 쓰임을 모르는 선언은 복수형을 요구한다: 공개·internal 필드와 속성, 위치 record 매개변수(공개 속성이 된다), abstract·인터페이스·delegate처럼 본문 없는 매개변수.
- 같은 멤버를 가리키면 한정 방식과 상관없이 쓰임으로 센다: `this._map`, `other._map`(같은 타입의 다른 인스턴스), `Owner.s_map`, `other?._map`. 캐스트·`as`·`??`·조건 식(`a ? x : y`)은 값을 그대로 넘기므로 그 바깥 쓰임으로 본다(`foreach (var pair in map ?? fallback)`은 여러 개로 다루는 쓰임). 초기화식도 괄호·`!`·캐스트를 벗겨 보고, `??`·조건 식은 두 쪽 중 센 쪽(여러 개 > 단건 > 세지 않음)을 따른다.
- 이름이 `_`뿐인 매개변수(버림)는 보지 않는다.
- `List`, 배열처럼 정수 위치로 읽는 컨테이너는 인덱서만 써도 복수형이다(`byte[] header`도 그대로 위반).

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

### RKCS016

코드 안에서 rule-keeper가 보고하는 규칙을 끌 때는 이유를 적는다. 이유가 없으면 이 규칙에 걸려 막힌다.

- `#pragma warning disable <ID>`: 바로 위 줄이 `//` 주석 한 줄이어야 하고 그 내용이 이유다. 지시문 줄 끝의 주석(`#pragma warning disable RKCS005 // 이유`)은
  이유로 보지 않는다(주석은 따로 한 줄로 쓴다는 RKCS009와 같은 뜻). 번호 없는 `#pragma warning disable`은 모든 규칙을 끄므로 이유가 필요하다.
- `[SuppressMessage("분류", "<ID>[:이름]", Justification = "이유")]`와 `[assembly: SuppressMessage(...)]`(`GlobalSuppressions.cs` 등): `Justification`이 이유다.
  빈 값과 Visual Studio가 넣는 `<Pending>`은 이유로 보지 않는다. `[UnconditionalSuppressMessage(...)]`와 별칭(`using SM = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;` 뒤 `[SM(...)]`)도
  같은 끄기라 특성 형식으로 알아본다. `category:`처럼 앞 인수에 이름을 붙여도 둘째 인수가 규칙 ID다.
- `#pragma warning restore`는 끄기가 아니다. 비활성 `#if` 구역 안의 `#pragma`도 아무것도 끄지 않으므로 보지 않는다.

대상 ID는 `RKCS`로 시작하는 규칙과 규칙 묶음이 켠 .NET 내장 검사(IDE0007, IDE0044, IDE0250, IDE0251, CA1852)다. rule-keeper가 검사 빌드에 빌드 속성 `RuleKeeperRuleIds`로 알려 준다.
`CS0618` 같은 관계없는 컴파일러 경고를 끈 곳은 보지 않는다.

```csharp
// 프로토콜 표가 정한 크기다
#pragma warning disable RKCS005
public const Int32 HeaderSize = 4 + 2;
#pragma warning restore RKCS005

[SuppressMessage("Naming", "RKCS002", Justification = "외부 JSON 필드 이름")]
public bool Ready { get; init; }
```

이유를 적고 끈 곳은 [RKCS901](#rkcs901)로 기록되고, 이번 작업에서 새로 끈 곳은 Stop 훅이 사람에게 알린다.

### RKCS900

`rule_keeper.*` 설정 값이 잘못됐다. 같은 문제는 컴파일 하나에 한 번만 알린다. 막지 않는다.

### RKCS901

이유를 적고 규칙을 끈 곳의 기록이다(info). rule-keeper는 이것을 위반이 아니라 보고서의 끄기 목록(`suppressions`)으로 옮긴다.

### WHITESPACE

`dotnet format whitespace --verify-no-changes`가 고칠 곳이다. 기본으로 켜고, 프로젝트는 `rule-keeper.json`의 `csharp.formatCheck: false`로 끌 수 있다.
훅에서는 바뀐 파일만 본다.

서식 기준은 MS 기본 서식이다. `dotnet format`은 대상의 `.editorconfig`만 읽고 다른 설정 파일을 받는 입력이 없어서, rule-keeper는 서식 값을
`rules/`에 두지 않는다(두어도 `dotnet format`에 닿지 않는다). 대상 `.editorconfig`에 없는 서식 값은 .NET 서식 옵션의 기본값을 쓰고, 그 기본값이 MS 기본 서식이다.
프로젝트가 다른 서식을 원하면 그 값만 `.editorconfig`에 적는다.

| 옵션 | 기본값 | 모양 |
|---|---|---|
| `csharp_indent_switch_labels` | `true` | `case`는 `switch`보다 한 단계 안 |
| `csharp_indent_case_contents` | `true` | `case` 아래 문장은 `case`보다 한 단계 안 |
| `csharp_indent_case_contents_when_block` | `true` | `case` 아래 `{ }` 블록도 `case`보다 한 단계 안, `break`는 블록 안 |
| `csharp_new_line_before_members_in_object_initializers` | `true` | 여러 줄 object initializer의 멤버는 한 줄에 하나 |
| `csharp_new_line_before_open_brace` | `all` | 여는 중괄호는 새 줄 |

`dotnet format`은 한 줄로 쓴 object initializer(`new Point { X = 1, Y = 2 }`)를 여러 줄로 나누지 않는다. 여러 줄로 쓴 것만 멤버를 한 줄에 하나로 맞춘다.

## 생성 코드

다음 파일은 언제나 보고하지 않는다: `**/obj/**`, `**/bin/**`, `*.g.cs`, `*.g.i.cs`, `*.designer.cs`, `*.generated.cs`.
`.editorconfig`에서 `generated_code = true`로 표시한 파일은 분석기가 보지 않는다. 그 밖의 경로는 `rule-keeper.json`의 `exclude`로 뺀다.

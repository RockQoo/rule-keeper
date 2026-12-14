namespace RuleKeeper.CSharp;

// 규칙마다 에이전트에게 줄 "고치는 법" 한 줄.
internal static class FixHints
{
    private static readonly Dictionary<string, string> s_hints = new(StringComparer.Ordinal)
    {
        ["RKCS001"] = "필드를 속성으로 바꾼다. 외부 API·직렬화 계약이면 바꾸지 말고 사용자에게 알린다.",
        ["RKCS002"] = "is/has/can/should/needs(속성·메서드는 Is/Has/...)로 시작하는 이름으로 바꾸고 모든 참조를 함께 바꾼다.",
        ["RKCS003"] = "여러 개를 뜻하는 복수형 이름으로 바꾼다.",
        ["RKCS004"] = "문자열을 nameof(...)로 바꾼다. 외부 프로토콜 문자열이면 그대로 둔다.",
        ["RKCS005"] = "숫자에 뜻이 드러나는 이름을 붙여 const, enum, 변수로 뺀다.",
        ["RKCS006"] = "메서드를 책임별로 나눈다. 동작과 공개 계약은 그대로 둔다.",
        ["RKCS007"] = "타입을 책임별로 나눈다(partial로 파일만 나누는 것은 해결이 아니다).",
        ["RKCS008"] = "접근 한정자를 적는다. 멤버와 중첩 타입은 private, 최상위 타입은 internal이 기본값이다.",
        ["RKCS009"] = "주석을 바로 위 줄로 옮긴다. 주석 내용은 그대로 둔다.",
        ["RKCS010"] = "연속된 빈 줄을 한 줄로 줄인다.",
        ["RKCS011"] = "진단이 말한 크기 있는 이름(Int32, Int64, Byte 등)으로 바꾼다.",
        ["RKCS012"] = "식, 인수, 조건을 여러 줄로 나눠 120자 안에 넣는다.",
        ["RKCS013"] = "요구하는 이름 모양(I..., ...Attribute, ...Base, ...Async)으로 바꾸고 모든 참조를 함께 바꾼다.",
        ["RKCS014"] = "인스턴스 필드는 _camel, static은 s_camel, [ThreadStatic]은 t_camel로 바꾸고 모든 참조를 함께 바꾼다.",
        ["RKCS015"] = "파일을 책임별로 나눈다.",
        ["IDE0007"] = "지역 변수 선언의 타입을 var로 바꾼다.",
        ["IDE0044"] = "생성자 뒤에 바뀌지 않는 필드에 readonly를 붙인다.",
        ["IDE0250"] = "상태를 바꾸지 않는 struct를 readonly struct로 바꾼다.",
        ["IDE0251"] = "상태를 바꾸지 않는 struct 멤버에 readonly를 붙인다.",
        ["CA1852"] = "상속하지 않는 클래스에 sealed를 붙인다.",
        [CSharpRuleSet.WhitespaceRuleId] = "dotnet format whitespace <대상>을 실행해 공백 서식을 맞춘다.",
    };

    public static string? Get(string ruleId)
    {
        return s_hints.GetValueOrDefault(ruleId);
    }
}

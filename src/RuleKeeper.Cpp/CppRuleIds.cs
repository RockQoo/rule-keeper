namespace RuleKeeper.Cpp;

// rule-keeper가 직접 보는 C++ 규칙. 번호는 같은 뜻의 C# 규칙(RKCS###)과 맞췄다.
// 004(nameof)는 C++에 없고, 005(매직 넘버)는 clang-tidy readability-magic-numbers가 본다.
internal static class CppRuleIds
{
    public const string PublicField = "RKCPP001";
    public const string BooleanName = "RKCPP002";
    public const string CollectionName = "RKCPP003";
    public const string FunctionLength = "RKCPP006";
    public const string TypeLength = "RKCPP007";
    public const string FirstAccessSection = "RKCPP008";
    public const string TrailingComment = "RKCPP009";
    public const string ConsecutiveBlankLines = "RKCPP010";
    public const string IntegerWidth = "RKCPP011";
    public const string LineLength = "RKCPP012";
    public const string InterfaceName = "RKCPP013";
    public const string VariablePrefix = "RKCPP014";
    public const string FileLength = "RKCPP015";
    public const string SmartPointerAlias = "RKCPP016";
    public const string PragmaOnce = "RKCPP017";
    public const string UsingNamespaceInHeader = "RKCPP018";
    public const string SuppressionReason = "RKCPP019";

    public const string ParseErrorPrefix = "clang-diagnostic-";
    public const string MagicNumbers = "readability-magic-numbers";

    private static readonly Dictionary<string, string> s_fixHints = new(StringComparer.Ordinal)
    {
        [PublicField] = "필드를 private으로 두고 접근 함수를 쓴다. 데이터 묶음이면 struct로 바꾼다.",
        [BooleanName] = "bool 이름을 is/has/can/should/needs(함수는 Is/Has/Can/Should/Needs/Exists/Contains)로 시작한다.",
        [CollectionName] = "컬렉션 이름을 복수형으로 바꾼다(players, itemIds).",
        [FunctionLength] = "함수를 작은 함수 여러 개로 나눈다.",
        [TypeLength] = "타입의 책임을 나눠 작은 타입 여러 개로 만든다.",
        [FirstAccessSection] = "class 본문 맨 위에 private:을 쓴다.",
        [TrailingComment] = "주석을 코드 위 줄로 옮긴다.",
        [ConsecutiveBlankLines] = "빈 줄을 하나만 남긴다.",
        [IntegerWidth] = "int32_t, int64_t, uint32_t처럼 크기가 드러나는 타입으로 바꾼다.",
        [LineLength] = "줄을 나눈다.",
        [InterfaceName] = "순수 가상 함수만 있으면 I..., 데이터·구현도 있으면 ...Base로 이름을 바꾼다.",
        [VariablePrefix] = "thread_local은 t_, 파일 안 전역은 s_, 바깥에 보이는 전역은 g_로 시작한다.",
        [FileLength] = "파일을 나눈다.",
        [SmartPointerAlias] = "클래스 안의 별칭(X::SPtr, X::WPtr, X::UPtr)을 쓴다. 일부러 쓴 줄은 끝에 // alias-ok: 이유.",
        [PragmaOnce] = "헤더 맨 위에 #pragma once를 쓴다.",
        [UsingNamespaceInHeader] = "헤더에서는 이름을 한정해서 쓰거나 using 선언(using std::string;)을 함수 안에 둔다.",
        [SuppressionReason] = "코드를 고쳐 규칙을 지킨다. 외부 계약 때문에 끌 수밖에 없으면 표시 뒤에 이유를 쓴다(// NOLINT(검사): 이유).",
    };

    public static string GetFixHint(string ruleId)
    {
        if (s_fixHints.TryGetValue(ruleId, out var hint))
        {
            return hint;
        }

        return $"clang-tidy 검사 {ruleId}의 안내대로 고친다. 일부러 둔 곳은 // NOLINT({ruleId}): 이유.";
    }
}

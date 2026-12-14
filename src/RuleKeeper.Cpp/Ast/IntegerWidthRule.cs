using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// RKCPP011: 크기가 드러나는 정수 타입. int·long·short·unsigned·signed(char와 함께 쓴 것 포함) 대신 int32_t 등을 쓴다.
// 토큰으로 찾으므로 선언, 캐스트, 템플릿 인자 어디에 써도 걸린다. char(글자), long double, size_t, 지시문 줄은 대상이 아니다.
// 다른 곳이 정한 모양은 예외: main 같은 진입점, 재정의(override) 함수의 반환·매개변수, 후위 ++/--의 int, 리터럴 연산자.
internal static class IntegerWidthRule
{
    private static readonly HashSet<string> s_startWords = ["int", "long", "short", "unsigned", "signed"];
    private static readonly HashSet<string> s_typeWords =
        ["int", "long", "short", "unsigned", "signed", "char", "double"];

    private static readonly Dictionary<string, string> s_replacements = new(StringComparer.Ordinal)
    {
        ["int"] = "int32_t",
        ["signed"] = "int32_t",
        ["signed int"] = "int32_t",
        ["unsigned"] = "uint32_t",
        ["unsigned int"] = "uint32_t",
        ["short"] = "int16_t",
        ["short int"] = "int16_t",
        ["unsigned short"] = "uint16_t",
        ["long long"] = "int64_t",
        ["unsigned long long"] = "uint64_t",
        ["unsigned char"] = "uint8_t",
        ["signed char"] = "int8_t",
    };

    public static void Check(
        AstContext context,
        IReadOnlyList<ClangToken> tokens,
        IReadOnlySet<Int32> directiveLines,
        string path)
    {
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            if (token.Kind != CXTokenKind.CXToken_Keyword || !s_startWords.Contains(token.Text))
            {
                continue;
            }

            var words = ReadWords(tokens, index);
            index += words.Count - 1;
            if (words.Contains("double") || directiveLines.Contains(token.Line) || IsExempt(context, token.Cursor))
            {
                continue;
            }

            var spelled = string.Join(' ', words);
            var replacement = s_replacements.GetValueOrDefault(spelled, "int32_t 또는 int64_t");
            var message = $"'{spelled}' 대신 크기가 드러나는 {replacement}를 쓴다";
            var violation = context.Factory.Create(CppRuleIds.IntegerWidth, path, token.Line, token.Column, message);
            context.Collector.Add(violation);
        }
    }

    private static List<string> ReadWords(IReadOnlyList<ClangToken> tokens, Int32 start)
    {
        var words = new List<string>();
        for (var index = start; index < tokens.Count; index++)
        {
            var token = tokens[index];
            if (token.Kind != CXTokenKind.CXToken_Keyword || !s_typeWords.Contains(token.Text))
            {
                break;
            }

            words.Add(token.Text);
        }

        return words;
    }

    private static bool IsExempt(AstContext context, CXCursor cursor)
    {
        var kind = clang.getCursorKind(cursor);
        if (kind == CXCursorKind.CXCursor_ParmDecl)
        {
            var function = clang.getCursorSemanticParent(cursor);
            return IsExemptFunction(context, function) || IsPostfixOperator(function);
        }

        return CursorFacts.IsFunction(kind) && IsExemptFunction(context, cursor);
    }

    private static bool IsExemptFunction(AstContext context, CXCursor function)
    {
        if (!CursorFacts.IsFunction(clang.getCursorKind(function)))
        {
            return false;
        }

        var name = ClangApi.GetSpelling(function);
        return context.Settings.IntegerExemptFunctions.Contains(name, StringComparer.Ordinal) ||
            name.StartsWith("operator\"\"", StringComparison.Ordinal) ||
            CursorFacts.IsOverride(function);
    }

    private static bool IsPostfixOperator(CXCursor function)
    {
        var name = ClangApi.GetSpelling(function);
        return name is "operator++" or "operator--";
    }
}

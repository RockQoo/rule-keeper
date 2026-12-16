using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// 함수 규칙: RKCPP006 함수 길이(본문이 있는 정의), RKCPP002 bool을 돌려주는 함수 이름.
// bool 함수 이름의 앞말(Try 포함, 출력 매개변수가 없어도 된다)은 rules/cpp.json의 booleanFunctionPrefixes 한 곳에 둔다.
internal static class FunctionRules
{
    private const string OperatorPrefix = "operator";

    public static void Check(AstContext context, CXCursor cursor, CXCursorKind kind, string path)
    {
        var name = ClangApi.GetSpelling(cursor);
        if (CursorFacts.IsDefinition(cursor))
        {
            var (startLine, endLine) = CursorFacts.GetLines(cursor);
            var position = CursorFacts.GetPosition(cursor);
            var location = new Location(path, position.Line, position.Column);
            var limits = context.Settings.FunctionLines;
            var what = $"함수 '{GetDisplayName(cursor, name)}'";
            context.Collector.Add(context.Factory.CreateLength(
                CppRuleIds.FunctionLength,
                limits,
                endLine - startLine + 1,
                location,
                what));
        }

        if (kind is CXCursorKind.CXCursor_FunctionDecl or CXCursorKind.CXCursor_CXXMethod
            or CXCursorKind.CXCursor_FunctionTemplate)
        {
            CheckBooleanName(context, cursor, name, path);
        }
    }

    // 선언이 여러 번 나와도(헤더 선언 + 소스 정의) 첫 선언에서 한 번만 본다.
    private static void CheckBooleanName(AstContext context, CXCursor cursor, string name, string path)
    {
        var returnType = clang.getCanonicalType(clang.getCursorResultType(cursor));
        var isExempt = !CursorFacts.IsBoolean(returnType) ||
            !CursorFacts.IsCanonical(cursor) ||
            CursorFacts.IsFromMacro(cursor) ||
            CursorFacts.IsOverride(cursor) ||
            NameFacts.IsConversionName(name) ||
            name.StartsWith(OperatorPrefix, StringComparison.Ordinal) ||
            context.Settings.StlNames.Contains(name, StringComparer.Ordinal);
        if (isExempt || NameFacts.HasWordPrefix(name, context.Settings.BooleanFunctionPrefixes))
        {
            return;
        }

        var prefixes = string.Join("/", context.Settings.BooleanFunctionPrefixes);
        context.Report(CppRuleIds.BooleanName, path, cursor, $"bool을 돌려주는 함수 '{name}'의 이름은 {prefixes}로 시작한다");
    }

    // 멤버 함수는 클래스 이름을 붙인다. 테스트 매크로가 만든 TestBody도 어느 테스트인지 보이게 한다.
    private static string GetDisplayName(CXCursor cursor, string name)
    {
        var parent = clang.getCursorSemanticParent(cursor);
        var isMember = CursorFacts.IsRecord(clang.getCursorKind(parent));
        var parentName = isMember ? ClangApi.GetSpelling(parent) : string.Empty;
        return parentName.Length > 0 ? $"{parentName}::{name}" : name;
    }
}

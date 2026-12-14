using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// 함수 규칙: RKCPP006 함수 길이(본문이 있는 정의), RKCPP002 bool을 돌려주는 함수 이름.
internal static class FunctionRules
{
    private const string OperatorPrefix = "operator";
    private const string TryPrefix = "try";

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
            name.StartsWith(OperatorPrefix, StringComparison.Ordinal) ||
            context.Settings.StlNames.Contains(name, StringComparer.Ordinal) ||
            IsTryPattern(cursor, name);
        if (isExempt || NameFacts.HasWordPrefix(name, context.Settings.BooleanFunctionPrefixes))
        {
            return;
        }

        var prefixes = string.Join("/", context.Settings.BooleanFunctionPrefixes);
        context.Report(CppRuleIds.BooleanName, path, cursor, $"bool을 돌려주는 함수 '{name}'의 이름은 {prefixes}로 시작한다");
    }

    // TryGet(key, out)처럼 결과를 매개변수(const가 아닌 참조나 포인터)로 내보내고 성공 여부를 돌려주는 모양.
    private static bool IsTryPattern(CXCursor cursor, string name)
    {
        if (!NameFacts.HasWordPrefix(name, [TryPrefix]))
        {
            return false;
        }

        var count = clang.Cursor_getNumArguments(cursor);
        for (var index = 0; index < count; index++)
        {
            var type = clang.getCursorType(clang.Cursor_getArgument(cursor, (UInt32)index));
            if (IsOutputType(type))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsOutputType(CXType type)
    {
        var isReference = type.kind is CXTypeKind.CXType_LValueReference or CXTypeKind.CXType_Pointer;
        return isReference && clang.isConstQualifiedType(clang.getPointeeType(type)) == 0;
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

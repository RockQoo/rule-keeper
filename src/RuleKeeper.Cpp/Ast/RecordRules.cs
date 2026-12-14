using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// class·struct·union 정의 규칙: RKCPP007 타입 길이, RKCPP008 class 첫 구역 private:, RKCPP013 I.../...Base.
internal static class RecordRules
{
    private const string BaseSuffix = "Base";

    // 접근 한정자 앞에 와도 "멤버로 시작했다"고 보지 않는 선언: 템플릿 매개변수, friend, static_assert.
    // 선언이 아닌 것(부모 클래스, 특성, 타입 참조, requires 절의 식)도 멤버로 보지 않는다.
    private static readonly HashSet<CXCursorKind> s_nonMemberKinds =
    [
        CXCursorKind.CXCursor_TemplateTypeParameter,
        CXCursorKind.CXCursor_NonTypeTemplateParameter,
        CXCursorKind.CXCursor_TemplateTemplateParameter,
        CXCursorKind.CXCursor_FriendDecl,
        CXCursorKind.CXCursor_StaticAssert,
    ];

    public static void Check(AstContext context, CXCursor cursor, string path)
    {
        var name = ClangApi.GetSpelling(cursor);
        var isAnonymous = clang.Cursor_isAnonymous(cursor) != 0 || name.Length == 0;
        if (!CursorFacts.IsDefinition(cursor) || isAnonymous)
        {
            return;
        }

        CheckLength(context, cursor, name, path);
        if (CursorFacts.IsFromMacro(cursor))
        {
            return;
        }

        var children = ClangApi.GetChildren(cursor);
        if (CursorFacts.GetRecordKeyword(cursor) == CXCursorKind.CXCursor_ClassDecl)
        {
            CheckFirstSection(context, cursor, children, name, path);
        }

        CheckInterfaceName(context, cursor, children, name, path);
    }

    private static void CheckLength(AstContext context, CXCursor cursor, string name, string path)
    {
        var (startLine, endLine) = CursorFacts.GetLines(cursor);
        var position = CursorFacts.GetPosition(cursor);
        var location = new Location(path, position.Line, position.Column);
        var limits = context.Settings.TypeLines;
        var lineCount = endLine - startLine + 1;
        var what = $"타입 '{name}'";
        var violation = context.Factory.CreateLength(CppRuleIds.TypeLength, limits, lineCount, location, what);
        context.Collector.Add(violation);
    }

    // 본문이 접근 한정자 없이 멤버로 시작하면 기본값(private)에 기대는 것이다. 맨 위에 private:을 적는다.
    private static void CheckFirstSection(
        AstContext context,
        CXCursor cursor,
        IReadOnlyList<CXCursor> children,
        string name,
        string path)
    {
        var first = children.FirstOrDefault(child => IsMember(clang.getCursorKind(child)));
        var isMemberFirst = children.Any(child => IsMember(clang.getCursorKind(child))) &&
            clang.getCursorKind(first) != CXCursorKind.CXCursor_CXXAccessSpecifier;
        if (isMemberFirst)
        {
            context.Report(CppRuleIds.FirstAccessSection, path, cursor, $"class '{name}'의 첫 구역에 private:을 쓴다");
        }
    }

    private static bool IsMember(CXCursorKind kind)
    {
        var isDeclaration = clang.isDeclaration(kind) != 0 || kind == CXCursorKind.CXCursor_CXXAccessSpecifier;
        return isDeclaration && !s_nonMemberKinds.Contains(kind);
    }

    // 순수 가상 함수가 있는 타입만 본다. 순수 가상 함수만 있고 데이터가 없으면 인터페이스(I...),
    // 데이터나 구현한 함수도 있으면 추상 클래스(...Base)다.
    private static void CheckInterfaceName(
        AstContext context,
        CXCursor cursor,
        IReadOnlyList<CXCursor> children,
        string name,
        string path)
    {
        var shape = RecordShape.Read(children);
        if (shape.PureVirtualCount == 0)
        {
            return;
        }

        if (shape.IsInterface && !NameFacts.IsInterfaceName(name))
        {
            var message = $"순수 가상 함수만 있는 '{name}'는 인터페이스이므로 I로 시작한다(I 다음 대문자)";
            context.Report(CppRuleIds.InterfaceName, path, cursor, message);
        }
        else if (!shape.IsInterface && !name.EndsWith(BaseSuffix, StringComparison.Ordinal))
        {
            var message = $"순수 가상 함수와 데이터·구현이 함께 있는 '{name}'는 추상 클래스이므로 {BaseSuffix}로 끝난다";
            context.Report(CppRuleIds.InterfaceName, path, cursor, message);
        }
    }
}

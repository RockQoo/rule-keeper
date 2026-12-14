using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// 변수·필드·매개변수 규칙: RKCPP001 public 필드, RKCPP002 bool 이름, RKCPP003 컬렉션 복수형, RKCPP014 전역 접두사.
internal static class VariableRules
{
    private const string ThreadLocalPrefix = "t_";
    private const string InternalPrefix = "s_";
    private const string ExternalPrefix = "g_";

    public static void Check(AstContext context, CXCursor cursor, CXCursorKind kind, string path)
    {
        var name = ClangApi.GetSpelling(cursor);
        if (name.Length == 0 || CursorFacts.IsFromMacro(cursor))
        {
            return;
        }

        if (kind == CXCursorKind.CXCursor_ParmDecl && IsExternalContract(clang.getCursorSemanticParent(cursor)))
        {
            return;
        }

        if (kind == CXCursorKind.CXCursor_FieldDecl)
        {
            CheckPublicField(context, cursor, name, path);
        }

        if (kind == CXCursorKind.CXCursor_VarDecl)
        {
            CheckPrefix(context, cursor, name, path);
        }

        CheckTypeName(context, cursor, name, path);
    }

    // 다른 곳이 정한 모양을 따라야 하는 함수(재정의)의 매개변수는 이름을 고를 수 없다.
    public static bool IsExternalContract(CXCursor function)
    {
        return CursorFacts.IsFunction(clang.getCursorKind(function)) && CursorFacts.IsOverride(function);
    }

    private static void CheckTypeName(AstContext context, CXCursor cursor, string name, string path)
    {
        var type = CursorFacts.GetValueType(cursor);
        var candidate = NameFacts.StripPrefix(name);
        if (CursorFacts.IsBoolean(type) && !NameFacts.HasWordPrefix(candidate, context.Settings.BooleanPrefixes))
        {
            var prefixes = string.Join("/", context.Settings.BooleanPrefixes);
            context.Report(CppRuleIds.BooleanName, path, cursor, $"bool '{name}'의 이름은 {prefixes}로 시작한다");
        }

        if (CursorFacts.IsCollection(type) && !NameFacts.IsPlural(candidate))
        {
            context.Report(CppRuleIds.CollectionName, path, cursor, $"컬렉션 '{name}'의 이름은 복수형으로 쓴다");
        }
    }

    // class(키워드 class)의 public 인스턴스 필드. struct와 static 멤버는 대상이 아니다.
    private static void CheckPublicField(AstContext context, CXCursor cursor, string name, string path)
    {
        var owner = clang.getCursorSemanticParent(cursor);
        var isClass = CursorFacts.GetRecordKeyword(owner) == CXCursorKind.CXCursor_ClassDecl;
        if (isClass && clang.getCXXAccessSpecifier(cursor) == CX_CXXAccessSpecifier.CX_CXXPublic)
        {
            context.Report(CppRuleIds.PublicField, path, cursor, $"class의 public 필드 '{name}'");
        }
    }

    // 전역 변수 접두사: thread_local은 t_, 파일 안에서만 보이면(static, 이름 없는 namespace) s_, 바깥에 보이면 g_.
    // 상수(const, constexpr)는 kPascal이라 clang-tidy가 보고, static 멤버·static 지역 변수의 s_도 clang-tidy가 본다.
    private static void CheckPrefix(AstContext context, CXCursor cursor, string name, string path)
    {
        var isThreadLocal = clang.getCursorTLSKind(cursor) != CXTLSKind.CXTLS_None;
        if (isThreadLocal != name.StartsWith(ThreadLocalPrefix, StringComparison.Ordinal))
        {
            var message = isThreadLocal
                ? $"thread_local 변수 '{name}'는 {ThreadLocalPrefix}로 시작한다"
                : $"'{name}'는 thread_local이 아니므로 {ThreadLocalPrefix}로 시작하지 않는다";
            context.Report(CppRuleIds.VariablePrefix, path, cursor, message);
            return;
        }

        var expected = isThreadLocal ? null : GetGlobalPrefix(cursor);
        if (expected is not null && !name.StartsWith(expected, StringComparison.Ordinal))
        {
            var where = expected == InternalPrefix ? "파일 안 전역 변수" : "바깥에 보이는 전역 변수";
            context.Report(CppRuleIds.VariablePrefix, path, cursor, $"{where} '{name}'는 {expected}로 시작한다");
        }
    }

    private static string? GetGlobalPrefix(CXCursor cursor)
    {
        var parentKind = clang.getCursorKind(clang.getCursorSemanticParent(cursor));
        var isNamespaceScope = parentKind is CXCursorKind.CXCursor_Namespace
            or CXCursorKind.CXCursor_TranslationUnit
            or CXCursorKind.CXCursor_LinkageSpec;
        if (!isNamespaceScope || clang.isConstQualifiedType(clang.getCursorType(cursor)) != 0)
        {
            return null;
        }

        var linkage = clang.getCursorLinkage(cursor);
        return linkage == CXLinkageKind.CXLinkage_External ? ExternalPrefix : InternalPrefix;
    }
}

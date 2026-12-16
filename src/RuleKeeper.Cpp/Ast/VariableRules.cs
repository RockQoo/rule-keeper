using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// 변수·필드·매개변수 규칙: RKCPP001 public 필드, RKCPP002 bool 이름, RKCPP003 컬렉션 복수형, RKCPP014 전역 접두사.
internal static class VariableRules
{
    private const string ThreadLocalPrefix = "t_";
    private const string InternalPrefix = "s_";
    private const string ExternalPrefix = "g_";
    private const string TryPrefix = "try";

    // 프로그램 시작 함수의 매개변수(argc, argv, envp)는 언어 관례 이름이라 보지 않는다.
    private static readonly string[] s_entryPoints = ["main", "wmain"];

    // ancestors: 이 선언을 둘러싼 커서들(바깥부터). RKCPP003이 쓰임을 볼 범위를 찾는 데 쓴다.
    public static void Check(
        AstContext context,
        CXCursor cursor,
        CXCursorKind kind,
        string path,
        IReadOnlyList<CXCursor> ancestors)
    {
        var name = ClangApi.GetSpelling(cursor);
        if (name.Length == 0 || CursorFacts.IsFromMacro(cursor))
        {
            return;
        }

        if (kind == CXCursorKind.CXCursor_ParmDecl && IsFixedParameter(clang.getCursorSemanticParent(cursor)))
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

        CheckTypeName(context, new Declaration(cursor, kind, name, path), ancestors);
    }

    // 다른 곳이 정한 모양을 따라야 하는 함수(재정의)의 매개변수는 이름을 고를 수 없다.
    public static bool IsExternalContract(CXCursor function)
    {
        return CursorFacts.IsFunction(clang.getCursorKind(function)) && CursorFacts.IsOverride(function);
    }

    // 이름을 고를 수 없는 매개변수: 재정의 함수, main·wmain.
    private static bool IsFixedParameter(CXCursor function)
    {
        return IsExternalContract(function) ||
            (CursorFacts.IsFunction(clang.getCursorKind(function)) &&
                s_entryPoints.Contains(ClangApi.GetSpelling(function), StringComparer.Ordinal));
    }

    private static void CheckTypeName(AstContext context, Declaration declaration, IReadOnlyList<CXCursor> ancestors)
    {
        var (cursor, kind, name, path) = declaration;
        var type = CursorFacts.GetValueType(cursor);
        var candidate = NameFacts.StripPrefix(name);
        var isBooleanExempt = kind == CXCursorKind.CXCursor_ParmDecl &&
            (IsTryOutput(cursor) || IsConversionParameter(cursor));
        if (CursorFacts.IsBoolean(type) &&
            !isBooleanExempt &&
            !NameFacts.HasWordPrefix(candidate, context.Settings.BooleanPrefixes))
        {
            var prefixes = string.Join("/", context.Settings.BooleanPrefixes);
            context.Report(CppRuleIds.BooleanName, path, cursor, $"bool '{name}'의 이름은 {prefixes}로 시작한다");
        }

        // 사전형을 키로 하나씩만 다루면 단수 이름도 된다(RKCS003과 같은 쓰임 판단, CollectionUsage).
        var isCollection = CursorFacts.IsCollection(type) &&
            !NameFacts.IsPlural(candidate) &&
            !NameFacts.IsDiscardName(candidate);
        if (isCollection && !CollectionUsage.IsUsedAsSingleItem(cursor, kind, type, ancestors))
        {
            context.Report(CppRuleIds.CollectionName, path, cursor, $"컬렉션 '{name}'의 이름은 복수형으로 쓴다");
        }
    }

    // Try 함수가 결과를 내보내는 매개변수(const가 아닌 참조). C#에서 Try 메서드의 out bool을 보지 않는 것과 같다.
    private static bool IsTryOutput(CXCursor parameter)
    {
        var function = clang.getCursorSemanticParent(parameter);
        var type = clang.getCursorType(parameter);
        var isOutput = type.kind == CXTypeKind.CXType_LValueReference &&
            clang.isConstQualifiedType(clang.getPointeeType(type)) == 0;
        return isOutput && NameFacts.HasWordPrefix(ClangApi.GetSpelling(function), [TryPrefix]);
    }

    // 변환 함수(WriteBool(bool value), OptBool(key, bool fallback))의 매개변수. C# RKCS002와 같다.
    private static bool IsConversionParameter(CXCursor parameter)
    {
        return NameFacts.IsConversionName(ClangApi.GetSpelling(clang.getCursorSemanticParent(parameter)));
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

    private readonly record struct Declaration(CXCursor Cursor, CXCursorKind Kind, string Name, string Path);
}

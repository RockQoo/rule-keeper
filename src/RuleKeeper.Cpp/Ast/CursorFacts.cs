using System.Text.RegularExpressions;
using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// 커서(선언·문장) 하나에 대한 사실. libclang C API(clang_*)만 쓴다.
internal static partial class CursorFacts
{
    private static readonly HashSet<CXCursorKind> s_recordKinds =
    [
        CXCursorKind.CXCursor_ClassDecl,
        CXCursorKind.CXCursor_StructDecl,
        CXCursorKind.CXCursor_UnionDecl,
        CXCursorKind.CXCursor_ClassTemplate,
        CXCursorKind.CXCursor_ClassTemplatePartialSpecialization,
    ];

    private static readonly HashSet<CXCursorKind> s_functionKinds =
    [
        CXCursorKind.CXCursor_FunctionDecl,
        CXCursorKind.CXCursor_CXXMethod,
        CXCursorKind.CXCursor_Constructor,
        CXCursorKind.CXCursor_Destructor,
        CXCursorKind.CXCursor_ConversionFunction,
        CXCursorKind.CXCursor_FunctionTemplate,
    ];

    private static readonly HashSet<CXTypeKind> s_arrayKinds =
    [
        CXTypeKind.CXType_ConstantArray,
        CXTypeKind.CXType_IncompleteArray,
        CXTypeKind.CXType_VariableArray,
        CXTypeKind.CXType_DependentSizedArray,
    ];

    private static readonly HashSet<CXTypeKind> s_characterKinds =
    [
        CXTypeKind.CXType_Char_S,
        CXTypeKind.CXType_Char_U,
        CXTypeKind.CXType_SChar,
        CXTypeKind.CXType_UChar,
        CXTypeKind.CXType_WChar,
        CXTypeKind.CXType_Char16,
        CXTypeKind.CXType_Char32,
    ];

    public static bool IsRecord(CXCursorKind kind)
    {
        return s_recordKinds.Contains(kind);
    }

    public static bool IsFunction(CXCursorKind kind)
    {
        return s_functionKinds.Contains(kind);
    }

    // class·struct·union 중 무엇으로 선언했는가. 템플릿은 그 템플릿이 만드는 것의 종류다.
    public static CXCursorKind GetRecordKeyword(CXCursor cursor)
    {
        var kind = clang.getCursorKind(cursor);
        return kind is CXCursorKind.CXCursor_ClassTemplate or CXCursorKind.CXCursor_ClassTemplatePartialSpecialization
            ? clang.getTemplateCursorKind(cursor)
            : kind;
    }

    public static bool IsDefinition(CXCursor cursor)
    {
        return clang.isCursorDefinition(cursor) != 0;
    }

    public static bool IsCanonical(CXCursor cursor)
    {
        return clang.equalCursors(cursor, clang.getCanonicalCursor(cursor)) != 0;
    }

    // 이름이 매크로 안에서 생겼는가(gtest의 TEST처럼). 그런 이름은 사람이 쓴 이름이 아니다.
    public static bool IsFromMacro(CXCursor cursor)
    {
        var location = clang.getCursorLocation(cursor);
        var expansion = ClangApi.GetExpansion(location);
        var spelling = ClangApi.GetSpelling(location);
        return expansion.File != spelling.File || expansion.Offset != spelling.Offset;
    }

    public static (Int32 StartLine, Int32 EndLine) GetLines(CXCursor cursor)
    {
        var extent = clang.getCursorExtent(cursor);
        var start = ClangApi.GetExpansion(clang.getRangeStart(extent));
        var end = ClangApi.GetExpansion(clang.getRangeEnd(extent));
        return (start.Line, Math.Max(start.Line, end.Line));
    }

    public static ClangPosition GetPosition(CXCursor cursor)
    {
        return ClangApi.GetExpansion(clang.getCursorLocation(cursor));
    }

    public static bool IsOverride(CXCursor cursor)
    {
        return ClangApi.CountOverridden(cursor) > 0;
    }

    public static CXType GetValueType(CXCursor cursor)
    {
        return clang.getCanonicalType(clang.getNonReferenceType(clang.getCursorType(cursor)));
    }

    public static bool IsBoolean(CXType canonicalType)
    {
        if (canonicalType.kind == CXTypeKind.CXType_Bool)
        {
            return true;
        }

        return AtomicBoolPattern().IsMatch(ClangApi.GetSpelling(canonicalType));
    }

    // 표준 컨테이너나 배열(문자 배열은 문자열이라 빼고).
    public static bool IsCollection(CXType canonicalType)
    {
        if (s_arrayKinds.Contains(canonicalType.kind))
        {
            var element = clang.getCanonicalType(clang.getArrayElementType(canonicalType));
            return !s_characterKinds.Contains(element.kind);
        }

        return ContainerPattern().IsMatch(ClangApi.GetSpelling(canonicalType));
    }

    [GeneratedRegex(@"^(const\s+)?(volatile\s+)?std::(\w+::)*atomic<bool>$")]
    private static partial Regex AtomicBoolPattern();

    [GeneratedRegex(
        @"^(const\s+)?(volatile\s+)?std::(\w+::)*(vector|list|forward_list|deque|array|set|multiset|map|multimap|" +
        @"unordered_set|unordered_multiset|unordered_map|unordered_multimap|flat_set|flat_map|flat_multiset|" +
        @"flat_multimap|span|valarray|queue|stack|priority_queue)<")]
    private static partial Regex ContainerPattern();
}

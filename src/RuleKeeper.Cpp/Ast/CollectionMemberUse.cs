using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// RKCPP003 쓰임 판단 가운데 멤버 호출(x.find(k), x.size())과 함수 호출(f(x), x[k])을 나눈다.
// C# RKCS003의 CollectionMemberUse와 같은 기준이다: 키 하나를 조회·대입하면 단건, 크기·전체·넣기·지우기·순서 위치는 여러 개.
internal static class CollectionMemberUse
{
    private const string StdNamespace = "std";
    private const string IndexOperator = "operator[]";

    // 키 하나를 다루는 멤버. insert_or_assign은 x[k] = v와 같은 일이다.
    // reserve·rehash(용량)는 C#의 EnsureCapacity·TrimExcess가 지금 단건으로 세지는 것과 맞춘다(사용자 결정 대기).
    private static readonly HashSet<string> s_singleMemberNames =
        ["at", "find", "contains", "count", "insert_or_assign", "reserve", "rehash"];

    // 여러 항목을 다루는 멤버. try_emplace는 C#의 TryAdd처럼 넣기다.
    // lower_bound·upper_bound·equal_range는 순서 위치(범위의 시작·끝)를 돌려주므로 C#의 GetKeyAtIndex처럼 여러 개로 본다.
    // end·cend는 find 결과와 비교하는 단건 조회 관용구(found != x.end())에 쓰이므로 어느 쪽으로도 세지 않는다.
    private static readonly HashSet<string> s_manyMemberNames =
    [
        "begin", "cbegin", "rbegin", "crbegin", "rend", "crend", "size", "empty", "max_size", "clear", "insert",
        "insert_range", "emplace", "emplace_hint", "try_emplace", "erase", "extract", "merge", "lower_bound",
        "upper_bound", "equal_range", "bucket_count", "max_bucket_count", "load_factor", "keys", "values", "replace",
    ];

    // 컨테이너를 받아 전체를 훑는 표준 함수(std::size(x) 등). std::end는 x.end()와 같이 세지 않는다.
    private static readonly HashSet<string> s_manyStdFunctionNames =
        ["begin", "cbegin", "rbegin", "crbegin", "rend", "crend", "size", "ssize", "empty", "data", "erase_if"];

    // 값을 그대로 돌려주는 표준 함수. 그 바깥 쓰임으로 판단한다.
    private static readonly HashSet<string> s_passThroughNames = ["move", "forward", "as_const"];

    private static readonly HashSet<string> s_rangeNamespaces = ["ranges", "views"];

    public static CollectionUseKind ClassifyMember(string name)
    {
        if (s_singleMemberNames.Contains(name))
        {
            return CollectionUseKind.Single;
        }

        return s_manyMemberNames.Contains(name) ? CollectionUseKind.Many : CollectionUseKind.Neutral;
    }

    // std::move(x)처럼 값을 그대로 돌려주는 호출의 인수인가.
    public static bool IsPassThrough(CXCursor call, Int32 position)
    {
        var callee = clang.getCursorReferenced(call);
        var children = ClangApi.GetChildren(call);
        var isArgument = position > 0 && children.Count > 0 && IsCalleeExpression(children[0], callee);
        return isArgument && IsStdFunction(callee) && s_passThroughNames.Contains(ClangApi.GetSpelling(callee));
    }

    // call의 position번째 자식이 컬렉션일 때. 멤버 연산자의 객체면 연산자 이름으로, 인수면 받는 매개변수로 본다.
    public static CollectionUseKind ClassifyCall(CXCursor call, Int32 position, CXType declaredType)
    {
        var callee = clang.getCursorReferenced(call);
        if (clang.Cursor_isNull(callee) != 0)
        {
            return CollectionUseKind.Neutral;
        }

        var argument = FindArgumentIndex(call, callee, position);
        if (argument is not { } index)
        {
            return CollectionUseKind.Neutral;
        }

        if (index < 0)
        {
            var isIndexer = ClangApi.GetSpelling(callee) == IndexOperator;
            return isIndexer ? CollectionUseKind.Single : CollectionUseKind.Neutral;
        }

        return ClassifyArgument(callee, index, declaredType);
    }

    // 매개변수 번호. 멤버 연산자(x[k], x == y)의 객체는 -1, 호출되는 함수 자체나 알 수 없는 자리는 null.
    // libclang은 연산자 호출의 자식을 "첫 피연산자, 연산자, 나머지 피연산자" 차례로, 보통 호출을 "함수, 인수" 차례로,
    // 생성자 호출을 "인수" 차례로 준다.
    private static Int32? FindArgumentIndex(CXCursor call, CXCursor callee, Int32 position)
    {
        var children = ClangApi.GetChildren(call);
        if (clang.getCursorKind(callee) == CXCursorKind.CXCursor_Constructor)
        {
            return position;
        }

        if (children.Count > 0 && IsCalleeExpression(children[0], callee))
        {
            return position > 0 ? position - 1 : null;
        }

        if (children.Count < 2 || !IsCalleeExpression(children[1], callee) || position == 1)
        {
            return null;
        }

        var operand = position == 0 ? 0 : position - 1;
        var isMember = clang.getCursorKind(callee) == CXCursorKind.CXCursor_CXXMethod;
        return isMember ? operand - 1 : operand;
    }

    private static bool IsCalleeExpression(CXCursor child, CXCursor callee)
    {
        var referenced = clang.getCursorReferenced(child);
        return clang.Cursor_isNull(referenced) == 0 && clang.equalCursors(referenced, callee) != 0;
    }

    // 범위 알고리즘(std::ranges, std::views)과 컨테이너 전체를 보는 표준 함수에 넘기면 여러 개다.
    // 그 밖에는 받는 매개변수를 본다: 같은 타입(참조·const 포함)이면 세지 않고, 다른 컬렉션 타입이면 여러 개다.
    private static CollectionUseKind ClassifyArgument(CXCursor callee, Int32 index, CXType declaredType)
    {
        var namespaces = GetNamespaces(callee);
        var isStd = namespaces.Count > 0 && namespaces[0] == StdNamespace;
        var isRange = isStd && namespaces.Any(s_rangeNamespaces.Contains);
        var isStdFunction = isStd && s_manyStdFunctionNames.Contains(ClangApi.GetSpelling(callee));
        if (isRange || isStdFunction)
        {
            return CollectionUseKind.Many;
        }

        var functionType = clang.getCursorType(callee);
        if (index >= clang.getNumArgTypes(functionType))
        {
            return CollectionUseKind.Neutral;
        }

        var parameterType = Normalize(clang.getArgType(functionType, (UInt32)index));
        if (clang.equalTypes(parameterType, Normalize(declaredType)) != 0)
        {
            return CollectionUseKind.Neutral;
        }

        return CursorFacts.IsCollection(parameterType) ? CollectionUseKind.Many : CollectionUseKind.Neutral;
    }

    private static CXType Normalize(CXType type)
    {
        return clang.getUnqualifiedType(clang.getCanonicalType(clang.getNonReferenceType(type)));
    }

    private static bool IsStdFunction(CXCursor callee)
    {
        var namespaces = GetNamespaces(callee);
        return namespaces.Count > 0 && namespaces[0] == StdNamespace;
    }

    // 바깥 네임스페이스부터 차례로. std::ranges::_Count_fn::operator()이면 ["std", "ranges"].
    private static List<string> GetNamespaces(CXCursor cursor)
    {
        var namespaces = new List<string>();
        var current = clang.getCursorSemanticParent(cursor);
        while (clang.Cursor_isNull(current) == 0 &&
            clang.getCursorKind(current) != CXCursorKind.CXCursor_TranslationUnit)
        {
            if (clang.getCursorKind(current) == CXCursorKind.CXCursor_Namespace)
            {
                namespaces.Insert(0, ClangApi.GetSpelling(current));
            }

            current = clang.getCursorSemanticParent(current);
        }

        return namespaces;
    }
}

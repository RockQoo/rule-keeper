using System.Text.RegularExpressions;
using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// RKCPP003 완화: C# RKCS003과 같이 컬렉션 변수를 실제로 어떻게 쓰는지 본다(2026-12-15 C# 사용자 결정, 2026-12-16 C++에 맞춤).
// 사전형(map, unordered_map, flat_map, pmr 변형 포함)을 키로 하나씩만 다루면(x[k], at, find, contains, count) 단수 이름을 허용한다.
// 여러 개로 다루는 쓰임(range-for, size·insert·erase 같은 멤버, 범위 알고리즘에 넘김, 원소가 있는 초기화 목록)이 하나라도 있으면
// 복수형이 필요하다. 같은 타입으로 넘김, 반환, 대입, move는 어느 쪽으로도 세지 않는다.
internal static partial class CollectionUsage
{
    // 이 선언의 쓰임을 모두 보고, 단건 접근이 하나 이상이고 여러 개로 다루는 쓰임이 없으면 true.
    public static bool IsUsedAsSingleItem(
        CXCursor declaration,
        CXCursorKind kind,
        CXType valueType,
        IReadOnlyList<CXCursor> ancestors)
    {
        if (!KeyedCollectionPattern().IsMatch(ClangApi.GetSpelling(valueType)) ||
            CollectionScope.Find(declaration, kind, ancestors) is not { } scopes ||
            HasElementInitializer(declaration))
        {
            return false;
        }

        var target = clang.getCanonicalCursor(declaration);
        var uses = new List<CollectionUseKind>();
        foreach (var scope in scopes)
        {
            CollectUses([new PathStep(scope, 0)], target, valueType, uses);
        }

        return uses.Contains(CollectionUseKind.Single) && !uses.Contains(CollectionUseKind.Many);
    }

    // 키 하나로 값 하나를 찾는 사전형. 키가 겹치는 multimap 계열, set, 순서로 읽는 컨테이너는 완화하지 않는다.
    // 넓히려면 여기를 바꾼다(C#의 CollectionUsage.CanRelax와 같은 자리).
    [GeneratedRegex(@"^(const\s+)?(volatile\s+)?std::(\w+::)*(map|unordered_map|flat_map)<")]
    private static partial Regex KeyedCollectionPattern();

    // 원소가 있는 초기화 목록({{1, 2}}, = {{1, 2}})은 여러 개를 넣는 것이다. {}·복사·move 초기화는 세지 않는다.
    private static bool HasElementInitializer(CXCursor declaration)
    {
        var expressions = ClangApi.GetChildren(declaration)
            .Where(child => clang.isExpression(clang.getCursorKind(child)) != 0)
            .ToList();
        return expressions.Count > 0 && HasElements(expressions[^1]);
    }

    private static bool HasElements(CXCursor expression)
    {
        var children = ClangApi.GetChildren(expression);
        return clang.getCursorKind(expression) switch
        {
            CXCursorKind.CXCursor_InitListExpr => children.Count > 0,
            CXCursorKind.CXCursor_UnexposedExpr or CXCursorKind.CXCursor_ParenExpr =>
                children.Count > 0 && HasElements(children[0]),
            CXCursorKind.CXCursor_CallExpr when IsConstructorCall(expression) => children.Any(HasElements),
            _ => false,
        };
    }

    private static bool IsConstructorCall(CXCursor call)
    {
        return clang.getCursorKind(clang.getCursorReferenced(call)) == CXCursorKind.CXCursor_Constructor;
    }

    // steps 마지막 커서의 자식을 훑어 target을 가리키는 참조마다 쓰임을 센다.
    private static void CollectUses(
        List<PathStep> steps,
        CXCursor target,
        CXType valueType,
        List<CollectionUseKind> uses)
    {
        var children = ClangApi.GetChildren(steps[^1].Cursor);
        for (var index = 0; index < children.Count; index++)
        {
            steps.Add(new PathStep(children[index], index));
            if (IsReferenceTo(children[index], target))
            {
                uses.Add(Classify(steps, valueType));
            }
            else
            {
                CollectUses(steps, target, valueType, uses);
            }

            steps.RemoveAt(steps.Count - 1);
        }
    }

    private static bool IsReferenceTo(CXCursor cursor, CXCursor target)
    {
        var kind = clang.getCursorKind(cursor);
        if (kind is not (CXCursorKind.CXCursor_DeclRefExpr or CXCursorKind.CXCursor_MemberRefExpr))
        {
            return false;
        }

        var referenced = clang.getCursorReferenced(cursor);
        return clang.Cursor_isNull(referenced) == 0 &&
            clang.equalCursors(clang.getCanonicalCursor(referenced), target) != 0;
    }

    // 값을 그대로 넘기는 식(괄호, 캐스트, 암시 변환, 조건 식의 결과 쪽, std::move)을 벗긴 바깥에서 쓰임을 본다.
    private static CollectionUseKind Classify(List<PathStep> steps, CXType valueType)
    {
        var index = steps.Count - 1;
        while (index > 0 && IsSameValue(steps[index - 1].Cursor, steps[index].Index))
        {
            index--;
        }

        if (index == 0)
        {
            return CollectionUseKind.Neutral;
        }

        var parent = steps[index - 1].Cursor;
        var position = steps[index].Index;
        return clang.getCursorKind(parent) switch
        {
            CXCursorKind.CXCursor_MemberRefExpr when position == 0 =>
                CollectionMemberUse.ClassifyMember(ClangApi.GetSpelling(parent)),
            CXCursorKind.CXCursor_CallExpr => CollectionMemberUse.ClassifyCall(parent, position, valueType),
            CXCursorKind.CXCursor_CXXForRangeStmt when position == 1 => CollectionUseKind.Many,
            _ => CollectionUseKind.Neutral,
        };
    }

    private static bool IsSameValue(CXCursor parent, Int32 position)
    {
        return clang.getCursorKind(parent) switch
        {
            CXCursorKind.CXCursor_UnexposedExpr or CXCursorKind.CXCursor_ParenExpr or
                CXCursorKind.CXCursor_CStyleCastExpr or CXCursorKind.CXCursor_CXXStaticCastExpr or
                CXCursorKind.CXCursor_CXXConstCastExpr or CXCursorKind.CXCursor_CXXFunctionalCastExpr => true,
            CXCursorKind.CXCursor_ConditionalOperator => position > 0,
            CXCursorKind.CXCursor_CallExpr => CollectionMemberUse.IsPassThrough(parent, position),
            _ => false,
        };
    }

    // 범위의 맨 위(scope)부터 참조까지의 커서와, 각 커서가 부모의 몇 번째 자식인가.
    private readonly record struct PathStep(CXCursor Cursor, Int32 Index);
}

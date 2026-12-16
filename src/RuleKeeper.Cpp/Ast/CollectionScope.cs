using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// RKCPP003 쓰임을 다 아는 범위(C# RKCS003과 같은 기준). null이면 쓰임을 모르는 선언이라 복수형을 요구한다.
// - 지역 변수: 그것을 둘러싼 함수나 람다.
// - 매개변수: 본문이 있는 함수 정의나 람다. 본문 없는 선언(헤더의 선언, 순수 가상 함수)은 쓰는 곳이 바깥이다.
// - private 멤버: 그 class 본문과, 멤버 함수의 바깥 정의. 멤버 함수 정의가 모두 class와 같은 파일에 있고 friend가 없을 때만이다.
//   정의가 다른 .cpp에 있으면 바뀐 파일만 보는 검사(훅)와 저장소 전체 검사의 결과가 달라지므로 쓰임을 모르는 것으로 둔다.
//   C#에서 partial로 나뉜 타입을 모르는 것으로 두는 것과 같다.
// - public·protected 멤버, 전역 변수: 바깥(다른 파일, 자식 class)에서 쓰므로 모른다.
internal static class CollectionScope
{
    public static IReadOnlyList<CXCursor>? Find(
        CXCursor declaration,
        CXCursorKind kind,
        IReadOnlyList<CXCursor> ancestors)
    {
        if (kind == CXCursorKind.CXCursor_ParmDecl)
        {
            return ParameterScope(ancestors);
        }

        var owner = clang.getCursorSemanticParent(declaration);
        var ownerKind = clang.getCursorKind(owner);
        if (CursorFacts.IsFunction(ownerKind) || ownerKind == CXCursorKind.CXCursor_LambdaExpr)
        {
            return LocalScope(ancestors);
        }

        return CursorFacts.IsRecord(ownerKind) ? PrivateMemberScope(declaration, owner) : null;
    }

    private static IReadOnlyList<CXCursor>? ParameterScope(IReadOnlyList<CXCursor> ancestors)
    {
        if (ancestors.Count == 0)
        {
            return null;
        }

        var owner = ancestors[^1];
        var ownerKind = clang.getCursorKind(owner);
        var hasBody = ownerKind == CXCursorKind.CXCursor_LambdaExpr ||
            (CursorFacts.IsFunction(ownerKind) && CursorFacts.IsDefinition(owner));
        return hasBody ? [owner] : null;
    }

    private static IReadOnlyList<CXCursor>? LocalScope(IReadOnlyList<CXCursor> ancestors)
    {
        for (var index = ancestors.Count - 1; index >= 0; index--)
        {
            var kind = clang.getCursorKind(ancestors[index]);
            if (CursorFacts.IsFunction(kind) || kind == CXCursorKind.CXCursor_LambdaExpr)
            {
                return [ancestors[index]];
            }
        }

        return null;
    }

    private static IReadOnlyList<CXCursor>? PrivateMemberScope(CXCursor member, CXCursor record)
    {
        if (clang.getCXXAccessSpecifier(member) != CX_CXXAccessSpecifier.CX_CXXPrivate)
        {
            return null;
        }

        var scopes = new List<CXCursor> { record };
        var file = CursorFacts.GetPosition(record).File;
        return TryAddMemberDefinitions(record, file, scopes) ? scopes : null;
    }

    // 멤버 함수(안쪽 class의 것도)의 바깥 정의를 scopes에 더한다. 정의를 이 파일에서 찾지 못하거나 friend가 있으면 false.
    // 순수 가상 함수는 본문이 없으므로 건너뛴다.
    private static bool TryAddMemberDefinitions(CXCursor record, nint file, List<CXCursor> scopes)
    {
        foreach (var child in ClangApi.GetChildren(record))
        {
            var kind = clang.getCursorKind(child);
            var isNestedRecord = CursorFacts.IsRecord(kind);
            var isNestedUnknown = isNestedRecord && !TryAddMemberDefinitions(child, file, scopes);
            if (kind == CXCursorKind.CXCursor_FriendDecl || isNestedUnknown)
            {
                return false;
            }

            var needsDefinition = CursorFacts.IsFunction(kind) &&
                !CursorFacts.IsDefinition(child) &&
                clang.CXXMethod_isPureVirtual(child) == 0;
            if (needsDefinition && !TryAddDefinition(child, file, scopes))
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryAddDefinition(CXCursor function, nint file, List<CXCursor> scopes)
    {
        var definition = clang.getCursorDefinition(function);
        if (clang.Cursor_isNull(definition) != 0 || CursorFacts.GetPosition(definition).File != file)
        {
            return false;
        }

        scopes.Add(definition);
        return true;
    }
}

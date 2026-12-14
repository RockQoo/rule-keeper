using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// 타입 본문의 모양: 순수 가상 함수 수와, 데이터나 구현한 함수가 있는가.
// 생성자·소멸자, = default·= delete 함수(복사 막기 등)는 구현으로 보지 않는다.
internal readonly record struct RecordShape(Int32 PureVirtualCount, bool HasDataOrImplementation)
{
    public bool IsInterface => PureVirtualCount > 0 && !HasDataOrImplementation;

    public static RecordShape Read(IReadOnlyList<CXCursor> children)
    {
        var pureVirtualCount = 0;
        var hasDataOrImplementation = false;
        foreach (var child in children)
        {
            var kind = clang.getCursorKind(child);
            if (kind == CXCursorKind.CXCursor_CXXMethod && clang.CXXMethod_isPureVirtual(child) != 0)
            {
                pureVirtualCount++;
                continue;
            }

            hasDataOrImplementation |= IsDataOrImplementation(child, kind);
        }

        return new RecordShape(pureVirtualCount, hasDataOrImplementation);
    }

    private static bool IsDataOrImplementation(CXCursor child, CXCursorKind kind)
    {
        return kind switch
        {
            CXCursorKind.CXCursor_FieldDecl or CXCursorKind.CXCursor_VarDecl => true,
            CXCursorKind.CXCursor_FunctionTemplate or CXCursorKind.CXCursor_ConversionFunction => true,
            CXCursorKind.CXCursor_CXXMethod => clang.CXXMethod_isDefaulted(child) == 0 &&
                clang.CXXMethod_isDeleted(child) == 0,
            _ => false,
        };
    }
}

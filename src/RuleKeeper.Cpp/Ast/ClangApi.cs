using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// 소스 위치(파일 핸들, 줄, 칸, 글자 위치). 줄·칸은 1부터다.
internal readonly record struct ClangPosition(nint File, Int32 Line, Int32 Column, Int32 Offset);

// libclang 토큰 하나와 그 토큰을 덮는 가장 안쪽 커서.
internal sealed record ClangToken(string Text, CXTokenKind Kind, Int32 Line, Int32 Column, CXCursor Cursor);

// libclang C API를 부르는 곳을 여기 한 곳에 모은다. 포인터를 다루는 코드(unsafe)는 이 클래스 밖으로 나가지 않는다.
// ClangSharp의 고수준 API는 별도 네이티브 라이브러리(libClangSharp)가 필요하므로 쓰지 않고 clang_* 함수만 부른다.
internal static unsafe class ClangApi
{
    public static IReadOnlyList<CXCursor> GetChildren(CXCursor parent)
    {
        var children = new List<CXCursor>();
        var handle = GCHandle.Alloc(children);
        try
        {
            clang.visitChildren(parent, &CollectChild, (void*)GCHandle.ToIntPtr(handle));
        }
        finally
        {
            handle.Free();
        }

        return children;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static CXChildVisitResult CollectChild(CXCursor cursor, CXCursor parent, void* clientData)
    {
        var children = (List<CXCursor>)GCHandle.FromIntPtr((nint)clientData).Target!;
        children.Add(cursor);
        return CXChildVisitResult.CXChildVisit_Continue;
    }

    // 매크로로 생긴 코드는 매크로를 쓴 자리(펼친 위치)를 돌려준다.
    public static ClangPosition GetExpansion(CXSourceLocation location)
    {
        void* file;
        UInt32 line;
        UInt32 column;
        UInt32 offset;
        clang.getExpansionLocation(location, &file, &line, &column, &offset);
        return new ClangPosition((nint)file, (Int32)line, (Int32)column, (Int32)offset);
    }

    public static ClangPosition GetSpelling(CXSourceLocation location)
    {
        void* file;
        UInt32 line;
        UInt32 column;
        UInt32 offset;
        clang.getSpellingLocation(location, &file, &line, &column, &offset);
        return new ClangPosition((nint)file, (Int32)line, (Int32)column, (Int32)offset);
    }

    public static string GetFileName(nint file)
    {
        return file == 0 ? string.Empty : TakeString(clang.getFileName((void*)file));
    }

    public static string GetSpelling(CXCursor cursor)
    {
        return TakeString(clang.getCursorSpelling(cursor));
    }

    public static string GetSpelling(CXType type)
    {
        return TakeString(clang.getTypeSpelling(type));
    }

    public static Int32 CountOverridden(CXCursor cursor)
    {
        CXCursor* overridden;
        UInt32 count;
        clang.getOverriddenCursors(cursor, &overridden, &count);
        if (overridden != null)
        {
            clang.disposeOverriddenCursors(overridden);
        }

        return (Int32)count;
    }

    public static bool IsInSystemHeader(CXSourceLocation location)
    {
        return clang.Location_isInSystemHeader(location) != 0;
    }

    private static string TakeString(CXString value)
    {
        var text = value.ToString();
        value.Dispose();
        return text;
    }
}

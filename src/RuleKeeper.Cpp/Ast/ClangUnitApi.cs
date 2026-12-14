using ClangSharp.Interop;

namespace RuleKeeper.Cpp.Ast;

// 컴파일 단위 하나에 대한 libclang 호출: 파싱 오류 읽기, 파일 하나를 토큰으로 나누고 토큰마다 커서 붙이기.
internal static unsafe class ClangUnitApi
{
    public static IReadOnlyList<(ClangPosition Position, string Message)> GetErrors(CXTranslationUnit unit)
    {
        var errors = new List<(ClangPosition Position, string Message)>();
        var handle = (CXTranslationUnitImpl*)unit.Handle;
        var count = clang.getNumDiagnostics(handle);
        for (UInt32 index = 0; index < count; index++)
        {
            var diagnostic = clang.getDiagnostic(handle, index);
            var severity = clang.getDiagnosticSeverity(diagnostic);
            if (severity >= CXDiagnosticSeverity.CXDiagnostic_Error)
            {
                var position = ClangApi.GetExpansion(clang.getDiagnosticLocation(diagnostic));
                var spelling = clang.getDiagnosticSpelling(diagnostic);
                errors.Add((position, spelling.ToString()));
                spelling.Dispose();
            }

            clang.disposeDiagnostic(diagnostic);
        }

        return errors;
    }

    // 파일 전체를 토큰으로 나누고 annotateTokens로 토큰마다 가장 안쪽 커서를 붙인다.
    public static IReadOnlyList<ClangToken> TokenizeFile(CXTranslationUnit unit, nint file)
    {
        var handle = (CXTranslationUnitImpl*)unit.Handle;
        UIntPtr size;
        clang.getFileContents(handle, (void*)file, &size);
        var start = clang.getLocationForOffset(handle, (void*)file, 0);
        var end = clang.getLocationForOffset(handle, (void*)file, (UInt32)size);
        CXToken* tokens;
        UInt32 count;
        clang.tokenize(handle, clang.getRange(start, end), &tokens, &count);
        if (tokens == null)
        {
            return [];
        }

        try
        {
            return ReadTokens(handle, tokens, count);
        }
        finally
        {
            clang.disposeTokens(handle, tokens, count);
        }
    }

    private static List<ClangToken> ReadTokens(CXTranslationUnitImpl* handle, CXToken* tokens, UInt32 count)
    {
        var cursors = new CXCursor[count];
        fixed (CXCursor* cursorPointer = cursors)
        {
            clang.annotateTokens(handle, tokens, count, cursorPointer);
        }

        var clangTokens = new List<ClangToken>((Int32)count);
        for (UInt32 index = 0; index < count; index++)
        {
            var spelling = clang.getTokenSpelling(handle, tokens[index]);
            var position = ClangApi.GetSpelling(clang.getTokenLocation(handle, tokens[index]));
            var kind = clang.getTokenKind(tokens[index]);
            clangTokens.Add(new ClangToken(spelling.ToString(), kind, position.Line, position.Column, cursors[index]));
            spelling.Dispose();
        }

        return clangTokens;
    }
}

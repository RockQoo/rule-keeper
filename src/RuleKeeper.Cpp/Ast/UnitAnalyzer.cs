using ClangSharp.Interop;
using RuleKeeper.Core.SourceText;

namespace RuleKeeper.Cpp.Ast;

// 컴파일 단위 하나를 훑는다. 보고할 파일(SourceScope)에 든 선언만 보고, 파일마다 그 파일을 처음 만난 단위만 본다.
// 선언 규칙은 커서를, 정수 타입·스마트 포인터 규칙은 그 파일의 토큰을 본다.
internal sealed class UnitAnalyzer
{
    private const string AliasOkMarker = "alias-ok:";

    private readonly CXTranslationUnit _unit;
    private readonly AstContext _context;
    private readonly Dictionary<nint, string?> _ownedFiles = [];
    private readonly List<CXCursor> _ancestors = [];

    public UnitAnalyzer(CXTranslationUnit unit, AstContext context)
    {
        _unit = unit;
        _context = context;
    }

    public void Run()
    {
        foreach (var child in ClangApi.GetChildren(_unit.Cursor))
        {
            Visit(child);
        }

        foreach (var (file, path) in _ownedFiles)
        {
            if (path is not null)
            {
                CheckTokens(file, path);
                _context.Collector.AddSeenFile(path);
            }
        }
    }

    private void Visit(CXCursor cursor)
    {
        var location = clang.getCursorLocation(cursor);
        if (ClangApi.IsInSystemHeader(location))
        {
            return;
        }

        var path = GetOwnedPath(ClangApi.GetExpansion(location).File);
        if (path is null)
        {
            return;
        }

        CheckCursor(cursor, path);
        _ancestors.Add(cursor);
        foreach (var child in ClangApi.GetChildren(cursor))
        {
            Visit(child);
        }

        _ancestors.RemoveAt(_ancestors.Count - 1);
    }

    private void CheckCursor(CXCursor cursor, string path)
    {
        var kind = clang.getCursorKind(cursor);
        if (CursorFacts.IsRecord(kind))
        {
            RecordRules.Check(_context, cursor, path);
        }
        else if (CursorFacts.IsFunction(kind))
        {
            FunctionRules.Check(_context, cursor, kind, path);
        }
        else if (kind is CXCursorKind.CXCursor_FieldDecl or CXCursorKind.CXCursor_VarDecl or
            CXCursorKind.CXCursor_ParmDecl)
        {
            VariableRules.Check(_context, cursor, kind, path, _ancestors);
        }
    }

    // 이 단위가 맡은 파일이면 저장소 기준 경로. 처음 보는 파일은 다른 단위가 먼저 맡지 않았을 때만 맡는다.
    private string? GetOwnedPath(nint file)
    {
        if (file == 0)
        {
            return null;
        }

        if (_ownedFiles.TryGetValue(file, out var known))
        {
            return known;
        }

        var reportPath = _context.Scope.ToReportPath(ClangApi.GetFileName(file));
        var owned = reportPath is not null && _context.IsFirstClaim(reportPath) ? reportPath : null;
        _ownedFiles[file] = owned;
        return owned;
    }

    private void CheckTokens(nint file, string path)
    {
        var tokens = ClangUnitApi.TokenizeFile(_unit, file);
        var text = File.ReadAllText(_context.Scope.ToFullPath(path));
        var sourceTokens = CFamilyLexer.Tokenize(text);
        var directiveLines = sourceTokens.Where(token => token.IsInDirective).Select(token => token.Line).ToHashSet();
        var aliasOkLines = sourceTokens
            .Where(token => token.IsComment && token.GetText(text).Contains(AliasOkMarker, StringComparison.Ordinal))
            .Select(token => token.Line)
            .ToHashSet();
        IntegerWidthRule.Check(_context, tokens, directiveLines, path);
        SmartPointerRule.Check(_context, tokens, aliasOkLines, path);
    }
}

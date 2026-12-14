using System.Collections.Concurrent;
using ClangSharp.Interop;
using RuleKeeper.Cpp.Configuration;

namespace RuleKeeper.Cpp.Ast;

// 컴파일 단위들이 함께 쓰는 것. ClaimedFiles: 파일 하나는 그 파일을 처음 만난 단위 하나만 본다
// (헤더를 include한 소스마다 같은 일을 다시 하지 않는다).
internal sealed class AstContext
{
    private readonly ConcurrentDictionary<string, Byte> _claimedFiles = new(StringComparer.OrdinalIgnoreCase);

    public AstContext(SourceScope scope, FindingFactory factory, FindingCollector collector)
    {
        Scope = scope;
        Factory = factory;
        Collector = collector;
    }

    public SourceScope Scope { get; }

    public FindingFactory Factory { get; }

    public FindingCollector Collector { get; }

    public CppSettings Settings => Factory.Settings;

    public bool IsFirstClaim(string relativePath)
    {
        return _claimedFiles.TryAdd(relativePath, 0);
    }

    public void Report(string ruleId, string path, CXCursor cursor, string message)
    {
        var position = CursorFacts.GetPosition(cursor);
        Collector.Add(Factory.Create(ruleId, path, position.Line, position.Column, message));
    }
}

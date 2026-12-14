using ClangSharp.Interop;
using RuleKeeper.Cpp.Compilation;

namespace RuleKeeper.Cpp.Ast;

// 컴파일 단위들을 libclang으로 동시에 파싱하고 rule-keeper 자작 규칙(RKCPP)을 돌린다.
// 파싱 오류(error 이상 진단)는 결과를 믿을 수 없다는 뜻이므로 실패로 모은다.
internal sealed class AstRunner
{
    private const CXTranslationUnit_Flags ParseFlags =
        CXTranslationUnit_Flags.CXTranslationUnit_KeepGoing |
        CXTranslationUnit_Flags.CXTranslationUnit_IgnoreNonErrorsFromIncludedFiles;

    private readonly AstContext _context;

    public AstRunner(AstContext context)
    {
        _context = context;
    }

    // libclang 호출은 취소할 수 없다. deadline을 넘기면 새 단위는 시작하지 않고 기다리기를 멈춘 뒤 실패로 적는다.
    // 이미 돌고 있는 네이티브 분석은 끝나는 대로 버려진다(결과는 이미 실패다).
    public async Task RunAsync(
        IReadOnlyList<CompileCommand> units,
        Int32 jobs,
        DateTimeOffset deadline,
        CancellationToken token)
    {
        using var stopSource = CancellationTokenSource.CreateLinkedTokenSource(token);
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = jobs,
            CancellationToken = stopSource.Token,
        };
        var work = Parallel.ForEachAsync(units, parallelOptions, (unit, _) =>
        {
            Analyze(unit);
            return ValueTask.CompletedTask;
        });
        var remaining = deadline - DateTimeOffset.Now;
        try
        {
            await work.WaitAsync(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero, token);
        }
        catch (TimeoutException)
        {
            await stopSource.CancelAsync();
            _ = work.ContinueWith(task => task.Exception, TaskScheduler.Default);
            _context.Collector.AddFailure("시간 상한을 넘겨 libclang 검사를 끝내지 못했다");
        }
    }

    private void Analyze(CompileCommand command)
    {
        var relative = _context.Scope.ToRelative(command.File) ?? command.File;
        using var index = CXIndex.Create(false, false);
        var arguments = command.GetArgumentsWithoutFile().ToArray();
        var error = CXTranslationUnit.TryParseFullArgv(index, command.File, arguments, [], ParseFlags, out var unit);
        if (error != CXErrorCode.CXError_Success)
        {
            _context.Collector.AddFailure($"libclang이 {relative}를 파싱하지 못했다({error})");
            return;
        }

        try
        {
            ReportParseErrors(unit);
            new UnitAnalyzer(unit, _context).Run();
        }
        finally
        {
            unit.Dispose();
        }
    }

    private void ReportParseErrors(CXTranslationUnit unit)
    {
        foreach (var (position, message) in ClangUnitApi.GetErrors(unit))
        {
            var file = ClangApi.GetFileName(position.File);
            var relative = _context.Scope.ToRelative(file) ?? file;
            _context.Collector.AddParseError($"{relative}:{position.Line}: {message}");
        }
    }
}

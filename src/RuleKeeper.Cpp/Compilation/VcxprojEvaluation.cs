using RuleKeeper.Cpp.Configuration;

namespace RuleKeeper.Cpp.Compilation;

// 프로젝트 여러 개를 동시에 평가하고, 프로젝트 순서대로(테스트 아닌 것 먼저) 소스마다 처음 나온 명령 하나만 남긴다.
internal sealed class VcxprojEvaluation
{
    private readonly string _msBuild;
    private readonly CppOptions _options;
    private readonly Int32 _jobs;
    private readonly DateTimeOffset _deadline;

    public VcxprojEvaluation(string msBuild, CppOptions options, Int32 jobs, DateTimeOffset deadline)
    {
        _msBuild = msBuild;
        _options = options;
        _jobs = jobs;
        _deadline = deadline;
    }

    public async Task<DatabaseResult> RunAsync(IReadOnlyList<string> projects, CancellationToken token)
    {
        var results = new (IReadOnlyList<VcxprojSource> Sources, string? Failure)[projects.Count];
        var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = _jobs, CancellationToken = token };
        await Parallel.ForAsync(0, projects.Count, parallelOptions, async (index, cancellation) =>
        {
            var timeout = _deadline - DateTimeOffset.Now;
            results[index] = await VcxprojEvaluator.EvaluateAsync(
                _msBuild,
                projects[index],
                _options.Configuration,
                _options.Platform,
                timeout,
                cancellation);
        });

        var failure = results.Select(result => result.Failure).FirstOrDefault(text => text is not null);
        return failure is null ? Merge(results.SelectMany(result => result.Sources)) : DatabaseResult.Failed(failure);
    }

    private static DatabaseResult Merge(IEnumerable<VcxprojSource> sources)
    {
        var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var commands = new List<CompileCommand>();
        var precompiledHeaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var source in sources)
        {
            if (source.PrecompiledHeader.Length > 0)
            {
                precompiledHeaders.Add(Path.GetFileName(source.PrecompiledHeader));
            }

            if (seenFiles.Add(source.Command.File))
            {
                commands.Add(source.Command);
            }
        }

        return new DatabaseResult(commands, [.. precompiledHeaders.Order(StringComparer.OrdinalIgnoreCase)], null);
    }
}

// 컴파일 명령 목록과, 그 명령들이 미리 컴파일된 헤더로 쓰는 헤더 이름(vcxproj에서만 안다).
internal sealed record DatabaseResult(
    IReadOnlyList<CompileCommand> Commands,
    IReadOnlyList<string> PrecompiledHeaders,
    string? Failure)
{
    public static DatabaseResult Failed(string failure)
    {
        return new DatabaseResult([], [], failure);
    }
}

using RuleKeeper.Core.Processes;
using RuleKeeper.Cpp.Compilation;

namespace RuleKeeper.Cpp.Tidy;

// 컴파일 단위마다 clang-tidy를 한 번씩, 여러 개를 동시에 돌린다. 헤더 진단은 보고할 파일(SourceScope)에 든 것만 남긴다.
// 같은 헤더를 여러 소스가 include하면 같은 진단이 여러 번 오는데, 같은 위반은 core가 하나로 줄인다.
internal sealed class TidyRunner
{
    private const string PathSeparatorPattern = @"[\\/]";
    private const string RegexSpecialCharacters = @".^$|()[]{}*+?";

    private readonly string _clangTidy;
    private readonly string _workFolder;
    private readonly string _configFile;
    private readonly SourceScope _scope;
    private readonly FindingFactory _factory;
    private readonly FindingCollector _collector;

    public TidyRunner(
        string clangTidy,
        string workFolder,
        string configFile,
        SourceScope scope,
        FindingFactory factory,
        FindingCollector collector)
    {
        _clangTidy = clangTidy;
        _workFolder = workFolder;
        _configFile = configFile;
        _scope = scope;
        _factory = factory;
        _collector = collector;
    }

    // 설정이 실제로 켜는 검사 이름("clang-tidy --list-checks"). Checks의 와일드카드와 차례를 clang-tidy가 직접 푼다.
    // 실행하지 못하면 null이다.
    public static async Task<IReadOnlyList<string>?> ListEnabledChecksAsync(
        string clangTidy,
        string configFile,
        string workFolder,
        DateTimeOffset deadline,
        CancellationToken token)
    {
        string[] arguments = ["--list-checks", "--config-file=" + configFile];
        var timeout = deadline - DateTimeOffset.Now;
        var result = await ProcessRunner.RunAsync(clangTidy, arguments, workFolder, timeout, token);
        if (!result.IsStarted || result.IsTimedOut || result.ExitCode != 0)
        {
            return null;
        }

        return [.. result.Output.Split('\n')
            .Where(line => line.StartsWith(' ') || line.StartsWith('\t'))
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)];
    }

    public async Task RunAsync(
        IReadOnlyList<CompileCommand> units,
        Int32 jobs,
        DateTimeOffset deadline,
        CancellationToken token)
    {
        var headerFilter = CreateHeaderFilter(units);
        var parallelOptions = new ParallelOptions { MaxDegreeOfParallelism = jobs, CancellationToken = token };
        await Parallel.ForEachAsync(units, parallelOptions, async (unit, cancellation) =>
        {
            string[] arguments =
            [
                "-p", _workFolder, "--quiet", "--config-file=" + _configFile, "--header-filter=" + headerFilter,
                unit.File,
            ];
            var timeout = deadline - DateTimeOffset.Now;
            var result = await ProcessRunner.RunAsync(_clangTidy, arguments, unit.Directory, timeout, cancellation);
            Collect(unit, result);
        });
    }

    // 바뀐 파일만 볼 때는 그 파일들만, 저장소 전체를 볼 때는 저장소 안 헤더를 모두 고른다.
    private string CreateHeaderFilter(IReadOnlyList<CompileCommand> units)
    {
        if (!_scope.IsChangedOnly)
        {
            return "^" + EscapePath(_scope.RepoRoot) + PathSeparatorPattern;
        }

        var files = units.Select(unit => EscapePath(unit.File));
        return "^(" + string.Join('|', files) + ")$";
    }

    // clang-tidy 정규식(POSIX 확장)으로 경로 하나를 그대로 맞춘다. 경로 구분자는 '\'와 '/' 둘 다 받는다.
    private static string EscapePath(string path)
    {
        var builder = new System.Text.StringBuilder();
        foreach (var character in path)
        {
            if (character is '\\' or '/')
            {
                builder.Append(PathSeparatorPattern);
                continue;
            }

            if (RegexSpecialCharacters.Contains(character))
            {
                builder.Append('\\');
            }

            builder.Append(character);
        }

        return builder.ToString();
    }

    internal void Collect(CompileCommand unit, ProcessResult result)
    {
        var relativeUnit = _scope.ToRelative(unit.File) ?? unit.File;
        if (result.IsTimedOut || !result.IsStarted)
        {
            _collector.AddFailure($"clang-tidy를 끝내지 못했다({relativeUnit}): {result.Summarize(maxLines: 2)}");
            return;
        }

        var toolErrors = TidyOutputParser.FindToolErrors(result.Error);
        foreach (var toolError in toolErrors)
        {
            _collector.AddFailure($"clang-tidy 오류({relativeUnit}): {toolError}");
        }

        var diagnostics = TidyOutputParser.ParseDiagnostics(result.Output);
        foreach (var diagnostic in diagnostics)
        {
            AddDiagnostic(diagnostic);
        }

        // 컴파일 오류가 있으면 clang-tidy는 0이 아닌 값으로 끝난다(파싱 오류로 이미 모였다). 그런 표시 없이 0이 아니면
        // 충돌 같은 비정상 종료라서 결과를 믿을 수 없다.
        var isExplained = toolErrors.Count > 0 || diagnostics.Any(diagnostic => diagnostic.IsParseError);
        if (result.ExitCode != 0 && !isExplained)
        {
            _collector.AddFailure(
                $"clang-tidy가 비정상 종료했다({relativeUnit}, 종료 코드 {result.ExitCode}): {result.Summarize(maxLines: 2)}");
        }
    }

    private void AddDiagnostic(TidyDiagnostic diagnostic)
    {
        var relative = _scope.ToRelative(diagnostic.File) ?? diagnostic.File;
        if (diagnostic.IsParseError)
        {
            _collector.AddParseError($"{relative}:{diagnostic.Line}: {diagnostic.Message}");
            return;
        }

        var path = _scope.ToReportPath(diagnostic.File);
        var isSkippedInTests = path is not null &&
            _scope.IsTestPath(path) &&
            _factory.Settings.SkipInTests.Contains(diagnostic.Check, StringComparer.Ordinal);
        if (path is null || isSkippedInTests)
        {
            return;
        }

        var message = _scope.RemoveRepoRoot(diagnostic.Message);
        var violation = _factory.CreateTidy(diagnostic.Check, path, diagnostic.Line, diagnostic.Column, message);
        _collector.Add(violation);
    }
}

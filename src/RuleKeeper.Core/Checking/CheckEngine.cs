using System.Diagnostics;
using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Checking;

// 검사 한 번: 설정 읽기 → 켠 언어의 검사기 실행 → 제외 경로 빼기 → baseline·바뀐 파일로 막을 위반 고르기 → 종료 코드.
public sealed class CheckEngine
{
    private readonly IReadOnlyList<ILanguageChecker> _checkers;
    private readonly string _toolRoot;

    public CheckEngine(IReadOnlyList<ILanguageChecker> checkers, string toolRoot)
    {
        _checkers = checkers;
        _toolRoot = toolRoot;
    }

    public IReadOnlyList<string> KnownLanguages => [.. _checkers.Select(checker => checker.Language)];

    public IReadOnlyList<ILanguageChecker> Checkers => _checkers;

    public async Task<CheckRun> RunAsync(CheckOptions options, CancellationToken token)
    {
        var stopwatch = Stopwatch.StartNew();
        var report = new CheckReport
        {
            Version = ToolInfo.Version,
            RepoRoot = options.RepoRoot,
            StartedAt = DateTimeOffset.Now,
            IsChangedOnly = options.ChangedFiles is not null,
            ChangedFiles = options.ChangedFiles?.Order(StringComparer.Ordinal).ToList() ?? [],
        };
        var violations = new List<Violation>();
        var config = LoadConfig(options.RepoRoot, report);
        var baseline = options.IsBaselineIgnored ? null : LoadBaseline(options.RepoRoot, report);
        if (config is not null)
        {
            var foundViolations = await RunLanguagesAsync(config, options, report, token);
            violations = [.. foundViolations.DistinctBy(ReportClassifier.Key)];
        }

        ReportClassifier.Classify(report, violations, baseline, options);
        report.ElapsedMilliseconds = stopwatch.ElapsedMilliseconds;
        return new CheckRun(report, violations);
    }

    private RuleKeeperConfig? LoadConfig(string repoRoot, CheckReport report)
    {
        try
        {
            return RuleKeeperConfig.Load(repoRoot, KnownLanguages);
        }
        catch (ConfigException exception)
        {
            report.Failures.Add(exception.Message);
            return null;
        }
    }

    private static BaselineFile? LoadBaseline(string repoRoot, CheckReport report)
    {
        try
        {
            return BaselineFile.Load(repoRoot);
        }
        catch (InvalidDataException exception)
        {
            report.Failures.Add(exception.Message);
            return null;
        }
    }

    private async Task<List<Violation>> RunLanguagesAsync(
        RuleKeeperConfig config,
        CheckOptions options,
        CheckReport report,
        CancellationToken token)
    {
        var violations = new List<Violation>();
        if (config.Languages.Count == 0)
        {
            report.Failures.Add($"{RuleKeeperConfig.FileName}에 켠 언어가 없다(언어 구역이나 languages를 적는다)");
        }

        foreach (var language in config.Languages)
        {
            var checker = _checkers.First(item => item.Language == language);
            var (languageReport, foundViolations) = await RunCheckerAsync(checker, config, options, token);
            report.Languages.Add(languageReport);
            violations.AddRange(foundViolations);
        }

        return violations;
    }

    private async Task<(LanguageReport Report, IReadOnlyList<Violation> Violations)> RunCheckerAsync(
        ILanguageChecker checker,
        RuleKeeperConfig config,
        CheckOptions options,
        CancellationToken token)
    {
        var changedFiles = options.ChangedFiles?
            .Where(file => ChangeFilter.HasExtension(file, checker.FileExtensions))
            .ToHashSet(StringComparer.Ordinal);
        if (changedFiles is { Count: 0 })
        {
            return (new LanguageReport(checker.Language, "skipped", true, 0, [], [], ["바뀐 파일이 없어 건너뛰었다"]), []);
        }

        var stopwatch = Stopwatch.StartNew();
        var result = await RunSafelyAsync(checker, CreateRequest(checker, config, options, changedFiles), token);
        var excludes = CreateExcludes(config, checker);
        var keptViolations = result.Violations.Where(violation => IsReported(violation, excludes)).ToList();
        var status = result.IsCompleted && result.Failures.Count == 0 ? "completed" : "failed";
        var languageReport = new LanguageReport(
            checker.Language,
            status,
            result.IsCompleted,
            stopwatch.ElapsedMilliseconds,
            result.AnalyzedUnits,
            result.Failures,
            result.Notices);
        return (languageReport, keptViolations);
    }

    private static List<GlobPattern> CreateExcludes(RuleKeeperConfig config, ILanguageChecker checker)
    {
        return [.. config.Excludes.Concat(checker.DefaultExcludes).Select(pattern => new GlobPattern(pattern))];
    }

    private CheckerRequest CreateRequest(
        ILanguageChecker checker,
        RuleKeeperConfig config,
        CheckOptions options,
        IReadOnlySet<string>? changedFiles)
    {
        return new CheckerRequest
        {
            RepoRoot = options.RepoRoot,
            ToolRoot = _toolRoot,
            Section = config.GetSection(checker.Language),
            ChangedFiles = changedFiles,
            Excludes = [.. config.Excludes, .. checker.DefaultExcludes],
            Deadline = DateTimeOffset.Now + config.Timeout,
            Log = options.Log,
        };
    }

    private static async Task<CheckerResult> RunSafelyAsync(
        ILanguageChecker checker,
        CheckerRequest request,
        CancellationToken token)
    {
        try
        {
            return await checker.CheckAsync(request, token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return CheckerResult.Failed(checker.Language, $"{checker.Language} 검사기 오류: {exception.Message}");
        }
    }

    private static bool IsReported(Violation violation, IReadOnlyList<GlobPattern> excludes)
    {
        var path = violation.Path;
        var isOutsideRepo = path.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(path);
        var isReportFolder = path.StartsWith(ToolInfo.ReportFolder + "/", StringComparison.Ordinal);
        return !isOutsideRepo && !isReportFolder && !GlobPattern.IsAnyMatch(excludes, path);
    }
}

public sealed record CheckRun(CheckReport Report, IReadOnlyList<Violation> Violations);

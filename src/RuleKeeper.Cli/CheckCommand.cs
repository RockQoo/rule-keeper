using System.Globalization;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Git;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Cli;

internal sealed class CheckCommand
{
    private const Int32 MaxPrinted = 50;

    private readonly CheckEngine _engine;
    private readonly TextWriter _output;

    public CheckCommand(CheckEngine engine, TextWriter output)
    {
        _engine = engine;
        _output = output;
    }

    public async Task<Int32> RunAsync(string repoRoot, bool isChangedOnly, CancellationToken token)
    {
        if (!RuleKeeperConfig.Exists(repoRoot))
        {
            await _output.WriteLineAsync($"{RuleKeeperConfig.FileName}이 없어 검사하지 않는다: {repoRoot}");
            return ExitCodes.Failed;
        }

        using var repoLock = await RepoLock.AcquireAsync(repoRoot, CliApplication.s_lockWait, token);
        if (repoLock is null)
        {
            await _output.WriteLineAsync(RepoLock.BusyMessage(repoRoot));
            return ExitCodes.Failed;
        }

        var options = await CreateOptionsAsync(repoRoot, isChangedOnly, token);
        var run = await _engine.RunAsync(options, token);
        var reportPath = ReportWriter.Write(run.Report);
        await PrintSummaryAsync(run.Report, reportPath);
        return run.Report.ExitCode;
    }

    // 바뀐 파일만 볼 때는 바뀐 설정 파일도 읽어 규칙을 끈 설정 변경을 보고서에 적는다.
    private async Task<CheckOptions> CreateOptionsAsync(string repoRoot, bool isChangedOnly, CancellationToken token)
    {
        if (!isChangedOnly)
        {
            return new CheckOptions { RepoRoot = repoRoot, Log = _output };
        }

        var extensions = _engine.Checkers.SelectMany(checker => checker.FileExtensions).ToList();
        var changes = await ChangeDetector.DetectAsync(repoRoot, null, extensions, token);
        var configChanges = await ConfigDisableFinder.ReadChangesAsync(
            repoRoot, _engine.ToolRoot, changes, _engine.Checkers, token);
        return new CheckOptions
        {
            RepoRoot = repoRoot,
            ChangedFiles = changes.Files.ToHashSet(StringComparer.Ordinal),
            ConfigChanges = configChanges,
            Log = _output,
        };
    }

    private async Task PrintSummaryAsync(CheckReport report, string reportPath)
    {
        var blockingViolations = report.BlockingViolations.ToList();
        foreach (var violation in blockingViolations.Take(MaxPrinted))
        {
            var severity = violation.Severity.ToString().ToLowerInvariant();
            await _output.WriteLineAsync($"{violation.Location}: {severity} {violation.RuleId}: {violation.Message}");
        }

        var failures = report.Failures.Concat(report.Languages.SelectMany(language => language.Failures));
        foreach (var failure in failures)
        {
            await _output.WriteLineAsync($"실행하지 못함: {failure}");
        }

        var summary = string.Format(
            CultureInfo.InvariantCulture,
            "rule-keeper: {0}, 막는 위반 {1}건, 전체 {2}건, 이유를 적고 끈 곳 {5}곳(새로 {6}곳), {3} ms. 보고서: {4}",
            report.Status,
            blockingViolations.Count,
            report.Violations.Count,
            report.ElapsedMilliseconds,
            reportPath,
            report.Suppressions.Count,
            report.NewSuppressions.Count());
        await _output.WriteLineAsync(summary);
    }
}

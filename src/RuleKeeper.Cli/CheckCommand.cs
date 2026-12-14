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

        IReadOnlySet<string>? changedFiles = null;
        if (isChangedOnly)
        {
            var extensions = _engine.Checkers.SelectMany(checker => checker.FileExtensions).ToList();
            var changes = await ChangeDetector.DetectAsync(repoRoot, null, extensions, token);
            changedFiles = changes.Files.ToHashSet(StringComparer.Ordinal);
        }

        var options = new CheckOptions { RepoRoot = repoRoot, ChangedFiles = changedFiles, Log = _output };
        var run = await _engine.RunAsync(options, token);
        var reportPath = ReportWriter.Write(run.Report);
        await PrintSummaryAsync(run.Report, reportPath);
        return run.Report.ExitCode;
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
            "rule-keeper: {0}, 막는 위반 {1}건, 전체 {2}건, {3} ms. 보고서: {4}",
            report.Status,
            blockingViolations.Count,
            report.Violations.Count,
            report.ElapsedMilliseconds,
            reportPath);
        await _output.WriteLineAsync(summary);
    }
}

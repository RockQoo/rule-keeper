using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Cli;

// 저장소 전체를 baseline 없이 검사하고, 막는 기준(warning 이상)의 위반을 rule-keeper-baseline.json에 적는다.
// 검사가 끝까지 돌지 않았으면 baseline을 쓰지 않는다(빠진 위반이 기존 위반으로 묻히지 않게).
internal sealed class BaselineCommand
{
    private readonly CheckEngine _engine;
    private readonly TextWriter _output;

    public BaselineCommand(CheckEngine engine, TextWriter output)
    {
        _engine = engine;
        _output = output;
    }

    public async Task<Int32> RunAsync(string repoRoot, CancellationToken token)
    {
        if (!RuleKeeperConfig.Exists(repoRoot))
        {
            await _output.WriteLineAsync($"{RuleKeeperConfig.FileName}이 없다: {repoRoot}");
            return ExitCodes.Failed;
        }

        using var repoLock = await RepoLock.AcquireAsync(repoRoot, CliApplication.s_lockWait, token);
        if (repoLock is null)
        {
            await _output.WriteLineAsync(RepoLock.BusyMessage(repoRoot));
            return ExitCodes.Failed;
        }

        return await WriteBaselineAsync(repoRoot, token);
    }

    private async Task<Int32> WriteBaselineAsync(string repoRoot, CancellationToken token)
    {
        var options = new CheckOptions { RepoRoot = repoRoot, IsBaselineIgnored = true, Log = _output };
        var run = await _engine.RunAsync(options, token);
        var reportPath = ReportWriter.Write(run.Report);
        if (run.Report.ExitCode == ExitCodes.Failed)
        {
            await _output.WriteLineAsync($"검사가 끝까지 돌지 않아 baseline을 쓰지 않았다. 보고서: {reportPath}");
            return ExitCodes.Failed;
        }

        var recordedViolations = run.Violations.Where(violation => violation.Severity >= Severity.Warning).ToList();

        // 이유를 적고 끈 곳도 기존 것으로 적어 둔다. 그래야 새로 끈 곳만 사람에게 알린다.
        var suppressions = run.Suppressions.Select(suppression => suppression.ToFingerprintViolation()).ToList();
        var baseline = BaselineMatcher.Create([.. recordedViolations, .. suppressions], new SourceLineReader(repoRoot));
        baseline.Save(repoRoot);
        await _output.WriteLineAsync(
            $"baseline에 위반 {recordedViolations.Count}건, 이유를 적고 끈 곳 {suppressions.Count}곳" +
            $"(지문 {baseline.Entries.Count}개)을 적었다: {BaselineFile.GetPath(repoRoot)}");
        return ExitCodes.Passed;
    }
}

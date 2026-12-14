using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Git;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Hooks;

// 전역 Stop 훅. 어느 세션에서나 불리므로 할 일이 없으면 곧바로 통과한다.
// 막는 것은 에이전트가 고칠 수 있는 위반뿐이고, 고칠 수 없는 문제(도구 없음, 빌드 실패, 시간 초과)는 사람에게만 알린다.
// 같은 세션에서 연속 MaxConsecutiveBlocks번 막은 뒤에는 더 막지 않고 남은 위반을 사람에게 알린다.
public sealed class HookRunner
{
    public const Int32 MaxConsecutiveBlocks = 3;
    public const string DisableVariable = "RULE_KEEPER_DISABLE";
    public const string ProjectDirectoryVariable = "CLAUDE_PROJECT_DIR";

    // 같은 저장소의 다른 검사가 끝나기를 기다리는 시간. 넘기면 막지 않고 알린다(Stop 훅 시간 상한 안에 끝나게).
    private static readonly TimeSpan s_lockWait = TimeSpan.FromSeconds(60);

    private readonly CheckEngine _engine;
    private readonly string _toolRoot;
    private readonly Func<string, string?> _getEnvironment;
    private readonly string _currentDirectory;

    public HookRunner(
        CheckEngine engine,
        string toolRoot,
        Func<string, string?> getEnvironment,
        string currentDirectory)
    {
        _engine = engine;
        _toolRoot = toolRoot;
        _getEnvironment = getEnvironment;
        _currentDirectory = currentDirectory;
    }

    public async Task<HookResponse> RunAsync(string input, CancellationToken token)
    {
        if (_getEnvironment(DisableVariable) == "1")
        {
            return HookResponse.Allow;
        }

        var payload = HookPayload.Parse(input);
        if (payload is null)
        {
            return new HookResponse(null, "rule-keeper: 훅 입력이 JSON이 아니어서 검사하지 않았다.");
        }

        if (payload.EventName is not null and not ("Stop" or "SubagentStop"))
        {
            return HookResponse.Allow;
        }

        var directory = payload.Cwd ?? _getEnvironment(ProjectDirectoryVariable) ?? _currentDirectory;
        var outcomes = new List<HookResponse>();
        foreach (var repoRoot in TargetRepoFinder.Find(directory))
        {
            outcomes.Add(await RunRepoAsync(repoRoot, payload, token));
        }

        return Combine(outcomes);
    }

    private async Task<HookResponse> RunRepoAsync(string repoRoot, HookPayload payload, CancellationToken token)
    {
        try
        {
            using var repoLock = await RepoLock.AcquireAsync(repoRoot, s_lockWait, token);
            if (repoLock is null)
            {
                return new HookResponse(null, $"rule-keeper: {RepoLock.BusyMessage(repoRoot)}(막지 않는다)");
            }

            var target = new HookTarget(repoRoot, HookState.Load(repoRoot), payload.SessionId);
            if (!payload.IsStopHookActive)
            {
                target.State.SetBlocks(target.SessionId, 0);
            }

            return await CheckRepoAsync(target, token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new HookResponse(null, $"rule-keeper: {repoRoot} 훅 오류로 확인하지 못했다: {exception.Message}");
        }
    }

    private async Task<HookResponse> CheckRepoAsync(HookTarget target, CancellationToken token)
    {
        var extensions = _engine.Checkers.SelectMany(checker => checker.FileExtensions).ToList();
        var changes = await ChangeDetector.DetectAsync(target.RepoRoot, target.State.CheckedHead, extensions, token);
        if (changes.Files.Count == 0)
        {
            MarkPassed(target, changes.Head, target.State.PassedFingerprint);
            return HookResponse.Allow;
        }

        var inputFiles = await ListInputFilesAsync(target.RepoRoot, token);
        var fingerprint = StateFingerprint.Compute(target.RepoRoot, _toolRoot, changes, inputFiles);
        if (fingerprint == target.State.PassedFingerprint)
        {
            MarkPassed(target, changes.Head, fingerprint);
            return HookResponse.Allow;
        }

        var changedFiles = changes.Files.ToHashSet(StringComparer.Ordinal);
        var options = new CheckOptions { RepoRoot = target.RepoRoot, ChangedFiles = changedFiles };
        var run = await _engine.RunAsync(options, token);
        var reportPath = ReportWriter.Write(run.Report);
        return Decide(target, run.Report, changes.Head, fingerprint, reportPath);
    }

    private async Task<IReadOnlyList<string>> ListInputFilesAsync(string repoRoot, CancellationToken token)
    {
        var patterns = _engine.Checkers
            .SelectMany(checker => checker.InputFilePatterns)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return patterns.Count == 0 ? [] : await GitClient.ListFilesAsync(repoRoot, patterns, token);
    }

    private static HookResponse Decide(
        HookTarget target,
        CheckReport report,
        string? head,
        string fingerprint,
        string reportPath)
    {
        var failure = report.ExitCode == ExitCodes.Failed ? HookMessages.Failure(report, reportPath) : null;
        if (!report.BlockingViolations.Any())
        {
            if (report.ExitCode == ExitCodes.Passed)
            {
                MarkPassed(target, head, fingerprint);
                return HookResponse.Allow;
            }

            target.State.Save(target.RepoRoot);
            return new HookResponse(null, failure);
        }

        return BlockOrRelease(target, report, reportPath, failure);
    }

    // 막는 위반이 남았을 때: 이 세션에서 연속 MaxConsecutiveBlocks번 막았으면 풀어 주며 사람에게 알리고, 아니면 막는다.
    private static HookResponse BlockOrRelease(
        HookTarget target,
        CheckReport report,
        string reportPath,
        string? failure)
    {
        var blocks = target.State.GetBlocks(target.SessionId);
        if (blocks >= MaxConsecutiveBlocks)
        {
            target.State.SetBlocks(target.SessionId, 0);
            target.State.Save(target.RepoRoot);
            var release = HookMessages.Release(report, MaxConsecutiveBlocks, reportPath);
            return new HookResponse(null, JoinMessages(release, failure));
        }

        target.State.SetBlocks(target.SessionId, blocks + 1);
        target.State.Save(target.RepoRoot);
        var block = HookMessages.Block(report, blocks + 1, MaxConsecutiveBlocks, reportPath);
        return new HookResponse(block, failure);
    }

    private static void MarkPassed(HookTarget target, string? head, string? fingerprint)
    {
        target.State.SetBlocks(target.SessionId, 0);
        target.State.CheckedHead = head;
        target.State.PassedFingerprint = fingerprint;
        target.State.Save(target.RepoRoot);
    }

    private static HookResponse Combine(IReadOnlyList<HookResponse> outcomes)
    {
        var reasons = outcomes.Select(outcome => outcome.BlockReason).ToList();
        var messages = outcomes.Select(outcome => outcome.SystemMessage).ToList();
        return new HookResponse(JoinMessages([.. reasons]), JoinMessages([.. messages]));
    }

    private static string? JoinMessages(params string?[] parts)
    {
        var presentParts = parts.Where(part => !string.IsNullOrEmpty(part)).ToList();
        return presentParts.Count == 0 ? null : string.Join("\n\n", presentParts);
    }

    private sealed record HookTarget(string RepoRoot, HookState State, string? SessionId);
}

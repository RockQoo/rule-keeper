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
        var targets = TargetRepoFinder.Find(directory);
        var outcomes = new List<HookResponse>();
        foreach (var repoRoot in targets.Repos)
        {
            outcomes.Add(await RunRepoAsync(repoRoot, payload, token));
        }

        outcomes.AddRange(targets.ConfigMissingRepos.Select(NotifyMissingConfig));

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
            if (target.State.HasNotifiedMissingConfig)
            {
                target.State.HasNotifiedMissingConfig = false;
                target.State.Save(repoRoot);
            }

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

    // 훅 상태는 남았는데 rule-keeper.json이 없어진 저장소: 검사하지 않고 막지도 않는다. 사람에게 한 번만 알린다.
    private static HookResponse NotifyMissingConfig(string repoRoot)
    {
        try
        {
            var state = HookState.Load(repoRoot);
            if (state.HasNotifiedMissingConfig)
            {
                return HookResponse.Allow;
            }

            state.HasNotifiedMissingConfig = true;
            state.Save(repoRoot);
            return new HookResponse(null, HookMessages.MissingConfig(repoRoot));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return new HookResponse(null, $"rule-keeper: {repoRoot} 훅 상태를 읽지 못했다: {exception.Message}");
        }
    }

    private async Task<HookResponse> CheckRepoAsync(HookTarget target, CancellationToken token)
    {
        var extensions = _engine.Checkers.SelectMany(checker => checker.FileExtensions).ToList();
        var changes = await ChangeDetector.DetectAsync(target.RepoRoot, target.State.CheckedHead, extensions, token);
        var configChanges = await ConfigDisableFinder.ReadChangesAsync(
            target.RepoRoot, _toolRoot, changes, _engine.Checkers, token);
        if (changes.Files.Count == 0)
        {
            return PassWithoutCodeChanges(target, changes, configChanges);
        }

        var inputFiles = await ListInputFilesAsync(target.RepoRoot, token);
        var fingerprint = StateFingerprint.Compute(target.RepoRoot, _toolRoot, changes, inputFiles);
        if (fingerprint == target.State.PassedFingerprint)
        {
            MarkPassed(target, changes.Head, fingerprint);
            return HookResponse.Allow;
        }

        var options = new CheckOptions
        {
            RepoRoot = target.RepoRoot,
            ChangedFiles = changes.Files.ToHashSet(StringComparer.Ordinal),
            ConfigChanges = configChanges,
        };
        var run = await _engine.RunAsync(options, token);
        var reportPath = ReportWriter.Write(run.Report);
        return Decide(target, run.Report, changes.Head, fingerprint, reportPath);
    }

    // 바뀐 코드가 없으면 검사하지 않고 통과한다. 설정으로 규칙을 끈 변경만 있으면 사람에게 한 번 알린다.
    private HookResponse PassWithoutCodeChanges(
        HookTarget target,
        ChangeSet changes,
        IReadOnlyList<ConfigFileChange> configChanges)
    {
        var notice = TakeConfigNotice(target, ConfigDisableFinder.Find(_engine.Checkers, configChanges));
        MarkPassed(target, changes.Head, target.State.PassedFingerprint);
        return new HookResponse(null, notice);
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
        if (report.BlockingViolations.Any())
        {
            return BlockOrRelease(target, report, reportPath, failure);
        }

        // 막지 않을 때만 끄기를 알린다. 막힌 동안의 끄기는 고친 뒤 통과할 때(또는 풀어 줄 때) 한 번 알린다.
        var notice = CreateNotice(target, report);
        if (report.ExitCode == ExitCodes.Passed)
        {
            MarkPassed(target, head, fingerprint);
            return new HookResponse(null, notice);
        }

        target.State.Save(target.RepoRoot);
        return new HookResponse(null, JoinMessages(notice, failure));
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
            var notice = CreateNotice(target, report);
            target.State.Save(target.RepoRoot);
            return new HookResponse(null, JoinMessages(release, notice, failure));
        }

        target.State.SetBlocks(target.SessionId, blocks + 1);
        target.State.Save(target.RepoRoot);
        var block = HookMessages.Block(report, blocks + 1, MaxConsecutiveBlocks, reportPath);
        return new HookResponse(block, failure);
    }

    private static string? CreateNotice(HookTarget target, CheckReport report)
    {
        var fingerprint = ComputeListFingerprint(report.ConfigDisables);
        var isNotified = fingerprint is not null && fingerprint == target.State.NotifiedConfigDisables;
        target.State.NotifiedConfigDisables = fingerprint ?? target.State.NotifiedConfigDisables;
        var configDisables = isNotified ? [] : report.ConfigDisables.ToList();
        var newSuppressions = report.NewSuppressions.ToList();
        var unnotifiedSuppressions = FindUnnotified(newSuppressions, target.State.NotifiedSuppressions);
        target.State.NotifiedSuppressions = [.. newSuppressions.Select(GetNoticeKey)];
        return HookMessages.Notice(report.RepoRoot, unnotifiedSuppressions, configDisables);
    }

    // 열쇠마다 이미 알린 개수를 세어, 지금 그보다 많으면 늘어난 만큼(뒤쪽 것)만 알린다.
    // 줄만 밀린 끈 곳은 다시 알리지 않고, 같은 규칙·같은 이유로 하나 더 끈 곳은 알린다.
    private static List<ReportedSuppression> FindUnnotified(
        IReadOnlyList<ReportedSuppression> newSuppressions,
        IReadOnlyList<string> notifiedKeys)
    {
        var remainingCounts = notifiedKeys
            .GroupBy(key => key, StringComparer.Ordinal)
            .ToDictionary(keys => keys.Key, keys => keys.Count(), StringComparer.Ordinal);
        var unnotifiedSuppressions = new List<ReportedSuppression>();
        foreach (var suppression in newSuppressions)
        {
            var key = GetNoticeKey(suppression);
            if (remainingCounts.TryGetValue(key, out var count) && count > 0)
            {
                remainingCounts[key] = count - 1;
                continue;
            }

            unnotifiedSuppressions.Add(suppression);
        }

        return unnotifiedSuppressions;
    }

    private static string GetNoticeKey(ReportedSuppression suppression)
    {
        var ruleIds = string.Join(',', suppression.RuleIds);
        return string.Join('\n', suppression.Path, suppression.Form, ruleIds, suppression.Reason);
    }

    // 코드는 그대로이고 설정만 바뀐 경우: 같은 목록을 이미 알렸으면 다시 알리지 않는다.
    private static string? TakeConfigNotice(HookTarget target, IReadOnlyList<string> configDisables)
    {
        var fingerprint = ComputeListFingerprint(configDisables);
        if (fingerprint is null || fingerprint == target.State.NotifiedConfigDisables)
        {
            return null;
        }

        target.State.NotifiedConfigDisables = fingerprint;
        return HookMessages.Notice(target.RepoRoot, [], configDisables);
    }

    private static string? ComputeListFingerprint(IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            return null;
        }

        var bytes = System.Text.Encoding.UTF8.GetBytes(string.Join('\n', lines));
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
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

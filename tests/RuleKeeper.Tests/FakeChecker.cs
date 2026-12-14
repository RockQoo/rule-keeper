using RuleKeeper.Core.Checking;

namespace RuleKeeper.Tests;

// 훅·엔진 테스트용 검사기. ".fake" 파일에서 "BAD"가 든 줄마다 위반 하나를 낸다.
internal sealed class FakeChecker : ILanguageChecker
{
    public const string LanguageName = "fake";
    public const string RuleId = "FAKE001";
    public const string BadMarker = "BAD";

    // "OFF: 이유"는 이유를 적고 끈 곳, 이유 없는 "OFF:"는 위반 NoReasonRuleId다.
    public const string OffMarker = "OFF:";
    public const string NoReasonRuleId = "FAKE002";

    private Int32 _callCount;
    private Int32 _runningCount;
    private Int32 _maxRunningCount;

    public string Language => LanguageName;

    public IReadOnlyList<string> FileExtensions { get; } = [".fake"];

    public IReadOnlyList<string> DefaultExcludes { get; } = ["**/gen/**"];

    public IReadOnlyList<string> InputFilePatterns { get; } = ["*.editorconfig"];

    public Int32 CallCount => _callCount;

    // 동시에 돈 검사 수의 최댓값.
    public Int32 MaxRunningCount => _maxRunningCount;

    public string? FailureMessage { get; set; }

    // 실패와 함께 찾은 위반도 돌려준다(일부만 돈 검사).
    public bool IsReturningViolationsOnFailure { get; set; }

    public TimeSpan Delay { get; set; }

    public Severity Severity { get; set; } = Severity.Warning;

    // 같은 파일을 두 프로젝트가 컴파일한 것처럼 위반을 두 번씩 낸다.
    public bool IsDuplicating { get; set; }

    public async Task<CheckerResult> CheckAsync(CheckerRequest request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _callCount);
        var running = Interlocked.Increment(ref _runningCount);
        InterlockedMax(ref _maxRunningCount, running);
        try
        {
            if (Delay > TimeSpan.Zero)
            {
                await Task.Delay(Delay, cancellationToken);
            }

            var result = CreateResult(FindViolations(request.RepoRoot));
            return new CheckerResult
            {
                Language = result.Language,
                IsCompleted = result.IsCompleted,
                Violations = result.Violations,
                Failures = result.Failures,
                Suppressions = FindSuppressions(request.RepoRoot),
            };
        }
        finally
        {
            Interlocked.Decrement(ref _runningCount);
        }
    }

    public Task<IReadOnlyList<DoctorItem>> DiagnoseAsync(DoctorRequest request, CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyList<DoctorItem>>([]);
    }

    private CheckerResult CreateResult(List<Violation> violations)
    {
        var reportedViolations = IsDuplicating ? [.. violations, .. violations] : violations;
        if (FailureMessage is null)
        {
            return new CheckerResult { Language = LanguageName, IsCompleted = true, Violations = reportedViolations };
        }

        return new CheckerResult
        {
            Language = LanguageName,
            IsCompleted = false,
            Failures = [FailureMessage],
            Violations = IsReturningViolationsOnFailure ? reportedViolations : [],
        };
    }

    private List<Violation> FindViolations(string repoRoot)
    {
        var violations = new List<Violation>();
        foreach (var path in Directory.EnumerateFiles(repoRoot, "*.fake", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(repoRoot, path).Replace('\\', '/');
            var lines = File.ReadAllLines(path);
            for (var index = 0; index < lines.Length; index++)
            {
                if (lines[index].Contains(BadMarker, StringComparison.Ordinal))
                {
                    violations.Add(new Violation(RuleId, Severity, relative, index + 1, 1, "bad line", LanguageName));
                }

                if (lines[index].Trim() == OffMarker)
                {
                    const string Message = "reason missing";
                    var line = index + 1;
                    var severity = Severity.Warning;
                    violations.Add(new Violation(NoReasonRuleId, severity, relative, line, 1, Message, LanguageName));
                }
            }
        }

        return violations;
    }

    private static List<Suppression> FindSuppressions(string repoRoot)
    {
        var suppressions = new List<Suppression>();
        foreach (var (relative, line, text) in EnumerateLines(repoRoot))
        {
            var index = text.IndexOf(OffMarker, StringComparison.Ordinal);
            var reason = index < 0 ? string.Empty : text[(index + OffMarker.Length)..].Trim();
            if (reason.Length > 0)
            {
                suppressions.Add(new Suppression(relative, line, [RuleId], reason, "OFF", LanguageName));
            }
        }

        return suppressions;
    }

    private static IEnumerable<(string Path, Int32 Line, string Text)> EnumerateLines(string repoRoot)
    {
        foreach (var path in Directory.EnumerateFiles(repoRoot, "*.fake", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(repoRoot, path).Replace('\\', '/');
            var lines = File.ReadAllLines(path);
            for (var index = 0; index < lines.Length; index++)
            {
                yield return (relative, index + 1, lines[index]);
            }
        }
    }

    private static void InterlockedMax(ref Int32 target, Int32 value)
    {
        var current = Volatile.Read(ref target);
        while (value > current)
        {
            var previous = Interlocked.CompareExchange(ref target, value, current);
            if (previous == current)
            {
                return;
            }

            current = previous;
        }
    }
}

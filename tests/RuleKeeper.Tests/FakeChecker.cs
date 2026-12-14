using RuleKeeper.Core.Checking;

namespace RuleKeeper.Tests;

// 훅·엔진 테스트용 검사기. ".fake" 파일에서 "BAD"가 든 줄마다 위반 하나를 낸다.
internal sealed class FakeChecker : ILanguageChecker
{
    public const string LanguageName = "fake";
    public const string RuleId = "FAKE001";
    public const string BadMarker = "BAD";

    public string Language => LanguageName;

    public IReadOnlyList<string> FileExtensions { get; } = [".fake"];

    public IReadOnlyList<string> DefaultExcludes { get; } = ["**/gen/**"];

    public Int32 CallCount { get; private set; }

    public string? FailureMessage { get; set; }

    public Severity Severity { get; set; } = Severity.Warning;

    // 같은 파일을 두 프로젝트가 컴파일한 것처럼 위반을 두 번씩 낸다.
    public bool IsDuplicating { get; set; }

    public Task<CheckerResult> CheckAsync(CheckerRequest request, CancellationToken cancellationToken)
    {
        CallCount++;
        if (FailureMessage is not null)
        {
            return Task.FromResult(CheckerResult.Failed(LanguageName, FailureMessage));
        }

        var violations = new List<Violation>();
        foreach (var path in Directory.EnumerateFiles(request.RepoRoot, "*.fake", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(request.RepoRoot, path).Replace('\\', '/');
            var lines = File.ReadAllLines(path);
            for (var index = 0; index < lines.Length; index++)
            {
                if (lines[index].Contains(BadMarker, StringComparison.Ordinal))
                {
                    violations.Add(new Violation(RuleId, Severity, relative, index + 1, 1, "bad line", LanguageName));
                }
            }
        }

        var reportedViolations = IsDuplicating ? [.. violations, .. violations] : violations;
        var result = new CheckerResult { Language = LanguageName, IsCompleted = true, Violations = reportedViolations };
        return Task.FromResult(result);
    }

    public Task<IReadOnlyList<DoctorItem>> DiagnoseAsync(DoctorRequest request, CancellationToken cancellationToken)
    {
        return Task.FromResult<IReadOnlyList<DoctorItem>>([]);
    }
}

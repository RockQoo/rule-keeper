using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Checking;

// 위반마다 새 위반인지(baseline), 바뀐 파일인지, 막는지(warning 이상)를 정하고 종료 코드를 매긴다.
// 끝까지 돌지 못한 검사기의 위반과, core가 실패했을 때(baseline을 읽지 못함 등)의 위반은 막지 않는다.
// 결과를 믿을 수 없거나 에이전트가 고칠 수 없는 문제이기 때문이다(보고서에는 남는다).
public static class ReportClassifier
{
    public static void Classify(
        CheckReport report,
        IReadOnlyList<Violation> violations,
        BaselineFile? baseline,
        CheckOptions options)
    {
        var uniqueViolations = violations.DistinctBy(Key).ToList();
        var reader = new SourceLineReader(options.RepoRoot);
        var newMarks = BaselineMatcher.FindNew(uniqueViolations, baseline, reader);
        var changedFiles = CreateChangedFileSet(options.ChangedFiles);
        var blockableLanguages = GetBlockableLanguages(report);
        for (var index = 0; index < uniqueViolations.Count; index++)
        {
            var violation = uniqueViolations[index];
            var canBlock = blockableLanguages.Contains(violation.Language);
            report.Violations.Add(ToReported(violation, newMarks[index], changedFiles, canBlock));
        }

        report.Violations.Sort(CompareForReport);
        var existingCount = newMarks.Count(isNew => !isNew);
        var state = GetBaselineState(baseline, options);
        report.Baseline = new BaselineSummary(state, uniqueViolations.Count - existingCount, existingCount);
        SetExitCode(report);
    }

    // 이유를 적고 끈 곳마다 새로 생겼는지(baseline, 위반과 같은 지문 계산)와 바뀐 파일인지를 정한다. 막지는 않는다.
    public static void ClassifySuppressions(
        CheckReport report,
        IReadOnlyList<Suppression> suppressions,
        BaselineFile? baseline,
        CheckOptions options)
    {
        var reader = new SourceLineReader(options.RepoRoot);
        var pseudoViolations = suppressions.Select(suppression => suppression.ToFingerprintViolation()).ToList();
        var newMarks = BaselineMatcher.FindNew(pseudoViolations, baseline, reader);
        var changedFiles = CreateChangedFileSet(options.ChangedFiles);
        for (var index = 0; index < suppressions.Count; index++)
        {
            var suppression = suppressions[index];
            var isInChangedFile = changedFiles is null || changedFiles.Contains(suppression.Path);
            report.Suppressions.Add(new ReportedSuppression(
                suppression.Path,
                suppression.Line,
                suppression.RuleIds,
                suppression.Reason,
                suppression.Form,
                suppression.Language,
                newMarks[index],
                isInChangedFile));
        }

        report.Suppressions.Sort(CompareByLocation);
    }

    private static Int32 CompareByLocation(ReportedSuppression left, ReportedSuppression right)
    {
        var byPath = string.CompareOrdinal(left.Path, right.Path);
        return byPath != 0 ? byPath : left.Line.CompareTo(right.Line);
    }

    // Windows는 파일 이름의 대소문자를 가리지 않는다. 검사기가 준 경로와 git 경로의 글자 모양이 달라도 같은 파일이다.
    private static HashSet<string>? CreateChangedFileSet(IReadOnlySet<string>? changedFiles)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        return changedFiles is null ? null : new HashSet<string>(changedFiles, comparer);
    }

    private static HashSet<string> GetBlockableLanguages(CheckReport report)
    {
        if (report.Failures.Count > 0)
        {
            return [];
        }

        return [.. report.Languages
            .Where(language => language.IsCompleted && language.Failures.Count == 0)
            .Select(language => language.Language)];
    }

    private static ReportedViolation ToReported(
        Violation violation,
        bool isNew,
        HashSet<string>? changedFiles,
        bool canBlock)
    {
        var isInChangedFile = changedFiles is null || changedFiles.Contains(violation.Path);
        var isBlocking = canBlock && isNew && isInChangedFile && violation.Severity >= Severity.Warning;
        return new ReportedViolation(
            violation.RuleId,
            violation.Severity,
            violation.Path,
            violation.Line,
            violation.Column,
            violation.Message,
            violation.Language,
            violation.FixHint,
            isNew,
            isInChangedFile,
            isBlocking);
    }

    // 파일이 있는데 읽지 못했으면 "failed"다. 이때 위반은 모두 새 위반으로 보이지만 core 실패라 막지 않는다.
    private static string GetBaselineState(BaselineFile? baseline, CheckOptions options)
    {
        if (baseline is not null)
        {
            return "used";
        }

        var isBroken = !options.IsBaselineIgnored && File.Exists(BaselineFile.GetPath(options.RepoRoot));
        return isBroken ? "failed" : "notUsed";
    }

    private static void SetExitCode(CheckReport report)
    {
        var isFailed = report.Failures.Count > 0 ||
            report.Languages.Any(language => !language.IsCompleted || language.Failures.Count > 0);
        if (isFailed)
        {
            report.ExitCode = ExitCodes.Failed;
            report.Status = "failed";
        }
        else if (report.BlockingViolations.Any())
        {
            report.ExitCode = ExitCodes.Violations;
            report.Status = "violations";
        }
        else
        {
            report.ExitCode = ExitCodes.Passed;
            report.Status = "passed";
        }
    }

    private static Int32 CompareForReport(ReportedViolation left, ReportedViolation right)
    {
        var byBlocking = right.IsBlocking.CompareTo(left.IsBlocking);
        if (byBlocking != 0)
        {
            return byBlocking;
        }

        var bySeverity = right.Severity.CompareTo(left.Severity);
        if (bySeverity != 0)
        {
            return bySeverity;
        }

        var byPath = string.CompareOrdinal(left.Path, right.Path);
        return byPath != 0 ? byPath : left.Line.CompareTo(right.Line);
    }

    // 같은 파일을 여러 프로젝트가 컴파일하면(링크한 소스 등) 같은 위반이 여러 번 온다. 이 키로 하나만 남긴다.
    internal static string Key(Violation violation)
    {
        return $"{violation.RuleId}|{violation.Path}|{violation.Line}|{violation.Column}|{violation.Message}";
    }

    internal static string Key(Suppression suppression)
    {
        return $"{suppression.Path}|{suppression.Line}|{suppression.Form}|{string.Join(',', suppression.RuleIds)}";
    }
}

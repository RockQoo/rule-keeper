using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Checking;

// 위반마다 새 위반인지(baseline), 바뀐 파일인지, 막는지(warning 이상)를 정하고 종료 코드를 매긴다.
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
        for (var index = 0; index < uniqueViolations.Count; index++)
        {
            report.Violations.Add(ToReported(uniqueViolations[index], newMarks[index], options.ChangedFiles));
        }

        report.Violations.Sort(CompareForReport);
        var existingCount = newMarks.Count(isNew => !isNew);
        var state = baseline is null ? "notUsed" : "used";
        report.Baseline = new BaselineSummary(state, uniqueViolations.Count - existingCount, existingCount);
        SetExitCode(report);
    }

    private static ReportedViolation ToReported(Violation violation, bool isNew, IReadOnlySet<string>? changedFiles)
    {
        var isInChangedFile = changedFiles is null || changedFiles.Contains(violation.Path);
        var isBlocking = isNew && isInChangedFile && violation.Severity >= Severity.Warning;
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
}

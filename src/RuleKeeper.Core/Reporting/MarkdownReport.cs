using System.Globalization;
using System.Text;
using RuleKeeper.Core.Checking;

namespace RuleKeeper.Core.Reporting;

// 사람이 읽는 보고서(report.md).
public static class MarkdownReport
{
    private const Int32 MaxListed = 200;

    public static string Render(CheckReport report)
    {
        var builder = new StringBuilder();
        AppendSummary(builder, report);
        AppendLanguages(builder, report);
        AppendList(builder, "실행하지 못한 것", report.Failures.Concat(report.Languages.SelectMany(item => item.Failures)));
        AppendList(builder, "알림", report.Notices.Concat(report.Languages.SelectMany(item => item.Notices)));
        AppendRuleCounts(builder, report);
        AppendViolations(builder, "막는 위반", report.Violations.Where(item => item.IsBlocking).ToList());
        AppendViolations(builder, "막지 않는 위반", report.Violations.Where(item => !item.IsBlocking).ToList());
        AppendSuppressions(builder, report.Suppressions);
        AppendList(builder, "설정으로 규칙을 끈 변경", report.ConfigDisables);
        return builder.ToString();
    }

    private static void AppendSummary(StringBuilder builder, CheckReport report)
    {
        var blockingCount = report.Violations.Count(item => item.IsBlocking);
        builder.AppendLine("# rule-keeper 검사 보고서").AppendLine();
        builder.AppendLine(CultureInfo.InvariantCulture, $"- 결과: {Describe(report.Status)} (종료 코드 {report.ExitCode})");
        builder.AppendLine(CultureInfo.InvariantCulture, $"- 저장소: {report.RepoRoot}");
        var culture = CultureInfo.InvariantCulture;
        var elapsed = report.ElapsedMilliseconds;
        builder.AppendLine(culture, $"- 시작: {report.StartedAt:yyyy-MM-dd HH:mm:ss}, 걸린 시간 {elapsed} ms");
        var scope = report.IsChangedOnly ? $"바뀐 파일 {report.ChangedFiles.Count}개" : "저장소 전체";
        builder.AppendLine(culture, $"- 범위: {scope}");
        builder.AppendLine(culture,
            $"- 위반: 막는 것 {blockingCount}건, 전체 {report.Violations.Count}건 (막는 기준: warning 이상의 새 위반)");
        var baseline = report.Baseline;
        builder.AppendLine(culture, $"- baseline: {baseline.State}, 새 위반 {baseline.New}건, 기존 위반 {baseline.Existing}건");
        builder.AppendLine();
    }

    private static string Describe(string status)
    {
        return status switch
        {
            "passed" => "통과",
            "violations" => "위반 있음",
            _ => "검사를 끝내지 못함",
        };
    }

    private static void AppendLanguages(StringBuilder builder, CheckReport report)
    {
        builder.AppendLine("## 언어별 검사").AppendLine();
        builder.AppendLine("| 언어 | 상태 | 끝까지 돌았나 | 시간(ms) | 분석한 단위 |").AppendLine("|---|---|---|---|---|");
        foreach (var language in report.Languages)
        {
            var units = language.AnalyzedUnits.Count == 0 ? "-" : string.Join("<br>", language.AnalyzedUnits);
            var isCompleted = language.IsCompleted ? "예" : "아니오";
            var elapsed = language.ElapsedMilliseconds;
            builder.AppendLine(CultureInfo.InvariantCulture,
                $"| {language.Language} | {language.Status} | {isCompleted} | {elapsed} | {units} |");
        }

        builder.AppendLine();
    }

    private static void AppendList(StringBuilder builder, string title, IEnumerable<string> items)
    {
        var lines = items.ToList();
        if (lines.Count == 0)
        {
            return;
        }

        builder.AppendLine(CultureInfo.InvariantCulture, $"## {title}").AppendLine();
        lines.ForEach(line => builder.AppendLine(CultureInfo.InvariantCulture, $"- {line}"));
        builder.AppendLine();
    }

    private static void AppendRuleCounts(StringBuilder builder, CheckReport report)
    {
        if (report.Violations.Count == 0)
        {
            return;
        }

        builder.AppendLine("## 규칙별 개수").AppendLine();
        builder.AppendLine("| 규칙 | 전체 | 막는 것 |").AppendLine("|---|---|---|");
        var ruleGroups = report.Violations
            .GroupBy(item => item.RuleId)
            .OrderBy(items => items.Key, StringComparer.Ordinal);
        foreach (var items in ruleGroups)
        {
            builder.AppendLine(CultureInfo.InvariantCulture,
                $"| {items.Key} | {items.Count()} | {items.Count(item => item.IsBlocking)} |");
        }

        builder.AppendLine();
    }

    private static void AppendViolations(
        StringBuilder builder,
        string title,
        IReadOnlyList<ReportedViolation> violations)
    {
        if (violations.Count == 0)
        {
            return;
        }

        builder.AppendLine(CultureInfo.InvariantCulture, $"## {title} ({violations.Count}건)").AppendLine();
        foreach (var violation in violations.Take(MaxListed))
        {
            var reason = violation.IsBlocking ? string.Empty : $" ({DescribeNonBlocking(violation)})";
            var severity = violation.Severity.ToString().ToLowerInvariant();
            builder.AppendLine(CultureInfo.InvariantCulture,
                $"- `{violation.Location}` {violation.RuleId} {severity}: {violation.Message}{reason}");
        }

        if (violations.Count > MaxListed)
        {
            var restCount = violations.Count - MaxListed;
            builder.AppendLine(CultureInfo.InvariantCulture, $"- ... 외 {restCount}건은 report.json에 있다");
        }

        builder.AppendLine();
    }

    private static void AppendSuppressions(StringBuilder builder, IReadOnlyList<ReportedSuppression> suppressions)
    {
        if (suppressions.Count == 0)
        {
            return;
        }

        var newCount = suppressions.Count(item => item.IsNew && item.IsInChangedFile);
        builder.AppendLine(CultureInfo.InvariantCulture,
            $"## 이유를 적고 규칙을 끈 곳 ({suppressions.Count}곳, 이번에 새로 끈 곳 {newCount}곳)").AppendLine();
        foreach (var suppression in suppressions.Take(MaxListed))
        {
            var mark = suppression.IsNew && suppression.IsInChangedFile ? " (새로 끔)" : string.Empty;
            builder.AppendLine(CultureInfo.InvariantCulture,
                $"- `{suppression.Location}` {Describe(suppression)}{mark}");
        }

        if (suppressions.Count > MaxListed)
        {
            var restCount = suppressions.Count - MaxListed;
            builder.AppendLine(CultureInfo.InvariantCulture, $"- ... 외 {restCount}곳은 report.json에 있다");
        }

        builder.AppendLine();
    }

    // "NOLINTNEXTLINE(RKCPP011): 외부 API가 int를 요구한다"
    public static string Describe(ReportedSuppression suppression)
    {
        return $"{suppression.Form}({string.Join(", ", suppression.RuleIds)}): {suppression.Reason}";
    }

    private static string DescribeNonBlocking(ReportedViolation violation)
    {
        if (!violation.IsNew)
        {
            return "baseline에 있는 기존 위반";
        }

        return violation.IsInChangedFile ? "info는 보고만 한다" : "바뀌지 않은 파일";
    }
}

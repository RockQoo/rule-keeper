using System.Globalization;
using System.Text;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Hooks;

// 훅이 에이전트(막을 때)와 사람(알릴 때)에게 보여 줄 글.
public static class HookMessages
{
    public const Int32 MaxListed = 30;
    public const Int32 MaxLength = 4000;

    private const string Guidance =
        "규칙을 통과시키려고 설정(.editorconfig, rule-keeper.json, rule-keeper-baseline.json)을 고치지 않는다. " +
        "공개 API, 직렬화 계약, 프로토콜 문자열을 규칙만을 위해 바꿔야 한다면 고치지 말고 사용자에게 알린다.";

    public static string Block(CheckReport report, Int32 attempt, Int32 maxAttempts, string reportPath)
    {
        var blockingViolations = report.BlockingViolations.ToList();
        var builder = new StringBuilder();
        builder.AppendLine(CultureInfo.InvariantCulture,
            $"rule-keeper: {report.RepoRoot}에서 막는 위반 {blockingViolations.Count}건 ({attempt}/{maxAttempts}번째). " +
            $"고친 뒤 다시 끝낸다. 보고서: {reportPath}");
        AppendViolations(builder, blockingViolations);
        AppendFixHints(builder, blockingViolations);
        builder.AppendLine().Append(Guidance);
        return Truncate(builder.ToString());
    }

    public static string Release(CheckReport report, Int32 maxAttempts, string reportPath)
    {
        var blockingViolations = report.BlockingViolations.ToList();
        var builder = new StringBuilder();
        builder.AppendLine(CultureInfo.InvariantCulture,
            $"rule-keeper: {report.RepoRoot}에서 {maxAttempts}번 연속 막았지만 위반 {blockingViolations.Count}건이 남아 " +
            $"더 막지 않는다. 보고서: {reportPath}");
        AppendViolations(builder, blockingViolations);
        return Truncate(builder.ToString());
    }

    public static string Failure(CheckReport report, string reportPath)
    {
        var failures = report.Failures.Concat(report.Languages.SelectMany(language => language.Failures)).ToList();
        var detail = failures.Count == 0 ? "원인을 보고서에서 확인한다" : string.Join(" | ", failures);
        return Truncate(
            $"rule-keeper: {report.RepoRoot} 검사를 끝내지 못해 확인하지 못했다(막지 않는다): {detail}. 보고서: {reportPath}");
    }

    private static void AppendViolations(StringBuilder builder, IReadOnlyList<ReportedViolation> violations)
    {
        builder.AppendLine();
        foreach (var violation in violations.Take(MaxListed))
        {
            var severity = violation.Severity.ToString().ToLowerInvariant();
            builder.AppendLine(CultureInfo.InvariantCulture,
                $"- {violation.Location} {violation.RuleId} {severity}: {violation.Message}");
        }

        if (violations.Count > MaxListed)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"- ... 외 {violations.Count - MaxListed}건은 보고서에 있다");
        }
    }

    private static void AppendFixHints(StringBuilder builder, IReadOnlyList<ReportedViolation> violations)
    {
        var hints = violations
            .Where(violation => violation.FixHint is not null)
            .DistinctBy(violation => violation.RuleId)
            .ToList();
        if (hints.Count == 0)
        {
            return;
        }

        builder.AppendLine().AppendLine("고치는 법:");
        foreach (var violation in hints)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"- {violation.RuleId}: {violation.FixHint}");
        }
    }

    private static string Truncate(string text)
    {
        var trimmed = text.TrimEnd();
        return trimmed.Length <= MaxLength ? trimmed : trimmed[..MaxLength] + "\n... (잘렸다, 보고서를 본다)";
    }
}

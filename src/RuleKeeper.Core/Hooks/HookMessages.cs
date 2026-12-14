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
        "규칙에 걸리면 코드를 고친다. 이름이나 모양이 외부 계약(공개 API, 직렬화, 프로토콜, 외부 라이브러리)으로 " +
        "정해져 있을 때만 이유를 적고 끈다: C#은 바로 위 줄 // 주석에 이유를 쓴 #pragma warning disable <ID>나 " +
        "[SuppressMessage(..., Justification = \"이유\")], C++은 // NOLINT(<검사>): 이유. 이유 없는 끄기는 위반이다. " +
        "서드 파티 코드는 rule-keeper.json의 exclude로 빼며 이것은 사람만 고친다. " +
        "규칙을 통과시키려고 설정(.editorconfig, rule-keeper.json, rule-keeper-baseline.json)을 고치지 않는다. " +
        "검사를 피하려고 rule-keeper.json이나 rule-keeper-baseline.json을 지우거나 고치지 말고 코드를 고친다.";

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

    // 이번 작업에서 이유를 적고 끈 곳과 설정으로 끈 변경. 없으면 null이다.
    public static string? Notice(
        string repoRoot,
        IReadOnlyList<ReportedSuppression> suppressions,
        IReadOnlyList<string> configDisables)
    {
        if (suppressions.Count == 0 && configDisables.Count == 0)
        {
            return null;
        }

        var builder = new StringBuilder();
        var suppressionLines = suppressions
            .Select(suppression => $"{suppression.Location} {MarkdownReport.Describe(suppression)}")
            .ToList();
        var suppressionTitle = $"rule-keeper: {repoRoot}에서 이번 작업에 이유를 적고 규칙을 끈 곳 {suppressions.Count}곳:";
        AppendSection(builder, suppressionTitle, suppressionLines);
        AppendSection(builder, $"rule-keeper: {repoRoot}에서 설정으로 규칙을 끈 변경:", configDisables);
        return Truncate(builder.ToString());
    }

    public static string MissingConfig(string repoRoot)
    {
        return $"rule-keeper: {repoRoot}에서 검사 설정 rule-keeper.json이 없어져 검사하지 않았다(막지 않는다). " +
            "일부러 끈 것이 아니면 되살린다.";
    }

    private static void AppendSection(StringBuilder builder, string title, IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            return;
        }

        builder.AppendLine(title);
        lines.Take(MaxListed).ToList().ForEach(line => builder.AppendLine(CultureInfo.InvariantCulture, $"- {line}"));
        AppendRest(builder, lines.Count);
    }

    private static void AppendRest(StringBuilder builder, Int32 count)
    {
        if (count > MaxListed)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"- ... 외 {count - MaxListed}건은 보고서에 있다");
        }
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

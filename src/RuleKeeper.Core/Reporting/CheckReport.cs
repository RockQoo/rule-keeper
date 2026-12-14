using System.Text.Json.Serialization;
using RuleKeeper.Core.Checking;

namespace RuleKeeper.Core.Reporting;

// 검사 한 번의 결과. .rule-keeper/report.json으로 그대로 쓴다.
public sealed class CheckReport
{
    public string Tool { get; init; } = "rule-keeper";

    public required string Version { get; init; }

    public required string RepoRoot { get; init; }

    public required DateTimeOffset StartedAt { get; init; }

    public Int64 ElapsedMilliseconds { get; set; }

    public Int32 ExitCode { get; set; }

    // passed, violations, failed.
    public string Status { get; set; } = "failed";

    public bool IsChangedOnly { get; init; }

    public IReadOnlyList<string> ChangedFiles { get; init; } = [];

    public List<LanguageReport> Languages { get; init; } = [];

    public BaselineSummary Baseline { get; set; } = new("notUsed", 0, 0);

    public List<string> Failures { get; init; } = [];

    public List<string> Notices { get; init; } = [];

    public List<ReportedViolation> Violations { get; init; } = [];

    [JsonIgnore]
    public IEnumerable<ReportedViolation> BlockingViolations => Violations.Where(violation => violation.IsBlocking);
}

public sealed record LanguageReport(
    string Language,
    string Status,
    bool IsCompleted,
    Int64 ElapsedMilliseconds,
    IReadOnlyList<string> AnalyzedUnits,
    IReadOnlyList<string> Failures,
    IReadOnlyList<string> Notices);

public sealed record BaselineSummary(string State, Int32 New, Int32 Existing);

public sealed record ReportedViolation(
    string RuleId,
    Severity Severity,
    string Path,
    Int32 Line,
    Int32 Column,
    string Message,
    string Language,
    string? FixHint,
    bool IsNew,
    bool IsInChangedFile,
    bool IsBlocking)
{
    public string Location => Line > 0 ? $"{Path}:{Line}:{Column}" : Path;
}

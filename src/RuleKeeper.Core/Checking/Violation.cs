namespace RuleKeeper.Core.Checking;

// 검사기 하나가 찾은 위반 하나. Path는 저장소 기준 상대 경로이고 구분자는 '/'다. Line이 0이면 줄이 없다.
public sealed record Violation(
    string RuleId,
    Severity Severity,
    string Path,
    Int32 Line,
    Int32 Column,
    string Message,
    string Language)
{
    public string? FixHint { get; init; }
}

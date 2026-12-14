namespace RuleKeeper.Core.Checking;

// 코드 안에서 이유를 적고 rule-keeper 규칙을 끈 곳 하나(#pragma warning disable, [SuppressMessage], // NOLINT...).
// 이유가 없는 끄기는 위반(RKCS016, RKCPP019)으로 따로 보고하고, 이것은 사람에게 알리기만 한다.
// Path는 저장소 기준 상대 경로이고 구분자는 '/'다. Form은 끈 모양("#pragma warning disable", "NOLINTNEXTLINE" 등)이다.
public sealed record Suppression(
    string Path,
    Int32 Line,
    IReadOnlyList<string> RuleIds,
    string Reason,
    string Form,
    string Language)
{
    // baseline 지문에 쓰는 규칙 자리. 위반 지문과 섞이지 않는다.
    public const string FingerprintRuleId = "SUPPRESSION";

    // baseline 비교와 저장에 위반과 같은 지문 계산을 쓰려고 위반 모양으로 바꾼다.
    public Violation ToFingerprintViolation()
    {
        return new Violation(FingerprintRuleId, Severity.Info, Path, Line, 0, Reason, Language);
    }
}

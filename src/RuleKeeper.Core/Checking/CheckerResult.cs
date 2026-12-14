namespace RuleKeeper.Core.Checking;

public sealed class CheckerResult
{
    public required string Language { get; init; }

    // 검사가 끝까지 돌았는가. 진단이 0개여도 false면 통과가 아니다.
    public required bool IsCompleted { get; init; }

    public IReadOnlyList<Violation> Violations { get; init; } = [];

    // 이유를 적고 규칙을 끈 곳. 이유가 없는 끄기는 Violations에 위반으로 들어간다.
    public IReadOnlyList<Suppression> Suppressions { get; init; } = [];

    // 에이전트가 고칠 수 없는 문제(도구 없음, 빌드 실패, 시간 초과). 하나라도 있으면 종료 코드 2다.
    public IReadOnlyList<string> Failures { get; init; } = [];

    // 막지 않고 사람에게만 알릴 것(설정 값 오류 등).
    public IReadOnlyList<string> Notices { get; init; } = [];

    // 실제로 분석한 단위(프로젝트·TFM 등). 보고서에 "어디까지 봤는가"로 적는다.
    public IReadOnlyList<string> AnalyzedUnits { get; init; } = [];

    public static CheckerResult Failed(string language, string failure)
    {
        return new CheckerResult { Language = language, IsCompleted = false, Failures = [failure] };
    }
}

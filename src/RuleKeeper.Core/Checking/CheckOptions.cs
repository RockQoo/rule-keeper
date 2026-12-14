namespace RuleKeeper.Core.Checking;

public sealed class CheckOptions
{
    public required string RepoRoot { get; init; }

    // 바뀐 파일만 막는다(저장소 기준, '/'). null이면 저장소 전체가 대상이다.
    public IReadOnlySet<string>? ChangedFiles { get; init; }

    // baseline을 만들 때는 기존 baseline을 무시한다.
    public bool IsBaselineIgnored { get; init; }

    public TextWriter Log { get; init; } = TextWriter.Null;
}

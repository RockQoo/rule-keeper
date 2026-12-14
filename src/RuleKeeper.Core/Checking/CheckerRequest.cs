using System.Text.Json;

namespace RuleKeeper.Core.Checking;

public sealed class CheckerRequest
{
    public required string RepoRoot { get; init; }

    public required string ToolRoot { get; init; }

    // rule-keeper.json의 이 언어 구역. 없으면 ValueKind가 Undefined다.
    public required JsonElement Section { get; init; }

    // 바뀐 파일(저장소 기준 상대 경로, '/'). null이면 저장소 전체를 본다. 검사기는 이 값으로 범위를 줄여도 된다.
    public IReadOnlySet<string>? ChangedFiles { get; init; }

    public required DateTimeOffset Deadline { get; init; }

    public required TextWriter Log { get; init; }
}

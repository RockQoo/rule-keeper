using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Hooks;

// 저장소마다 <대상>/.rule-keeper/hook-state.json에 남기는 훅 상태.
// 통과 기록(PassedFingerprint, CheckedHead)은 저장소에 하나, 연속으로 막은 횟수는 세션마다 따로 센다.
// 여러 세션이 같은 저장소에서 번갈아 끝나도 서로의 횟수를 지우지 않게 하기 위해서다.
public sealed class HookState
{
    public const string FileName = "hook-state.json";

    private static readonly TimeSpan s_sessionLifetime = TimeSpan.FromDays(1);

    // 세션 ID → 그 세션에서 연속으로 막은 횟수.
    public Dictionary<string, SessionBlocks> Sessions { get; set; } = new(StringComparer.Ordinal);

    // 마지막으로 통과한 상태의 지문. 같으면 다시 검사하지 않는다.
    public string? PassedFingerprint { get; set; }

    // 마지막으로 통과(또는 바뀐 코드 없음)를 확인한 HEAD. 그 뒤 커밋된 파일도 바뀐 파일로 본다.
    public string? CheckedHead { get; set; }

    // 마지막으로 사람에게 알린 "설정으로 규칙을 끈 변경" 목록의 지문. 같은 목록을 끝낼 때마다 되풀이해 알리지 않는다.
    public string? NotifiedConfigDisables { get; set; }

    // 사람에게 알린 "이유를 적고 새로 끈 곳"의 열쇠(파일, 모양, 규칙, 이유, 끈 줄·앞뒤 줄 지문. 줄 번호는 넣지 않는다).
    // 커밋 전까지 끈 곳은 계속 새것으로 잡히므로, 이미 알린 것은 다시 알리지 않는다. 지금 새로 끈 곳만 남긴다.
    // 같은 열쇠가 여러 개면 그 개수만큼 알린 것이다. 같은 규칙·같은 이유로 하나 더 끄면 늘어난 것을 알린다.
    public List<string> NotifiedSuppressions { get; set; } = [];

    // rule-keeper.json이 없어졌다고 사람에게 이미 알렸는지. 설정이 다시 생기면 지워, 또 없어지면 다시 알린다.
    public bool HasNotifiedMissingConfig { get; set; }

    public static string GetPath(string repoRoot)
    {
        return Path.Combine(repoRoot, ToolInfo.ReportFolder, FileName);
    }

    public static HookState Load(string repoRoot)
    {
        return JsonFiles.Read<HookState>(GetPath(repoRoot)) ?? new HookState();
    }

    public Int32 GetBlocks(string? sessionId)
    {
        return Sessions.TryGetValue(sessionId ?? string.Empty, out var blocks) ? blocks.Count : 0;
    }

    // 0이면 그 세션 항목을 지운다. 하루 넘게 갱신되지 않은 세션(끝난 세션)도 함께 지운다.
    public void SetBlocks(string? sessionId, Int32 count)
    {
        var now = DateTimeOffset.Now;
        var expiredSessions = Sessions.Where(pair => now - pair.Value.UpdatedAt > s_sessionLifetime).ToList();
        foreach (var (expiredSession, _) in expiredSessions)
        {
            Sessions.Remove(expiredSession);
        }

        var key = sessionId ?? string.Empty;
        if (count == 0)
        {
            Sessions.Remove(key);
            return;
        }

        Sessions[key] = new SessionBlocks(count, now);
    }

    public void Save(string repoRoot)
    {
        ReportWriter.EnsureFolder(repoRoot);
        JsonFiles.Write(GetPath(repoRoot), this);
    }
}

public sealed record SessionBlocks(Int32 Count, DateTimeOffset UpdatedAt);

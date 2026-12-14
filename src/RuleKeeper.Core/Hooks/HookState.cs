using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Hooks;

// 저장소마다 <대상>/.rule-keeper/hook-state.json에 남기는 훅 상태.
public sealed class HookState
{
    public const string FileName = "hook-state.json";

    // 연속으로 막은 횟수를 센 세션.
    public string? SessionId { get; set; }

    public Int32 ConsecutiveBlocks { get; set; }

    // 마지막으로 통과한 상태의 지문. 같으면 다시 검사하지 않는다.
    public string? PassedFingerprint { get; set; }

    // 마지막으로 통과(또는 바뀐 코드 없음)를 확인한 HEAD. 그 뒤 커밋된 파일도 바뀐 파일로 본다.
    public string? CheckedHead { get; set; }

    public static string GetPath(string repoRoot)
    {
        return Path.Combine(repoRoot, ToolInfo.ReportFolder, FileName);
    }

    public static HookState Load(string repoRoot)
    {
        return JsonFiles.Read<HookState>(GetPath(repoRoot)) ?? new HookState();
    }

    public void Save(string repoRoot)
    {
        ReportWriter.EnsureFolder(repoRoot);
        JsonFiles.Write(GetPath(repoRoot), this);
    }
}

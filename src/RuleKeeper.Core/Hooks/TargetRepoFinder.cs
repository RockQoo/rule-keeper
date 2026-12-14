using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Git;

namespace RuleKeeper.Core.Hooks;

// 훅이 검사할 저장소를 찾는다. 세션 위치가 저장소 안이면 그 저장소 하나, 저장소가 아닌 작업 공간이면
// 아래 폴더(2단계까지)의 저장소들이다. rule-keeper.json이 없는 저장소는 검사 대상에서 뺀다.
// 그중 훅 상태(.rule-keeper/hook-state.json)가 남은 저장소는 설정이 없어진 것으로 보고 따로 모은다(파일 존재만 본다).
public static class TargetRepoFinder
{
    public const Int32 MaxScanDepth = 2;

    public static HookTargets Find(string directory)
    {
        var targets = new HookTargets([], []);
        if (!Directory.Exists(directory))
        {
            return targets;
        }

        var repoRoot = GitClient.FindRepoRoot(directory);
        if (repoRoot is not null)
        {
            Add(repoRoot, targets);
            return targets;
        }

        Scan(directory, MaxScanDepth, targets);
        return targets;
    }

    private static void Scan(string directory, Int32 depth, HookTargets targets)
    {
        if (depth == 0)
        {
            return;
        }

        foreach (var child in EnumerateDirectories(directory))
        {
            if (GitClient.IsRepoRoot(child))
            {
                Add(child, targets);
                continue;
            }

            Scan(child, depth - 1, targets);
        }
    }

    private static void Add(string repoRoot, HookTargets targets)
    {
        if (RuleKeeperConfig.Exists(repoRoot))
        {
            targets.Repos.Add(repoRoot);
        }
        else if (File.Exists(HookState.GetPath(repoRoot)))
        {
            targets.ConfigMissingRepos.Add(repoRoot);
        }
    }

    private static IEnumerable<string> EnumerateDirectories(string directory)
    {
        try
        {
            return Directory.EnumerateDirectories(directory)
                .Where(child => !Path.GetFileName(child).StartsWith('.'))
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            return [];
        }
    }
}

// Repos: 검사할 저장소. ConfigMissingRepos: 훅 상태는 남았는데 rule-keeper.json이 없어진 저장소.
public sealed record HookTargets(List<string> Repos, List<string> ConfigMissingRepos);

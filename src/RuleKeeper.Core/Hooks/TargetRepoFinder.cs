using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Git;

namespace RuleKeeper.Core.Hooks;

// 훅이 검사할 저장소를 찾는다. 세션 위치가 저장소 안이면 그 저장소 하나, 저장소가 아닌 작업 공간이면
// 아래 폴더(2단계까지)의 저장소들이다. rule-keeper.json이 없는 저장소는 뺀다.
public static class TargetRepoFinder
{
    public const Int32 MaxScanDepth = 2;

    public static IReadOnlyList<string> Find(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return [];
        }

        var repoRoot = GitClient.FindRepoRoot(directory);
        if (repoRoot is not null)
        {
            return RuleKeeperConfig.Exists(repoRoot) ? [repoRoot] : [];
        }

        var foundRepos = new List<string>();
        Scan(directory, MaxScanDepth, foundRepos);
        return foundRepos;
    }

    private static void Scan(string directory, Int32 depth, List<string> foundRepos)
    {
        if (depth == 0)
        {
            return;
        }

        foreach (var child in EnumerateDirectories(directory))
        {
            if (GitClient.IsRepoRoot(child))
            {
                if (RuleKeeperConfig.Exists(child))
                {
                    foundRepos.Add(child);
                }

                continue;
            }

            Scan(child, depth - 1, foundRepos);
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

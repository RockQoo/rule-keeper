namespace RuleKeeper.CSharp;

// csharp.targets를 실제 경로로 바꾼다. 비어 있으면 저장소 최상위의 .sln/.slnx(하나), 그다음 .csproj(하나)를 쓴다.
internal static class TargetResolver
{
    public static (IReadOnlyList<string> Targets, string? Failure) Resolve(string repoRoot, CSharpOptions options)
    {
        if (options.Targets.Count > 0)
        {
            var targets = options.Targets.Select(target => Path.GetFullPath(Path.Combine(repoRoot, target))).ToList();
            var missing = targets.FirstOrDefault(target => !File.Exists(target));
            return missing is null ? (targets, null) : ([], $"csharp.targets의 파일이 없다: {missing}");
        }

        foreach (var patterns in new[] { new[] { "*.sln", "*.slnx" }, new[] { "*.csproj" } })
        {
            var candidates = patterns.SelectMany(pattern => Directory.EnumerateFiles(repoRoot, pattern)).ToList();
            if (candidates.Count == 1)
            {
                return (candidates, null);
            }

            if (candidates.Count > 1)
            {
                break;
            }
        }

        return ([], "검사할 C# 솔루션·프로젝트를 하나로 정하지 못했다. rule-keeper.json의 csharp.targets에 적는다");
    }

    // 바뀐 파일이 들어 있는 폴더의 대상만 고른다. 어느 대상 폴더에도 없으면(링크한 파일 등) 모두 고른다.
    public static IReadOnlyList<string> SelectForChanges(
        string repoRoot,
        IReadOnlyList<string> targets,
        IReadOnlyCollection<string>? changedFiles)
    {
        if (changedFiles is null)
        {
            return targets;
        }

        var selectedTargets = targets
            .Where(target => changedFiles.Any(file => IsUnder(repoRoot, target, file)))
            .ToList();
        var isEveryFileCovered = changedFiles.All(file => targets.Any(target => IsUnder(repoRoot, target, file)));
        return selectedTargets.Count > 0 && isEveryFileCovered ? selectedTargets : targets;
    }

    private static bool IsUnder(string repoRoot, string target, string file)
    {
        var folder = Path.GetRelativePath(repoRoot, Path.GetDirectoryName(target)!).Replace('\\', '/');
        return folder == "." || file.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase);
    }
}

using RuleKeeper.Core.Checking;

namespace RuleKeeper.Core.Git;

// 훅이 볼 "바뀐 코드 파일": 작업 트리의 변경 + 마지막으로 확인한 커밋(없으면 push하지 않은 커밋의 시작점) 뒤에
// 커밋된 변경. 세션이 커밋까지 하고 끝나도 그 파일을 놓치지 않는다.
public static class ChangeDetector
{
    public static async Task<ChangeSet> DetectAsync(
        string repoRoot,
        string? checkedHead,
        IReadOnlyCollection<string> extensions,
        CancellationToken token)
    {
        var head = await GitClient.GetHeadAsync(repoRoot, token);
        var workingChanges = await GitClient.GetWorkingChangesAsync(repoRoot, token);
        var files = new SortedSet<string>(workingChanges, StringComparer.Ordinal);
        var baseCommit = await FindBaseCommitAsync(repoRoot, head, checkedHead, token);
        if (baseCommit is not null)
        {
            files.UnionWith(await GitClient.GetCommittedChangesAsync(repoRoot, baseCommit, token));
        }

        var prefix = GetPrefix(repoRoot);
        var existingFiles = files
            .Where(file => file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(file => file[prefix.Length..])
            .Where(file => File.Exists(Path.Combine(repoRoot, file)))
            .ToList();
        var codeFiles = existingFiles.Where(file => ChangeFilter.HasExtension(file, extensions)).ToList();
        var otherFiles = existingFiles.Where(file => !ChangeFilter.HasExtension(file, extensions)).ToList();
        return new ChangeSet(head, codeFiles)
        {
            BaseCommit = baseCommit,
            OtherFiles = otherFiles,
            GitPrefix = prefix,
        };
    }

    // git은 저장소 최상위 기준 경로를 준다. 대상 폴더가 그 아래 폴더면 앞부분을 떼어 대상 기준으로 바꾼다.
    private static string GetPrefix(string repoRoot)
    {
        var gitRoot = GitClient.FindRepoRoot(repoRoot) ?? repoRoot;
        var relative = Path.GetRelativePath(gitRoot, repoRoot).Replace('\\', '/');
        return relative == "." ? string.Empty : relative + "/";
    }

    private static async Task<string?> FindBaseCommitAsync(
        string repoRoot,
        string? head,
        string? checkedHead,
        CancellationToken token)
    {
        if (head is null)
        {
            return null;
        }

        if (checkedHead is not null && await GitClient.IsAncestorAsync(repoRoot, checkedHead, token))
        {
            return checkedHead == head ? null : checkedHead;
        }

        // amend·rebase 뒤: 예전에 확인한 커밋과 지금 HEAD가 갈라진 곳부터 본다.
        var mergeBase = checkedHead is null ? null : await GitClient.GetMergeBaseAsync(repoRoot, checkedHead, token);
        if (mergeBase is not null)
        {
            return mergeBase == head ? null : mergeBase;
        }

        var upstreamBase = await GitClient.GetUpstreamBaseAsync(repoRoot, token);
        return upstreamBase == head ? null : upstreamBase;
    }
}

// BaseCommit: 커밋된 변경을 셀 시작점(없으면 HEAD 기준 작업 트리 변경만). OtherFiles: 코드가 아닌 바뀐 파일(설정 등).
// GitPrefix: git 저장소 최상위에서 대상 폴더까지의 경로("" 또는 "sub/").
public sealed record ChangeSet(string? Head, IReadOnlyList<string> Files)
{
    public string? BaseCommit { get; init; }

    public IReadOnlyList<string> OtherFiles { get; init; } = [];

    public string GitPrefix { get; init; } = string.Empty;
}

using RuleKeeper.Core.Processes;

namespace RuleKeeper.Core.Git;

// 저장소 찾기와 바뀐 파일 목록. 경로는 저장소 기준 상대 경로이고 구분자는 '/'다.
public static class GitClient
{
    private const string GitDirectory = ".git";
    private const Int32 StatusCodeLength = 3;

    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    // 이 폴더나 위 폴더 중 .git(폴더 또는 파일)이 있는 첫 폴더.
    public static string? FindRepoRoot(string directory)
    {
        for (var current = new DirectoryInfo(directory); current is not null; current = current.Parent)
        {
            var marker = Path.Combine(current.FullName, GitDirectory);
            if (Directory.Exists(marker) || File.Exists(marker))
            {
                return current.FullName;
            }
        }

        return null;
    }

    public static bool IsRepoRoot(string directory)
    {
        var marker = Path.Combine(directory, GitDirectory);
        return Directory.Exists(marker) || File.Exists(marker);
    }

    // 이 폴더 아래에서 git이 아는 파일(추적 중 + 무시하지 않은 새 파일) 중 패턴에 맞는 것. 경로는 이 폴더 기준 '/'다.
    public static async Task<IReadOnlyList<string>> ListFilesAsync(
        string directory,
        IReadOnlyList<string> patterns,
        CancellationToken token)
    {
        string[] arguments = ["ls-files", "-z", "--cached", "--others", "--exclude-standard", "--"];
        var result = await RunAsync(directory, [.. arguments, .. patterns], token);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"git ls-files가 실패했다: {result.Summarize(maxLines: 2)}");
        }

        return [.. result.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.Ordinal)];
    }

    public static async Task<string?> GetHeadAsync(string repoRoot, CancellationToken token)
    {
        var result = await RunAsync(repoRoot, ["rev-parse", "--verify", "--quiet", "HEAD"], token);
        return result.ExitCode == 0 ? result.Output.Trim() : null;
    }

    // 작업 트리에서 바뀌었거나 새로 생긴 파일(지운 파일은 뺀다). 스테이징 여부는 묻지 않는다.
    public static async Task<IReadOnlyList<string>> GetWorkingChangesAsync(string repoRoot, CancellationToken token)
    {
        string[] arguments = ["status", "--porcelain=v1", "-z", "-uall", "--no-renames"];
        var result = await RunAsync(repoRoot, arguments, token);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"git status가 실패했다: {result.Summarize(maxLines: 2)}");
        }

        return [.. result.Output
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Where(entry => entry.Length > StatusCodeLength && !entry.StartsWith(" D", StringComparison.Ordinal))
            .Where(entry => !entry.StartsWith("D ", StringComparison.Ordinal))
            .Select(entry => entry[StatusCodeLength..])
            .Distinct(StringComparer.Ordinal)];
    }

    // fromCommit 뒤 커밋들에서 더해지거나 바뀐 파일.
    public static async Task<IReadOnlyList<string>> GetCommittedChangesAsync(
        string repoRoot,
        string fromCommit,
        CancellationToken token)
    {
        string[] arguments = ["diff", "--name-only", "-z", "--no-renames", "--diff-filter=AM", fromCommit, "HEAD"];
        var result = await RunAsync(repoRoot, arguments, token);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"git diff가 실패했다: {result.Summarize(maxLines: 2)}");
        }

        return [.. result.Output.Split('\0', StringSplitOptions.RemoveEmptyEntries)];
    }

    // 커밋에 담긴 파일 내용. gitPath는 git 저장소 최상위 기준('/')이다. 그 커밋에 없으면 null이다.
    // 커밋에 있는데 읽지 못하면(시간 초과, 개체 손상) 새 파일로 오인하지 않게 InvalidOperationException을 던진다.
    public static async Task<string?> ShowFileAsync(
        string repoRoot,
        string commit,
        string gitPath,
        CancellationToken token)
    {
        var result = await RunAsync(repoRoot, ["show", $"{commit}:{gitPath}"], token);
        if (result.ExitCode == 0)
        {
            return result.Output;
        }

        // --full-tree: 경로를 작업 폴더(하위 폴더일 수 있다)가 아니라 저장소 최상위 기준으로 읽게 한다.
        var tree = await RunAsync(repoRoot, ["ls-tree", "--full-tree", "--name-only", commit, "--", gitPath], token);
        if (tree.ExitCode == 0 && tree.Output.Trim().Length == 0)
        {
            return null;
        }

        throw new InvalidOperationException($"git show가 실패했다: {result.Summarize(maxLines: 2)}");
    }

    public static async Task<bool> IsAncestorAsync(string repoRoot, string commit, CancellationToken token)
    {
        var result = await RunAsync(repoRoot, ["merge-base", "--is-ancestor", commit, "HEAD"], token);
        return result.ExitCode == 0;
    }

    // 두 커밋의 공통 조상. amend·rebase로 예전 커밋이 HEAD의 조상이 아니게 됐을 때 바뀐 커밋의 시작점으로 쓴다.
    public static async Task<string?> GetMergeBaseAsync(string repoRoot, string commit, CancellationToken token)
    {
        var result = await RunAsync(repoRoot, ["merge-base", commit, "HEAD"], token);
        return result.ExitCode == 0 ? result.Output.Trim() : null;
    }

    // 원격 추적 가지가 있으면 그것과 HEAD의 공통 조상(아직 push하지 않은 커밋의 시작점).
    public static async Task<string?> GetUpstreamBaseAsync(string repoRoot, CancellationToken token)
    {
        var result = await RunAsync(repoRoot, ["merge-base", "HEAD", "@{upstream}"], token);
        return result.ExitCode == 0 ? result.Output.Trim() : null;
    }

    private static Task<ProcessResult> RunAsync(string repoRoot, string[] arguments, CancellationToken token)
    {
        string[] commonArguments = ["-C", repoRoot, "-c", "core.quotepath=false"];
        return ProcessRunner.RunAsync("git", [.. commonArguments, .. arguments], repoRoot, s_timeout, token);
    }
}

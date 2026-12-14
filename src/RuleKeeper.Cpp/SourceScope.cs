using System.Collections.Concurrent;
using RuleKeeper.Core.Configuration;

namespace RuleKeeper.Cpp;

// 보고할 파일인지 정한다: 저장소 안, 제외 패턴 밖, (바뀐 파일만 볼 때는) 바뀐 파일. 경로는 저장소 기준 '/'로 바꾼다.
// 외부 헤더(시스템 헤더, vcpkg 등)는 저장소 밖이거나 제외 패턴에 걸려 빠진다.
internal sealed class SourceScope
{
    private static readonly StringComparison s_pathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private readonly string _repoRoot;
    private readonly IReadOnlyList<GlobPattern> _excludes;
    private readonly IReadOnlyList<GlobPattern> _testPaths;
    private readonly Dictionary<string, string>? _changedFiles;
    private readonly ConcurrentDictionary<string, string?> _reportPaths = new(StringComparer.Ordinal);

    public SourceScope(
        string repoRoot,
        IEnumerable<string> excludes,
        IEnumerable<string> testPaths,
        IReadOnlySet<string>? changedFiles)
    {
        _repoRoot = Path.GetFullPath(repoRoot).TrimEnd('\\', '/');
        _excludes = [.. excludes.Select(pattern => new GlobPattern(pattern))];
        _testPaths = [.. testPaths.Select(pattern => new GlobPattern(pattern))];
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        _changedFiles = changedFiles?.ToDictionary(file => file, file => file, comparer);
    }

    public string RepoRoot => _repoRoot;

    public bool IsChangedOnly => _changedFiles is not null;

    // 메시지 안의 저장소 절대 경로를 지운다. clang-tidy는 이름 없는 타입을 "(unnamed enum at <절대 경로>:3:1)"처럼 적는다.
    public string RemoveRepoRoot(string message)
    {
        var root = Path.TrimEndingDirectorySeparator(_repoRoot);
        return message
            .Replace(root + Path.DirectorySeparatorChar, string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace(root.Replace('\\', '/') + "/", string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    // 저장소 기준 상대 경로. 저장소 밖이면 null.
    public string? ToRelative(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        var fullPath = Path.GetFullPath(path);
        var isInside = fullPath.StartsWith(_repoRoot + Path.DirectorySeparatorChar, s_pathComparison) ||
            fullPath.StartsWith(_repoRoot + '/', s_pathComparison);
        return isInside ? fullPath[(_repoRoot.Length + 1)..].Replace('\\', '/') : null;
    }

    // 보고할 파일이면 저장소 기준 경로, 아니면 null.
    public string? ToReportPath(string path)
    {
        return _reportPaths.GetOrAdd(path, ComputeReportPath);
    }

    public bool IsExcluded(string relativePath)
    {
        return GlobPattern.IsAnyMatch(_excludes, relativePath);
    }

    public bool IsTestPath(string relativePath)
    {
        return GlobPattern.IsAnyMatch(_testPaths, relativePath);
    }

    public string ToFullPath(string relativePath)
    {
        return Path.GetFullPath(Path.Combine(_repoRoot, relativePath));
    }

    private string? ComputeReportPath(string path)
    {
        var relative = ToRelative(path);
        if (relative is null || IsExcluded(relative))
        {
            return null;
        }

        if (_changedFiles is null)
        {
            return relative;
        }

        // 바뀐 파일 목록(git)의 글자 모양을 그대로 쓴다. 그래야 core가 바뀐 파일의 위반으로 알아본다.
        return _changedFiles.GetValueOrDefault(relative);
    }
}

namespace RuleKeeper.CSharp;

internal static class RepoPaths
{
    // SARIF의 file:/// URI나 절대 경로를 저장소 기준 상대 경로('/')로 바꾼다.
    public static string ToRelative(string repoRoot, string? uriOrPath)
    {
        if (string.IsNullOrEmpty(uriOrPath))
        {
            return string.Empty;
        }

        var path = uriOrPath.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            ? new Uri(uriOrPath).LocalPath
            : uriOrPath;
        if (!Path.IsPathRooted(path))
        {
            return path.Replace('\\', '/');
        }

        return Path.GetRelativePath(repoRoot, path).Replace('\\', '/');
    }
}

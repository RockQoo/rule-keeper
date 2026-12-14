namespace RuleKeeper.Core.Baselines;

// 저장소 파일의 줄 내용을 읽는다. 파일마다 한 번만 읽는다.
public sealed class SourceLineReader
{
    private readonly string _repoRoot;
    private readonly Dictionary<string, string[]> _files = new(StringComparer.Ordinal);

    public SourceLineReader(string repoRoot)
    {
        _repoRoot = repoRoot;
    }

    // 1부터 센 줄 번호. 파일이나 줄이 없으면 빈 문자열이다.
    public string GetLine(string relativePath, Int32 line)
    {
        var lines = GetLines(relativePath);
        return line >= 1 && line <= lines.Length ? lines[line - 1] : string.Empty;
    }

    private string[] GetLines(string relativePath)
    {
        if (_files.TryGetValue(relativePath, out var cachedLines))
        {
            return cachedLines;
        }

        var fullPath = Path.Combine(_repoRoot, relativePath);
        var lines = File.Exists(fullPath) ? File.ReadAllLines(fullPath) : [];
        _files[relativePath] = lines;
        return lines;
    }
}

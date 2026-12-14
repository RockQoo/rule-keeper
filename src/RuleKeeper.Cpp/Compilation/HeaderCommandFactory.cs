using RuleKeeper.Core.SourceText;

namespace RuleKeeper.Cpp.Compilation;

// compile_commands.json에 없는 파일(헤더, 아직 프로젝트에 넣지 않은 새 소스)의 컴파일 명령을 가장 가까운 소스의
// 명령에서 빌려 만든다. 가까운 소스 = 폴더 경로가 가장 많이 겹치는 소스. 헤더는 C++로 읽게 하고,
// 그 소스가 맨 위에서 미리 컴파일된 헤더(pch.h 등)를 include하면 헤더에도 그것을 강제 include로 붙인다.
internal sealed class HeaderCommandFactory
{
    private readonly IReadOnlyList<CompileCommand> _sources;
    private readonly IReadOnlySet<string> _precompiledHeaders;

    public HeaderCommandFactory(IReadOnlyList<CompileCommand> sources, IEnumerable<string> precompiledHeaders)
    {
        _sources = sources;
        _precompiledHeaders = precompiledHeaders.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public CompileCommand? Create(string file, bool isHeader)
    {
        var sibling = FindNearest(file);
        if (sibling is null)
        {
            return null;
        }

        var command = sibling.WithFile(file);
        if (!isHeader)
        {
            return command;
        }

        var isPrecompiledHeader = _precompiledHeaders.Contains(Path.GetFileName(file));
        var forcedInclude = isPrecompiledHeader ? null : FindPrecompiledHeader(sibling);
        return ArgumentNormalizer.AsHeader(command, forcedInclude);
    }

    private CompileCommand? FindNearest(string file)
    {
        var folders = SplitFolders(file);
        CompileCommand? best = null;
        var bestScore = -1;
        foreach (var source in _sources)
        {
            var score = CountCommonFolders(folders, SplitFolders(source.File));
            if (score > bestScore)
            {
                best = source;
                bestScore = score;
            }
        }

        return best;
    }

    private static string[] SplitFolders(string file)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(file)) ?? string.Empty;
        return folder.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
    }

    private static Int32 CountCommonFolders(string[] leftFolders, string[] rightFolders)
    {
        var count = 0;
        while (count < leftFolders.Length && count < rightFolders.Length &&
            string.Equals(leftFolders[count], rightFolders[count], StringComparison.OrdinalIgnoreCase))
        {
            count++;
        }

        return count;
    }

    // 소스의 첫 #include가 미리 컴파일된 헤더면 그 파일의 절대 경로를 찾는다.
    private string? FindPrecompiledHeader(CompileCommand sibling)
    {
        var included = FindFirstInclude(sibling.File);
        if (included is null || !_precompiledHeaders.Contains(Path.GetFileName(included)))
        {
            return null;
        }

        var folders = new[] { Path.GetDirectoryName(sibling.File)! }
            .Concat(ArgumentNormalizer.GetIncludeFolders(sibling));
        return folders
            .Select(folder => Path.GetFullPath(Path.Combine(sibling.Directory, folder, included)))
            .FirstOrDefault(File.Exists);
    }

    public static string? FindFirstInclude(string file)
    {
        if (!File.Exists(file))
        {
            return null;
        }

        var text = File.ReadAllText(file);
        var tokens = CFamilyLexer.Tokenize(text).Where(token => !token.IsComment).ToList();
        for (var index = 0; index + 2 < tokens.Count; index++)
        {
            var isInclude = tokens[index].IsInDirective &&
                tokens[index].GetText(text) == "#" &&
                tokens[index + 1].GetText(text) == "include";
            if (isInclude)
            {
                return ReadIncludeName(text, tokens[index + 2]);
            }
        }

        return null;
    }

    private static string? ReadIncludeName(string text, SourceToken nameToken)
    {
        if (nameToken.Kind == SourceTokenKind.StringLiteral)
        {
            return nameToken.GetText(text).Trim('"');
        }

        var lineEnd = text.IndexOf('\n', nameToken.Start);
        var rest = text[nameToken.Start..(lineEnd < 0 ? text.Length : lineEnd)];
        var close = rest.IndexOf('>');
        return rest.StartsWith('<') && close > 0 ? rest[1..close] : null;
    }
}

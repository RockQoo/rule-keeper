using System.Text;
using System.Text.RegularExpressions;

namespace RuleKeeper.Core.Configuration;

// 경로 패턴. '**'는 폴더 여러 단계, '*'는 '/'를 뺀 글자 여러 개, '?'는 '/'를 뺀 글자 하나다.
// '/'가 없는 패턴("*.g.cs")은 어느 폴더에서나 파일 이름과 맞춘다. 경로는 저장소 기준이고 구분자는 '/'다.
public sealed class GlobPattern
{
    private readonly Regex _regex;

    public GlobPattern(string pattern)
    {
        Pattern = pattern;
        var normalized = pattern.Replace('\\', '/').TrimStart('/');
        if (!normalized.Contains('/', StringComparison.Ordinal))
        {
            normalized = "**/" + normalized;
        }

        var options = RegexOptions.CultureInvariant | (OperatingSystem.IsWindows() ? RegexOptions.IgnoreCase : 0);
        _regex = new Regex("^" + ToRegex(normalized) + "$", options);
    }

    public string Pattern { get; }

    public bool IsMatch(string relativePath)
    {
        return _regex.IsMatch(relativePath.Replace('\\', '/'));
    }

    public static bool IsAnyMatch(IEnumerable<GlobPattern> patterns, string relativePath)
    {
        return patterns.Any(pattern => pattern.IsMatch(relativePath));
    }

    private static string ToRegex(string pattern)
    {
        var builder = new StringBuilder();
        var index = 0;
        while (index < pattern.Length)
        {
            index += AppendToken(builder, pattern, index);
        }

        return builder.ToString();
    }

    private static Int32 AppendToken(StringBuilder builder, string pattern, Int32 index)
    {
        if (string.CompareOrdinal(pattern, index, "**/", 0, "**/".Length) == 0)
        {
            builder.Append("(?:.*/)?");
            return "**/".Length;
        }

        if (string.CompareOrdinal(pattern, index, "**", 0, "**".Length) == 0)
        {
            builder.Append(".*");
            return "**".Length;
        }

        var token = pattern[index] switch
        {
            '*' => "[^/]*",
            '?' => "[^/]",
            _ => Regex.Escape(pattern[index].ToString()),
        };
        builder.Append(token);
        return 1;
    }
}

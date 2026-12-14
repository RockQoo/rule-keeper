using System.Text;
using System.Text.RegularExpressions;

namespace RuleKeeper.Cpp.Tidy;

// rules/cpp.clang-tidy(기본값)에 rule-keeper.json의 cpp.clangTidy(checks, options)를 합쳐 clang-tidy 설정 파일을 만든다.
// 기본 파일은 정해 둔 모양만 읽는다: "Checks: >" 다음 들여쓴 줄들, "CheckOptions:" 다음 "  이름: '값'" 줄들,
// 그 밖의 맨 앞 "키: 값" 한 줄 항목은 그대로 옮긴다.
internal sealed partial class TidyConfig
{
    public const string FileName = "cpp.clang-tidy";

    private const string ChecksKey = "Checks";
    private const string CheckOptionsKey = "CheckOptions";

    private readonly List<string> _checks = [];
    private readonly Dictionary<string, string> _options = new(StringComparer.Ordinal);
    private readonly List<string> _otherLines = [];

    public IReadOnlyList<string> Checks => _checks;

    public IReadOnlyDictionary<string, string> Options => _options;

    public static TidyConfig Parse(string text)
    {
        var config = new TidyConfig();
        string? block = null;
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            if (line.TrimStart().StartsWith('#') || line.Trim().Length == 0)
            {
                continue;
            }

            block = line.StartsWith(' ') ? config.ReadIndented(block, line) : config.ReadTopLevel(line);
        }

        return config;
    }

    public void Apply(string? extraChecks, IReadOnlyDictionary<string, string> extraOptions)
    {
        if (extraChecks is not null)
        {
            _checks.AddRange(SplitChecks(extraChecks));
        }

        foreach (var (name, value) in extraOptions)
        {
            _options[name] = value;
        }
    }

    public string ToYaml()
    {
        var builder = new StringBuilder();
        builder.Append(ChecksKey).Append(": '").Append(string.Join(',', _checks)).AppendLine("'");
        foreach (var line in _otherLines)
        {
            builder.AppendLine(line);
        }

        builder.AppendLine(CheckOptionsKey + ":");
        foreach (var (name, value) in _options)
        {
            builder.Append("  ").Append(name).Append(": '").Append(value.Replace("'", "''")).AppendLine("'");
        }

        return builder.ToString();
    }

    private string? ReadTopLevel(string line)
    {
        if (line.StartsWith(ChecksKey + ":", StringComparison.Ordinal))
        {
            _checks.AddRange(SplitChecks(line[(ChecksKey.Length + 1)..].Trim().TrimStart('>', '|').Trim('\'', '"')));
            return ChecksKey;
        }

        if (line.StartsWith(CheckOptionsKey + ":", StringComparison.Ordinal))
        {
            return CheckOptionsKey;
        }

        _otherLines.Add(line);
        return null;
    }

    private string? ReadIndented(string? block, string line)
    {
        if (block == ChecksKey)
        {
            _checks.AddRange(SplitChecks(line));
        }
        else if (block == CheckOptionsKey)
        {
            var match = OptionLinePattern().Match(line);
            if (!match.Success)
            {
                throw new InvalidDataException($"{FileName}의 CheckOptions 줄을 읽지 못했다: {line.Trim()}");
            }

            _options[match.Groups["name"].Value] = match.Groups["value"].Value.Replace("''", "'");
        }

        return block;
    }

    private static IEnumerable<string> SplitChecks(string text)
    {
        return text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    [GeneratedRegex(@"^\s+(?<name>[\w.\-]+):\s*'(?<value>(?:[^']|'')*)'\s*$")]
    private static partial Regex OptionLinePattern();
}

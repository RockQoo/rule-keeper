using System.Text.RegularExpressions;
using RuleKeeper.Core.SourceText;

namespace RuleKeeper.Cpp.Text;

// clang-tidy와 같은 모양의 억제 주석을 rule-keeper 규칙(RKCPP)에도 쓴다.
// "// NOLINT(RKCPP011)"(그 줄), "// NOLINTNEXTLINE(...)"(다음 줄), "// NOLINTBEGIN(...)" ~ "// NOLINTEND(...)"(사이 줄).
// 괄호가 없으면 모든 규칙, 괄호 안은 쉼표로 나눈 규칙 이름이고 '*'를 쓸 수 있다.
internal sealed partial class NolintMap
{
    private readonly List<(Int32 FirstLine, Int32 LastLine, IReadOnlyList<Regex> Rules)> _ranges = [];

    public static NolintMap Parse(string text, IReadOnlyList<SourceToken> tokens)
    {
        var map = new NolintMap();
        var openBlocks = new Stack<(Int32 Line, IReadOnlyList<Regex> Rules)>();
        foreach (var token in tokens.Where(token => token.IsComment))
        {
            foreach (Match match in MarkerPattern().Matches(token.GetText(text)))
            {
                map.AddMarker(match, token.Line, openBlocks);
            }
        }

        return map;
    }

    public bool IsSuppressed(string ruleId, Int32 line)
    {
        return _ranges.Any(range =>
            line >= range.FirstLine && line <= range.LastLine && range.Rules.Any(rule => rule.IsMatch(ruleId)));
    }

    private void AddMarker(Match match, Int32 line, Stack<(Int32 Line, IReadOnlyList<Regex> Rules)> openBlocks)
    {
        var rules = ParseRules(match.Groups["rules"].Success ? match.Groups["rules"].Value : "*");
        switch (match.Groups["kind"].Value)
        {
            case "NEXTLINE":
                _ranges.Add((line + 1, line + 1, rules));
                break;
            case "BEGIN":
                openBlocks.Push((line, rules));
                break;
            case "END":
                if (openBlocks.TryPop(out var block))
                {
                    _ranges.Add((block.Line, line, block.Rules));
                }

                break;
            default:
                _ranges.Add((line, line, rules));
                break;
        }
    }

    private static List<Regex> ParseRules(string text)
    {
        return [.. text
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(rule => new Regex(
                "^" + Regex.Escape(rule).Replace(@"\*", ".*") + "$", RegexOptions.CultureInvariant))];
    }

    [GeneratedRegex(@"\bNOLINT(?<kind>NEXTLINE|BEGIN|END)?(\((?<rules>[^)]*)\))?")]
    private static partial Regex MarkerPattern();
}

using System.Text.RegularExpressions;
using RuleKeeper.Core.SourceText;

namespace RuleKeeper.Cpp.Text;

// clang-tidy와 같은 모양의 억제 주석을 rule-keeper 규칙(RKCPP)에도 쓴다.
// "// NOLINT(RKCPP011)"(그 줄), "// NOLINTNEXTLINE(...)"(다음 줄), "// NOLINTBEGIN(...)" ~ "// NOLINTEND(...)"(사이 줄).
// 괄호가 없으면 모든 규칙, 괄호 안은 쉼표로 나눈 규칙 이름이고 '*'를 쓸 수 있다.
// 표시 뒤의 글("// NOLINT(RKCPP011): 외부 API가 int를 요구한다"의 "외부 API가...")은 끈 이유로 Markers에 남긴다.
internal sealed partial class NolintMap
{
    public const string AllRules = "*";

    private readonly List<(Int32 FirstLine, Int32 LastLine, IReadOnlyList<Regex> Rules)> _ranges = [];
    private readonly List<NolintMarker> _markers = [];

    public IReadOnlyList<NolintMarker> Markers => _markers;

    public static NolintMap Parse(string text, IReadOnlyList<SourceToken> tokens)
    {
        var map = new NolintMap();
        var openBlocks = new Stack<(Int32 Line, IReadOnlyList<Regex> Rules)>();
        foreach (var token in tokens.Where(token => token.IsComment))
        {
            var comment = token.GetText(text);
            foreach (Match match in MarkerPattern().Matches(comment))
            {
                map.AddMarker(match, token.Line, openBlocks);
                map._markers.Add(CreateMarker(match, comment, token));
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

    // 표시가 있는 줄은 주석이 시작한 줄이 아니라 표시 글자가 있는 줄이다(여러 줄 블록 주석).
    private static NolintMarker CreateMarker(Match match, string comment, SourceToken token)
    {
        var line = token.Line + comment[..match.Index].Count(character => character == '\n');
        var rules = match.Groups["rules"].Success
            ? match.Groups["rules"].Value
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [AllRules];
        var rest = comment[(match.Index + match.Length)..];
        var end = rest.IndexOf('\n');
        rest = end < 0 ? rest : rest[..end];
        var reason = rest.Replace("*/", string.Empty).Trim().TrimStart(':', '-', ' ', '\t').Trim();
        var form = "NOLINT" + match.Groups["kind"].Value;
        return new NolintMarker(line, form, rules.Length == 0 ? [AllRules] : rules, reason);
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

// 억제 표시 하나. Form은 NOLINT, NOLINTNEXTLINE, NOLINTBEGIN, NOLINTEND. Reason은 표시 뒤의 글(없으면 빈 문자열).
internal sealed record NolintMarker(Int32 Line, string Form, IReadOnlyList<string> Rules, string Reason);

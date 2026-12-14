using System.Text.RegularExpressions;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.SourceText;

namespace RuleKeeper.Cpp.Text;

// RKCPP019: NOLINT로 rule-keeper가 보는 검사를 끌 때는 이유를 적는다("// NOLINT(검사): 이유").
// 이유가 있으면 Suppression으로 남겨 사람에게 알린다. NOLINTEND는 끄기를 닫을 뿐이라 이유를 요구하지 않는다.
// 대상: 괄호 없는 NOLINT(모든 검사), RKCPP 규칙, rule-keeper가 켠 clang-tidy 검사. 켜지 않은 검사를 끈 표시는 보지 않는다.
internal sealed class SuppressionScanner
{
    private const string OwnRulePrefix = "RKCPP";
    private const string EndForm = "NOLINTEND";

    private readonly IReadOnlyList<string> _enabledChecks;

    // enabledChecks: 설정이 실제로 켜는 clang-tidy 검사 이름("clang-tidy --list-checks"의 결과).
    // 와일드카드와 차례("-*,readability-*,-readability-magic-numbers")는 clang-tidy가 이미 풀어 둔 목록이다.
    public SuppressionScanner(IReadOnlyList<string> enabledChecks)
    {
        _enabledChecks = enabledChecks;
    }

    public void Scan(
        FindingFactory factory,
        FindingCollector collector,
        string text,
        IReadOnlyList<SourceToken> tokens,
        string path)
    {
        foreach (var marker in NolintMap.Parse(text, tokens).Markers.Where(marker => marker.Form != EndForm))
        {
            var checkedRules = marker.Rules.Where(IsChecked).ToList();
            if (checkedRules.Count == 0)
            {
                continue;
            }

            var ruleText = string.Join(", ", checkedRules);
            if (marker.Reason.Length == 0)
            {
                var message = $"{marker.Form}({ruleText})로 검사를 끄려면 이유를 적는다(// {marker.Form}(검사): 이유)";
                collector.Add(factory.Create(CppRuleIds.SuppressionReason, path, marker.Line, 1, message));
                continue;
            }

            collector.AddSuppression(
                new Suppression(path, marker.Line, checkedRules, marker.Reason, marker.Form, CppChecker.LanguageName));
        }
    }

    // NOLINT의 검사 이름(와일드카드 가능)이 켜진 검사 하나라도 끄면 대상이다.
    private bool IsChecked(string rule)
    {
        if (rule == NolintMap.AllRules || rule.StartsWith(OwnRulePrefix, StringComparison.Ordinal))
        {
            return true;
        }

        var pattern = ToRegex(rule);
        return _enabledChecks.Any(check => pattern.IsMatch(check));
    }

    private static Regex ToRegex(string glob)
    {
        return new Regex("^" + Regex.Escape(glob.Trim()).Replace(@"\*", ".*") + "$", RegexOptions.CultureInvariant);
    }
}

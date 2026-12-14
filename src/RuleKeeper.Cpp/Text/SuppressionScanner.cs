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

    private readonly IReadOnlyList<(Regex Pattern, bool IsEnabled)> _checkRules;
    private readonly IReadOnlyList<string> _enabledPatterns;

    // checks: clang-tidy 설정의 Checks 항목을 적힌 차례대로("-*", "readability-*", "-readability-magic-numbers").
    // clang-tidy처럼 뒤에 적힌 항목이 앞 항목을 이긴다.
    public SuppressionScanner(IReadOnlyList<string> checks)
    {
        _enabledPatterns = [.. checks.Where(check => !check.StartsWith('-'))];
        _checkRules = [.. checks.Select(check => check.StartsWith('-')
            ? (ToRegex(check[1..]), false)
            : (ToRegex(check), true))];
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

    private bool IsChecked(string rule)
    {
        if (rule == NolintMap.AllRules || rule.StartsWith(OwnRulePrefix, StringComparison.Ordinal))
        {
            return true;
        }

        if (!rule.Contains('*'))
        {
            return _checkRules.LastOrDefault(check => check.Pattern.IsMatch(rule)).IsEnabled;
        }

        // "readability-*"처럼 표시에도 '*'가 있으면 '*' 앞부분이 켠 검사 이름과 겹치는지만 본다.
        var rulePrefix = GetPrefix(rule);
        return _enabledPatterns.Select(GetPrefix).Any(patternPrefix =>
            patternPrefix.StartsWith(rulePrefix, StringComparison.Ordinal) ||
            rulePrefix.StartsWith(patternPrefix, StringComparison.Ordinal));
    }

    private static string GetPrefix(string glob)
    {
        var star = glob.IndexOf('*');
        return star < 0 ? glob : glob[..star];
    }

    private static Regex ToRegex(string glob)
    {
        return new Regex("^" + Regex.Escape(glob.Trim()).Replace(@"\*", ".*") + "$", RegexOptions.CultureInvariant);
    }
}

using RuleKeeper.Core.Checking;
using RuleKeeper.Core.SourceText;

namespace RuleKeeper.Cpp.Text;

// rule-keeper 규칙(RKCPP) 위반 중 NOLINT 주석으로 억제한 것을 뺀다. clang-tidy 검사는 clang-tidy가 이미 억제했다.
internal static class NolintFilter
{
    private const string OwnRulePrefix = "RKCPP";

    public static IReadOnlyList<Violation> Apply(SourceScope scope, IReadOnlyList<Violation> violations)
    {
        var maps = new Dictionary<string, NolintMap>(StringComparer.Ordinal);
        return [.. violations.Where(violation => !IsSuppressed(scope, maps, violation))];
    }

    private static bool IsSuppressed(SourceScope scope, Dictionary<string, NolintMap> maps, Violation violation)
    {
        // 이유 없는 NOLINT 위반은 그 NOLINT 자신이 끄지 못한다.
        if (!violation.RuleId.StartsWith(OwnRulePrefix, StringComparison.Ordinal) ||
            violation.RuleId == CppRuleIds.SuppressionReason)
        {
            return false;
        }

        if (!maps.TryGetValue(violation.Path, out var map))
        {
            var fullPath = scope.ToFullPath(violation.Path);
            var text = File.Exists(fullPath) ? File.ReadAllText(fullPath) : string.Empty;
            map = NolintMap.Parse(text, CFamilyLexer.Tokenize(text));
            maps[violation.Path] = map;
        }

        return map.IsSuppressed(violation.RuleId, violation.Line);
    }
}

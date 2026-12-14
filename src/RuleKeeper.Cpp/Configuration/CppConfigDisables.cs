using System.Text.Json;
using System.Text.RegularExpressions;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Cpp.Tidy;

namespace RuleKeeper.Cpp.Configuration;

// rule-keeper.json의 cpp 구역에서 검사를 끄거나 막지 않는 수준으로 낮춘 변경을 찾는다(막지 않고 사람에게 알린다):
// cpp.rules.severity를 none·info로 바꾼 규칙, cpp.rules.defaultTidySeverity를 info로 바꾼 것,
// cpp.clangTidy.checks에서 새로 꺼진 '-검사'(clang-tidy처럼 뒤에 적힌 항목이 이기므로 차례만 바꿔도 꺼진다).
internal static class CppConfigDisables
{
    private const string RulesKey = "rules";
    private const string SeverityKey = "severity";
    private const string DefaultTidySeverityKey = "defaultTidySeverity";
    private const string ClangTidyKey = "clangTidy";
    private const string ChecksKey = "checks";

    private static readonly HashSet<string> s_nonBlockingSeverities =
        new(["none", "info", "suggestion"], StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> Find(ConfigFileChange change)
    {
        if (change.Path != RuleKeeperConfig.FileName)
        {
            return [];
        }

        var oldSection = ConfigFileChange.ReadJsonProperty(change.OldText, CppOptions.SectionName);
        var newSection = ConfigFileChange.ReadJsonProperty(change.NewText, CppOptions.SectionName);
        var disables = FindSeverities(change.Path, oldSection, newSection);
        var oldDefault = ReadString(GetObject(oldSection, RulesKey), DefaultTidySeverityKey);
        var newDefault = ReadString(GetObject(newSection, RulesKey), DefaultTidySeverityKey);
        if (newDefault is not null && s_nonBlockingSeverities.Contains(newDefault) &&
            (oldDefault is null || !s_nonBlockingSeverities.Contains(oldDefault)))
        {
            disables.Add($"{change.Path}: cpp.rules.{DefaultTidySeverityKey} = {newDefault}");
        }

        disables.AddRange(FindTidyChecks(change, ReadChecks(oldSection), ReadChecks(newSection)));
        return disables;
    }

    // 기본 설정(rules/cpp.clang-tidy) 뒤에 프로젝트 checks를 붙인 실제 목록으로 따진다.
    // '-패턴'마다 그 패턴과 그 패턴이 덮는 켜는 항목(검사 이름)을 후보로 삼아, 지금 그 후보를 끈 것이 이 항목이고
    // 예전에는 꺼져 있지 않았으면 알린다. 와일드카드 문자열만 비교하면 '-*' 뒤에 켠 검사를 '-readability-*'로 끈 것을 놓친다.
    private static IEnumerable<string> FindTidyChecks(
        ConfigFileChange change,
        string[] oldUserChecks,
        string[] newUserChecks)
    {
        var baseChecks = ReadBaseChecks(change.ToolRoot);
        var oldChecks = baseChecks.Concat(oldUserChecks).ToList();
        var newChecks = baseChecks.Concat(newUserChecks).ToList();
        var enabledNames = oldChecks.Concat(newChecks)
            .Where(check => !check.StartsWith('-'))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        return newUserChecks
            .Where(check => check.StartsWith('-'))
            .Distinct(StringComparer.Ordinal)
            .Where(check =>
            {
                var pattern = ToRegex(check[1..]);
                var candidates = enabledNames.Where(name => pattern.IsMatch(name)).Append(check[1..]);
                return candidates.Any(name =>
                    FindLast(newChecks, name) == check && FindLast(oldChecks, name)?.StartsWith('-') != true);
            })
            .Select(check => $"{change.Path}: cpp.clangTidy.checks에서 '{check}'로 검사를 껐다");
    }

    private static IReadOnlyList<string> ReadBaseChecks(string toolRoot)
    {
        var path = Path.Combine(CppToolFiles.GetRulesFolder(toolRoot), TidyConfig.FileName);
        return File.Exists(path) ? TidyConfig.Parse(File.ReadAllText(path)).Checks : [];
    }

    private static List<string> FindSeverities(string path, JsonElement? oldSection, JsonElement? newSection)
    {
        var disables = new List<string>();
        var oldSeverities = ReadSeverities(oldSection);
        foreach (var (ruleId, severity) in ReadSeverities(newSection))
        {
            var isChanged = !oldSeverities.TryGetValue(ruleId, out var oldSeverity) ||
                !s_nonBlockingSeverities.Contains(oldSeverity);
            if (isChanged && s_nonBlockingSeverities.Contains(severity))
            {
                disables.Add($"{path}: cpp.rules.severity.{ruleId} = {severity}");
            }
        }

        return disables;
    }

    private static Dictionary<string, string> ReadSeverities(JsonElement? section)
    {
        var severities = new Dictionary<string, string>(StringComparer.Ordinal);
        if (GetObject(GetObject(section, RulesKey), SeverityKey) is { } values)
        {
            var properties = values.EnumerateObject().Where(item => item.Value.ValueKind == JsonValueKind.String);
            foreach (var property in properties)
            {
                severities[property.Name] = property.Value.GetString()!;
            }
        }

        return severities;
    }

    private static string[] ReadChecks(JsonElement? section)
    {
        var checks = ReadString(GetObject(section, ClangTidyKey), ChecksKey) ?? string.Empty;
        return checks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    // 목록에서 이 검사(이름이나 '*' 패턴)를 마지막으로 맞춘 항목. 없으면 null.
    private static string? FindLast(IReadOnlyList<string> checks, string target)
    {
        return checks.LastOrDefault(check => ToRegex(check.TrimStart('-')).IsMatch(target));
    }

    private static Regex ToRegex(string glob)
    {
        return new Regex("^" + Regex.Escape(glob).Replace(@"\*", ".*") + "$", RegexOptions.CultureInvariant);
    }

    private static JsonElement? GetObject(JsonElement? element, string key)
    {
        return element is { ValueKind: JsonValueKind.Object } value &&
            value.TryGetProperty(key, out var property) && property.ValueKind == JsonValueKind.Object
            ? property
            : null;
    }

    private static string? ReadString(JsonElement? element, string key)
    {
        return element is { ValueKind: JsonValueKind.Object } value &&
            value.TryGetProperty(key, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }
}

using System.Text.Json;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;

namespace RuleKeeper.Cpp.Configuration;

// rule-keeper.json의 cpp 구역에서 검사를 끄거나 막지 않는 수준으로 낮춘 변경을 찾는다(막지 않고 사람에게 알린다):
// cpp.rules.severity를 none·info로 바꾼 규칙, cpp.rules.defaultTidySeverity를 info로 바꾼 것,
// cpp.clangTidy.checks에 새로 넣은 '-검사'.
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

        var oldChecks = ReadDisabledChecks(oldSection).ToHashSet(StringComparer.Ordinal);
        disables.AddRange(ReadDisabledChecks(newSection)
            .Where(check => !oldChecks.Contains(check))
            .Select(check => $"{change.Path}: cpp.clangTidy.checks에 '{check}'를 넣었다"));
        return disables;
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

    private static IEnumerable<string> ReadDisabledChecks(JsonElement? section)
    {
        var checks = ReadString(GetObject(section, ClangTidyKey), ChecksKey) ?? string.Empty;
        return checks.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(check => check.StartsWith('-'));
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

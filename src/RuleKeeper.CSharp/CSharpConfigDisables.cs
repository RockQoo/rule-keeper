using System.Text.Json;
using System.Text.RegularExpressions;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;

namespace RuleKeeper.CSharp;

// 설정 파일로 C# 규칙을 끄거나 막지 않는 수준으로 낮춘 변경을 찾는다(막지 않고 사람에게 알린다).
// - .editorconfig, *.globalconfig: dotnet_diagnostic.<ID>.severity, dotnet_analyzer_diagnostic(.category-*).severity를
//   none, silent, suggestion으로 새로 정했거나 낮춘 줄. ID는 rule-keeper가 보고하는 규칙만 본다.
//   끈 곳 기록(RKCS901)은 원래 info라 none, silent로 낮춘 줄을 본다(끄면 끈 곳 알림이 사라진다).
//   generated_code = true를 새로 둔 구역(분석기가 그 파일을 생성 코드로 보고 검사하지 않는다).
// - 프로젝트 파일(.csproj, .props, .targets): NoWarn에 새로 넣은 rule-keeper 규칙.
// - rule-keeper.json: csharp.formatCheck를 false로 바꾼 것.
internal static partial class CSharpConfigDisables
{
    private const string FormatCheckKey = "formatCheck";
    private const string GeneratedCodeKey = "generated_code";

    private static readonly string[] s_severityLevels = ["none", "silent", "suggestion", "warning", "error"];

    private static readonly HashSet<string> s_projectExtensions =
        new([".csproj", ".props", ".targets"], StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> Find(ConfigFileChange change)
    {
        var name = change.FileName;
        if (name.Equals(".editorconfig", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith(".globalconfig", StringComparison.OrdinalIgnoreCase))
        {
            return FindInEditorConfig(change, ReadRuleIds(change.ToolRoot));
        }

        if (s_projectExtensions.Contains(Path.GetExtension(name)))
        {
            return FindInProject(change, ReadRuleIds(change.ToolRoot));
        }

        return change.Path == RuleKeeperConfig.FileName ? FindInConfig(change) : [];
    }

    private static HashSet<string> ReadRuleIds(string toolRoot)
    {
        var globalConfig = ToolFiles.From(toolRoot).GlobalConfigPath;
        var builtInRuleIds = File.Exists(globalConfig) ? CSharpRuleSet.ReadBuiltInRuleIds(globalConfig) : [];
        var ruleIds = new HashSet<string>(CSharpRuleSet.OwnRuleIds, StringComparer.OrdinalIgnoreCase)
        {
            CSharpRuleSet.SuppressionRecordRuleId,
        };
        ruleIds.UnionWith(builtInRuleIds);
        return ruleIds;
    }

    private static List<string> FindInEditorConfig(ConfigFileChange change, HashSet<string> ruleIds)
    {
        var oldValues = ReadSeverities(change.OldText);
        var disables = new List<string>();
        foreach (var ((section, lookupKey), (key, value)) in ReadSeverities(change.NewText))
        {
            var isLowered = !oldValues.TryGetValue((section, lookupKey), out var oldValue) ||
                Rank(oldValue.Value) > Rank(value);
            if (isLowered && Rank(value) < GetBlockingRank(key) && IsReportedKey(key, ruleIds))
            {
                disables.Add($"{change.Path}: {FormatSection(section)}{key} = {value}");
            }
        }

        var oldGeneratedSections = ReadGeneratedSections(change.OldText);
        disables.AddRange(ReadGeneratedSections(change.NewText)
            .Where(section => !oldGeneratedSections.Contains(section))
            .Select(section => $"{change.Path}: {FormatSection(section)}{GeneratedCodeKey} = true(그 파일은 검사하지 않는다)"));
        return disables;
    }

    private static string FormatSection(string section)
    {
        return section.Length == 0 ? string.Empty : $"[{section}] ";
    }

    // 이보다 낮추면 알린다: 막는 규칙은 warning, 끈 곳 기록(RKCS901, 원래 info)은 suggestion.
    private static Int32 GetBlockingRank(string key)
    {
        var isRecordRule = key.Contains(CSharpRuleSet.SuppressionRecordRuleId, StringComparison.OrdinalIgnoreCase);
        return Rank(isRecordRule ? "suggestion" : "warning");
    }

    // generated_code의 마지막 값이 true인 구역 이름들(한 구역에 여러 번 적으면 뒤의 값이 이긴다).
    private static HashSet<string> ReadGeneratedSections(string? text)
    {
        var values = new Dictionary<string, bool>(StringComparer.Ordinal);
        var section = string.Empty;
        foreach (var rawLine in (text ?? string.Empty).Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                section = line[1..^1];
            }
            else if (GeneratedCodeRegex().Match(line) is { Success: true } match)
            {
                values[section] = match.Groups["value"].Value.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
        }

        return [.. values.Where(pair => pair.Value).Select(pair => pair.Key)];
    }

    // dotnet_analyzer_diagnostic.severity는 모든 분석기 규칙(RKCS 포함)을 바꾼다.
    private static bool IsReportedKey(string key, HashSet<string> ruleIds)
    {
        var match = DiagnosticKeyRegex().Match(key);
        return match.Success ? ruleIds.Contains(match.Groups["id"].Value) : key.StartsWith(
            "dotnet_analyzer_diagnostic.", StringComparison.OrdinalIgnoreCase);
    }

    // (구역, 소문자 키) → (적힌 키, 소문자 값). 구역 이름은 [ ] 안의 글자다(파일 맨 위는 빈 문자열).
    private static Dictionary<(string Section, string Key), (string Key, string Value)> ReadSeverities(string? text)
    {
        var values = new Dictionary<(string, string), (string, string)>();
        var section = string.Empty;
        foreach (var rawLine in (text ?? string.Empty).Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                section = line[1..^1];
                continue;
            }

            var match = SeverityLineRegex().Match(line);
            if (match.Success)
            {
                var key = match.Groups["key"].Value;
                values[(section, key.ToLowerInvariant())] = (key, match.Groups["value"].Value.ToLowerInvariant());
            }
        }

        return values;
    }

    // 낮은 것부터. 모르는 값은 none과 같게 본다.
    private static Int32 Rank(string severity)
    {
        var name = severity switch
        {
            "default" => "warning",
            "info" => "suggestion",
            "hidden" => "silent",
            _ => severity,
        };
        return Math.Max(0, Array.IndexOf(s_severityLevels, name));
    }

    private static List<string> FindInProject(ConfigFileChange change, HashSet<string> ruleIds)
    {
        var oldIds = ReadNoWarn(change.OldText);
        return [.. ReadNoWarn(change.NewText)
            .Where(id => ruleIds.Contains(id) && !oldIds.Contains(id))
            .Select(id => $"{change.Path}: NoWarn에 {id}를 넣었다")];
    }

    private static HashSet<string> ReadNoWarn(string? text)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in NoWarnRegex().Matches(text ?? string.Empty))
        {
            var values = match.Groups["ids"].Value.Split([';', ','], StringSplitOptions.RemoveEmptyEntries);
            ids.UnionWith(values.Select(value => value.Trim()).Where(value => !value.StartsWith('$')));
        }

        return ids;
    }

    private static List<string> FindInConfig(ConfigFileChange change)
    {
        var isOldOn = IsFormatCheckOn(ConfigFileChange.ReadJsonProperty(change.OldText, CSharpChecker.LanguageName));
        var isNewOn = IsFormatCheckOn(ConfigFileChange.ReadJsonProperty(change.NewText, CSharpChecker.LanguageName));
        return isOldOn && !isNewOn ? [$"{change.Path}: csharp.{FormatCheckKey}를 false로 바꿨다(공백 서식 검사를 껐다)"] : [];
    }

    // 키가 없으면 기본값(켬)이다. 구역이 없으면 C# 검사를 하지 않으므로 끈 것으로 보지 않는다.
    private static bool IsFormatCheckOn(JsonElement? section)
    {
        if (section is not { ValueKind: JsonValueKind.Object } value)
        {
            return false;
        }

        var hasValue = value.TryGetProperty(FormatCheckKey, out var formatCheck);
        return !hasValue || formatCheck.ValueKind != JsonValueKind.False;
    }

    [GeneratedRegex(@"^(?<key>dotnet_(?:diagnostic|analyzer_diagnostic)\.[^\s=]*severity)\s*=\s*(?<value>\w+)",
        RegexOptions.IgnoreCase)]
    private static partial Regex SeverityLineRegex();

    [GeneratedRegex(@"^dotnet_diagnostic\.(?<id>[^.\s]+)\.severity$", RegexOptions.IgnoreCase)]
    private static partial Regex DiagnosticKeyRegex();

    [GeneratedRegex(@"^generated_code\s*=\s*(?<value>\w+)", RegexOptions.IgnoreCase)]
    private static partial Regex GeneratedCodeRegex();

    [GeneratedRegex(@"<NoWarn[^>]*>(?<ids>[^<]*)</NoWarn>", RegexOptions.IgnoreCase)]
    private static partial Regex NoWarnRegex();
}

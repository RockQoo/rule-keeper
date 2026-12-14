using System.Text.Json;

namespace RuleKeeper.CSharp;

// 컴파일러가 ErrorLog로 쓴 SARIF 2.1에서 결과와 규칙 목록을 읽는다.
internal static class SarifReader
{
    private const string PolicySeverityProperty = "policySeverity";

    public static SarifLog? Read(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var runs = document.RootElement.GetProperty("runs").EnumerateArray().ToList();
            var ruleIds = runs.SelectMany(ReadRuleIds).ToHashSet(StringComparer.Ordinal);
            var results = runs.SelectMany(ReadResults).ToList();
            return new SarifLog(ruleIds, results);
        }
        catch (Exception exception)
            when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    private static IEnumerable<string> ReadRuleIds(JsonElement run)
    {
        if (!run.TryGetProperty("tool", out var tool) ||
            !tool.TryGetProperty("driver", out var driver) ||
            !driver.TryGetProperty("rules", out var rules))
        {
            return [];
        }

        return rules.EnumerateArray()
            .Select(rule => rule.TryGetProperty("id", out var id) ? id.GetString() : null)
            .OfType<string>()
            .ToList();
    }

    private static IEnumerable<SarifResult> ReadResults(JsonElement run)
    {
        if (!run.TryGetProperty("results", out var results))
        {
            return [];
        }

        return results.EnumerateArray().Select(ReadResult).ToList();
    }

    private static SarifResult ReadResult(JsonElement result)
    {
        var location = ReadLocation(result);
        var properties = ReadCustomProperties(result);
        return new SarifResult(
            GetString(result, "ruleId") ?? string.Empty,
            GetString(result, "level") ?? "warning",
            properties.GetValueOrDefault(PolicySeverityProperty),
            location.Uri,
            location.Line,
            location.Column,
            result.TryGetProperty("message", out var message) ? GetString(message, "text") ?? "" : "",
            result.TryGetProperty("suppressions", out var suppressions) && suppressions.GetArrayLength() > 0)
        {
            Properties = properties,
        };
    }

    private static (string? Uri, Int32 Line, Int32 Column) ReadLocation(JsonElement result)
    {
        if (!result.TryGetProperty("locations", out var locations) || locations.GetArrayLength() == 0 ||
            !locations[0].TryGetProperty("physicalLocation", out var physical))
        {
            return (null, 0, 0);
        }

        var uri = physical.TryGetProperty("artifactLocation", out var artifact) ? GetString(artifact, "uri") : null;
        if (!physical.TryGetProperty("region", out var region))
        {
            return (uri, 0, 0);
        }

        return (uri, GetInt(region, "startLine"), GetInt(region, "startColumn"));
    }

    // 분석기가 진단에 붙인 속성(Diagnostic.Properties).
    private static Dictionary<string, string> ReadCustomProperties(JsonElement result)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (!result.TryGetProperty("properties", out var properties) ||
            !properties.TryGetProperty("customProperties", out var custom) ||
            custom.ValueKind != JsonValueKind.Object)
        {
            return values;
        }

        foreach (var property in custom.EnumerateObject().Where(item => item.Value.ValueKind == JsonValueKind.String))
        {
            values[property.Name] = property.Value.GetString()!;
        }

        return values;
    }

    private static string? GetString(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static Int32 GetInt(JsonElement element, string name)
    {
        var isNumber = element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number;
        return isNumber && value.TryGetInt32(out var number) ? number : 0;
    }
}

internal sealed record SarifLog(IReadOnlySet<string> RuleIds, IReadOnlyList<SarifResult> Results);

internal sealed record SarifResult(
    string RuleId,
    string Level,
    string? PolicySeverity,
    string? Uri,
    Int32 Line,
    Int32 Column,
    string Message,
    bool IsSuppressed)
{
    public IReadOnlyDictionary<string, string> Properties { get; init; } = new Dictionary<string, string>();
}

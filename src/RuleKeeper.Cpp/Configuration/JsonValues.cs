using System.Text.Json;
using RuleKeeper.Core.Configuration;

namespace RuleKeeper.Cpp.Configuration;

// rule-keeper.json·rules/cpp.json 값 읽기. 모양이 틀리면 ConfigException(종료 코드 2)이다.
internal static class JsonValues
{
    public static void EnsureKnownKeys(JsonElement section, string sectionName, IReadOnlySet<string> knownKeys)
    {
        foreach (var property in section.EnumerateObject())
        {
            if (!knownKeys.Contains(property.Name))
            {
                var known = string.Join(", ", knownKeys.Order(StringComparer.Ordinal));
                throw new ConfigException($"{sectionName}에 모르는 키 '{property.Name}'가 있다(아는 키: {known})");
            }
        }
    }

    public static IReadOnlyList<string>? ReadStrings(JsonElement section, string key, string sectionName)
    {
        if (!section.TryGetProperty(key, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            return [value.GetString()!];
        }

        if (value.ValueKind != JsonValueKind.Array ||
            value.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String))
        {
            throw new ConfigException($"{sectionName}.{key}는 문자열 배열이어야 한다");
        }

        return [.. value.EnumerateArray().Select(item => item.GetString()!)];
    }

    public static string? ReadString(JsonElement section, string key, string sectionName)
    {
        if (!section.TryGetProperty(key, out var value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new ConfigException($"{sectionName}.{key}는 빈 칸이 아닌 문자열이어야 한다");
        }

        return value.GetString();
    }

    public static Int32? ReadPositiveInt(JsonElement section, string key, string sectionName)
    {
        if (!section.TryGetProperty(key, out var value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number) || number < 1)
        {
            throw new ConfigException($"{sectionName}.{key}는 1 이상의 정수여야 한다");
        }

        return number;
    }

    public static IReadOnlyDictionary<string, string>? ReadStringMap(
        JsonElement section,
        string key,
        string sectionName)
    {
        if (!section.TryGetProperty(key, out var value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Object ||
            value.EnumerateObject().Any(property => property.Value.ValueKind != JsonValueKind.String))
        {
            throw new ConfigException($"{sectionName}.{key}는 값이 문자열인 객체여야 한다");
        }

        return value.EnumerateObject().ToDictionary(
            property => property.Name,
            property => property.Value.GetString()!,
            StringComparer.Ordinal);
    }

    public static JsonElement? ReadObject(JsonElement section, string key, string sectionName)
    {
        if (!section.TryGetProperty(key, out var value))
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new ConfigException($"{sectionName}.{key}는 객체여야 한다");
        }

        return value;
    }
}

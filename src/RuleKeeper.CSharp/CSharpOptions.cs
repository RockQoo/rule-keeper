using System.Text.Json;
using RuleKeeper.Core.Configuration;

namespace RuleKeeper.CSharp;

// rule-keeper.json의 "csharp" 구역.
//
// "csharp": {
//   "targets": ["Server/Server.slnx", "Tools/Bot/Bot.csproj"],  // 없으면 최상위의 .sln/.slnx(하나), 그다음 .csproj(하나)
//   "configuration": "Debug",                                     // 검사 빌드의 구성
//   "formatCheck": false                                          // dotnet format whitespace 검사(기본 켬)
// }
internal sealed class CSharpOptions
{
    private const string TargetsKey = "targets";
    private const string ConfigurationKey = "configuration";
    private const string FormatCheckKey = "formatCheck";
    private const string DefaultConfiguration = "Debug";

    public IReadOnlyList<string> Targets { get; private init; } = [];

    public string Configuration { get; private init; } = DefaultConfiguration;

    // 기본으로 켠다. 서식 기준은 대상 .editorconfig이고, 거기 없는 값은 MS 기본 서식(.NET 서식 옵션의 기본값)이다.
    public bool IsFormatCheckEnabled { get; private init; } = true;

    public static CSharpOptions Parse(JsonElement section)
    {
        if (section.ValueKind != JsonValueKind.Object)
        {
            return new CSharpOptions();
        }

        foreach (var property in section.EnumerateObject())
        {
            if (property.Name is not (TargetsKey or ConfigurationKey or FormatCheckKey))
            {
                throw new ConfigException($"csharp 구역에 모르는 키 '{property.Name}'가 있다");
            }
        }

        return new CSharpOptions
        {
            Targets = ReadTargets(section),
            Configuration = ReadConfiguration(section),
            IsFormatCheckEnabled = IsFormatCheckOn(section),
        };
    }

    private static List<string> ReadTargets(JsonElement section)
    {
        if (!section.TryGetProperty(TargetsKey, out var value))
        {
            return [];
        }

        if (value.ValueKind != JsonValueKind.Array ||
            value.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String))
        {
            throw new ConfigException("csharp.targets는 문자열 배열이어야 한다");
        }

        return [.. value.EnumerateArray().Select(item => item.GetString()!)];
    }

    private static string ReadConfiguration(JsonElement section)
    {
        if (!section.TryGetProperty(ConfigurationKey, out var value))
        {
            return DefaultConfiguration;
        }

        var text = value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        var isName = !string.IsNullOrWhiteSpace(text) &&
            text.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');
        if (!isName)
        {
            throw new ConfigException("csharp.configuration은 Debug, Release 같은 구성 이름이어야 한다");
        }

        return text!;
    }

    private static bool IsFormatCheckOn(JsonElement section)
    {
        if (!section.TryGetProperty(FormatCheckKey, out var value))
        {
            return true;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => throw new ConfigException("csharp.formatCheck는 true나 false여야 한다"),
        };
    }
}

using System.Text.Json;

namespace RuleKeeper.Core.Configuration;

// 대상 저장소 최상위의 rule-keeper.json. 이 파일이 있어야 검사한다(opt-in).
//
// {
//   "languages": ["csharp"],          // 없으면 아래 언어 구역이 있는 언어를 모두 켠다
//   "exclude": ["**/Gen/**"],         // 보고하지 않을 경로(저장소 기준, '/')
//   "timeoutSeconds": 600,            // 언어 하나의 검사 시간 상한
//   "csharp": { ... }                 // 언어 구역. 내용은 그 언어 검사기가 읽는다
// }
public sealed class RuleKeeperConfig
{
    public const string FileName = "rule-keeper.json";
    public const Int32 DefaultTimeoutSeconds = 600;

    private const string LanguagesKey = "languages";
    private const string ExcludeKey = "exclude";
    private const string TimeoutKey = "timeoutSeconds";
    private const string SchemaKey = "$schema";
    private const Int32 MaxTimeoutSeconds = 86400;

    private static readonly JsonDocumentOptions s_documentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private readonly Dictionary<string, JsonElement> _sections;

    private RuleKeeperConfig(
        IReadOnlyList<string> languages,
        IReadOnlyList<string> excludes,
        TimeSpan timeout,
        Dictionary<string, JsonElement> sections)
    {
        Languages = languages;
        Excludes = excludes;
        Timeout = timeout;
        _sections = sections;
    }

    public IReadOnlyList<string> Languages { get; }

    public IReadOnlyList<string> Excludes { get; }

    public TimeSpan Timeout { get; }

    public static bool Exists(string repoRoot)
    {
        return File.Exists(Path.Combine(repoRoot, FileName));
    }

    public JsonElement GetSection(string language)
    {
        return _sections.TryGetValue(language, out var section) ? section : default;
    }

    public static RuleKeeperConfig Load(string repoRoot, IReadOnlyCollection<string> knownLanguages)
    {
        var path = Path.Combine(repoRoot, FileName);
        if (!File.Exists(path))
        {
            throw new ConfigException($"{FileName}이 없다: {path}");
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path), s_documentOptions);
            return Parse(document.RootElement.Clone(), knownLanguages);
        }
        catch (JsonException exception)
        {
            throw new ConfigException($"{FileName}을 JSON으로 읽지 못했다: {exception.Message}", exception);
        }
    }

    public static RuleKeeperConfig Parse(JsonElement root, IReadOnlyCollection<string> knownLanguages)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new ConfigException($"{FileName}의 최상위는 객체여야 한다");
        }

        var sections = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in root.EnumerateObject())
        {
            ValidateKey(property, knownLanguages, sections);
        }

        var languages = ReadLanguages(root, knownLanguages, sections);
        var excludes = ReadStrings(root, ExcludeKey);
        var timeout = TimeSpan.FromSeconds(ReadTimeoutSeconds(root));
        return new RuleKeeperConfig(languages, excludes, timeout, sections);
    }

    private static void ValidateKey(
        JsonProperty property,
        IReadOnlyCollection<string> knownLanguages,
        Dictionary<string, JsonElement> sections)
    {
        if (property.Name is LanguagesKey or ExcludeKey or TimeoutKey or SchemaKey)
        {
            return;
        }

        if (!knownLanguages.Contains(property.Name))
        {
            var known = string.Join(", ", knownLanguages);
            throw new ConfigException($"{FileName}에 모르는 키 '{property.Name}'가 있다(언어 구역: {known})");
        }

        if (property.Value.ValueKind != JsonValueKind.Object)
        {
            throw new ConfigException($"{FileName}의 '{property.Name}' 구역은 객체여야 한다");
        }

        sections[property.Name] = property.Value;
    }

    private static List<string> ReadLanguages(
        JsonElement root,
        IReadOnlyCollection<string> knownLanguages,
        Dictionary<string, JsonElement> sections)
    {
        if (!root.TryGetProperty(LanguagesKey, out _))
        {
            return [.. knownLanguages.Where(sections.ContainsKey)];
        }

        var languages = ReadStrings(root, LanguagesKey);
        var unknown = languages.FirstOrDefault(language => !knownLanguages.Contains(language));
        if (unknown is not null)
        {
            throw new ConfigException($"{FileName}의 languages에 모르는 언어 '{unknown}'가 있다");
        }

        return languages;
    }

    private static List<string> ReadStrings(JsonElement root, string key)
    {
        if (!root.TryGetProperty(key, out var value))
        {
            return [];
        }

        if (value.ValueKind != JsonValueKind.Array ||
            value.EnumerateArray().Any(item => item.ValueKind != JsonValueKind.String))
        {
            throw new ConfigException($"{FileName}의 '{key}'는 문자열 배열이어야 한다");
        }

        return [.. value.EnumerateArray().Select(item => item.GetString()!)];
    }

    private static Int32 ReadTimeoutSeconds(JsonElement root)
    {
        if (!root.TryGetProperty(TimeoutKey, out var value))
        {
            return DefaultTimeoutSeconds;
        }

        if (value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt32(out var seconds) || seconds < 1 || seconds > MaxTimeoutSeconds)
        {
            throw new ConfigException($"{FileName}의 '{TimeoutKey}'는 1~{MaxTimeoutSeconds} 정수여야 한다");
        }

        return seconds;
    }
}

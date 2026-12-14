using System.Text.Json;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;

namespace RuleKeeper.Cpp.Configuration;

public sealed record LineLimits(Int32 Warning, Int32 Error);

// C++ 규칙 값. 기본값은 rules/cpp.json 한 곳에만 있고, 대상 저장소는 rule-keeper.json의 cpp.rules에
// 다른 값만 적는다. 목록과 숫자는 통째로 바뀌고, severity는 규칙 ID마다 합친다.
internal sealed record CppSettings
{
    public const string FileName = "cpp.json";

    private const string SeverityKey = "severity";
    private const string DefaultTidySeverityKey = "defaultTidySeverity";
    private const string FunctionLinesKey = "functionLines";
    private const string TypeLinesKey = "typeLines";
    private const string FileLinesKey = "fileLines";
    private const string MaxLineLengthKey = "maxLineLength";
    private const string BooleanPrefixesKey = "booleanPrefixes";
    private const string BooleanFunctionPrefixesKey = "booleanFunctionPrefixes";
    private const string CommentMarkersKey = "commentMarkers";
    private const string PrecompiledHeadersKey = "precompiledHeaders";
    private const string TestPathsKey = "testPaths";
    private const string SkipInTestsKey = "skipInTests";
    private const string IntegerExemptFunctionsKey = "integerExemptFunctions";
    private const string StlNamesKey = "stlNames";

    private static readonly HashSet<string> s_knownKeys =
    [
        SeverityKey, DefaultTidySeverityKey, FunctionLinesKey, TypeLinesKey, FileLinesKey, MaxLineLengthKey,
        BooleanPrefixesKey, BooleanFunctionPrefixesKey, CommentMarkersKey, PrecompiledHeadersKey, TestPathsKey,
        SkipInTestsKey, IntegerExemptFunctionsKey, StlNamesKey,
    ];

    public IReadOnlyDictionary<string, Severity?> Severities { get; init; } = new Dictionary<string, Severity?>();

    public Severity DefaultTidySeverity { get; init; } = Severity.Warning;

    public LineLimits FunctionLines { get; init; } = new(0, 0);

    public LineLimits TypeLines { get; init; } = new(0, 0);

    public LineLimits FileLines { get; init; } = new(0, 0);

    public Int32 MaxLineLength { get; init; }

    public IReadOnlyList<string> BooleanPrefixes { get; init; } = [];

    public IReadOnlyList<string> BooleanFunctionPrefixes { get; init; } = [];

    public IReadOnlyList<string> CommentMarkers { get; init; } = [];

    public IReadOnlyList<string> PrecompiledHeaders { get; init; } = [];

    public IReadOnlyList<string> TestPaths { get; init; } = [];

    public IReadOnlyList<string> SkipInTests { get; init; } = [];

    public IReadOnlyList<string> IntegerExemptFunctions { get; init; } = [];

    public IReadOnlyList<string> StlNames { get; init; } = [];

    public static CppSettings Load(string rulesFolder, JsonElement? overrides)
    {
        var path = Path.Combine(rulesFolder, FileName);
        if (!File.Exists(path))
        {
            throw new ConfigException($"rule-keeper 설치가 불완전하다(파일 없음): {path}");
        }

        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var settings = new CppSettings().Apply(document.RootElement, "rules/" + FileName);
        return overrides is { } section ? settings.Apply(section, "cpp.rules") : settings;
    }

    // 규칙 ID의 심각도. 설정에 없으면 fallback, "none"이면 null(끔)이다.
    public Severity? GetSeverity(string ruleId, Severity fallback)
    {
        return Severities.TryGetValue(ruleId, out var severity) ? severity : fallback;
    }

    private CppSettings Apply(JsonElement section, string name)
    {
        if (section.ValueKind != JsonValueKind.Object)
        {
            throw new ConfigException($"{name}는 객체여야 한다");
        }

        JsonValues.EnsureKnownKeys(section, name, s_knownKeys);
        return ApplyLists(section, name) with
        {
            Severities = MergeSeverities(section, name),
            DefaultTidySeverity = ReadDefaultTidySeverity(section, name),
            FunctionLines = ReadLimits(section, FunctionLinesKey, name) ?? FunctionLines,
            TypeLines = ReadLimits(section, TypeLinesKey, name) ?? TypeLines,
            FileLines = ReadLimits(section, FileLinesKey, name) ?? FileLines,
            MaxLineLength = JsonValues.ReadPositiveInt(section, MaxLineLengthKey, name) ?? MaxLineLength,
        };
    }

    private CppSettings ApplyLists(JsonElement section, string name)
    {
        return this with
        {
            BooleanPrefixes = JsonValues.ReadStrings(section, BooleanPrefixesKey, name) ?? BooleanPrefixes,
            BooleanFunctionPrefixes =
                JsonValues.ReadStrings(section, BooleanFunctionPrefixesKey, name) ?? BooleanFunctionPrefixes,
            CommentMarkers = JsonValues.ReadStrings(section, CommentMarkersKey, name) ?? CommentMarkers,
            PrecompiledHeaders = JsonValues.ReadStrings(section, PrecompiledHeadersKey, name) ?? PrecompiledHeaders,
            TestPaths = JsonValues.ReadStrings(section, TestPathsKey, name) ?? TestPaths,
            SkipInTests = JsonValues.ReadStrings(section, SkipInTestsKey, name) ?? SkipInTests,
            IntegerExemptFunctions =
                JsonValues.ReadStrings(section, IntegerExemptFunctionsKey, name) ?? IntegerExemptFunctions,
            StlNames = JsonValues.ReadStrings(section, StlNamesKey, name) ?? StlNames,
        };
    }

    private Dictionary<string, Severity?> MergeSeverities(JsonElement section, string name)
    {
        var mergedSeverities = new Dictionary<string, Severity?>(Severities, StringComparer.Ordinal);
        var values = JsonValues.ReadStringMap(section, SeverityKey, name) ?? new Dictionary<string, string>();
        foreach (var (ruleId, text) in values)
        {
            mergedSeverities[ruleId] = ParseSeverity(text, $"{name}.{SeverityKey}.{ruleId}");
        }

        return mergedSeverities;
    }

    private Severity ReadDefaultTidySeverity(JsonElement section, string name)
    {
        var text = JsonValues.ReadString(section, DefaultTidySeverityKey, name);
        if (text is null)
        {
            return DefaultTidySeverity;
        }

        return ParseSeverity(text, $"{name}.{DefaultTidySeverityKey}") ??
            throw new ConfigException($"{name}.{DefaultTidySeverityKey}는 none일 수 없다");
    }

    public static Severity? ParseSeverity(string text, string where)
    {
        return text.ToLowerInvariant() switch
        {
            "error" => Severity.Error,
            "warning" => Severity.Warning,
            "info" or "suggestion" => Severity.Info,
            "none" => null,
            _ => throw new ConfigException($"{where}는 error, warning, info, none 중 하나여야 한다"),
        };
    }

    private static LineLimits? ReadLimits(JsonElement section, string key, string name)
    {
        var limits = JsonValues.ReadObject(section, key, name);
        if (limits is not { } value)
        {
            return null;
        }

        var where = $"{name}.{key}";
        JsonValues.EnsureKnownKeys(value, where, new HashSet<string>(StringComparer.Ordinal) { "warning", "error" });
        var warning = JsonValues.ReadPositiveInt(value, "warning", where);
        var error = JsonValues.ReadPositiveInt(value, "error", where);
        if (warning is null || error is null || warning > error)
        {
            throw new ConfigException($"{where}는 warning ≤ error인 정수 두 개(warning, error)여야 한다");
        }

        return new LineLimits(warning.Value, error.Value);
    }
}

using System.Text.Json;
using RuleKeeper.Core.Configuration;

namespace RuleKeeper.Cpp.Configuration;

// rule-keeper.json의 "cpp" 구역.
//
// "cpp": {
//   "compileCommands": "build",                  // compile_commands.json 파일이나 그 파일이 든 폴더(CMake 빌드 폴더)
//   "vcxproj": ["Src/Server/**/*.vcxproj"],      // 또는 vcxproj를 MSBuild로 평가해 compile_commands.json을 만든다
//   "configuration": "Release",                  // vcxproj 평가 구성(기본 Debug)
//   "platform": "x64",                           // vcxproj 평가 플랫폼(기본 x64)
//   "llvmPath": "C:/Program Files/LLVM/bin",     // clang-tidy.exe와 libclang.dll이 든 폴더(없으면 찾는다)
//   "jobs": 8,                                   // 동시에 돌릴 clang-tidy 수(기본 논리 코어 수)
//   "clangTidy": { "checks": "...", "options": { "검사.옵션": "값" } },
//   "rules": { ... }                             // rules/cpp.json과 같은 모양, 다른 값만
// }
internal sealed class CppOptions
{
    public const string SectionName = "cpp";

    private const string CompileCommandsKey = "compileCommands";
    private const string VcxprojKey = "vcxproj";
    private const string ConfigurationKey = "configuration";
    private const string PlatformKey = "platform";
    private const string LlvmPathKey = "llvmPath";
    private const string JobsKey = "jobs";
    private const string ClangTidyKey = "clangTidy";
    private const string RulesKey = "rules";
    private const string ChecksKey = "checks";
    private const string OptionsKey = "options";
    private const string DefaultConfiguration = "Debug";
    private const string DefaultPlatform = "x64";

    private static readonly HashSet<string> s_knownKeys =
    [
        CompileCommandsKey, VcxprojKey, ConfigurationKey, PlatformKey, LlvmPathKey, JobsKey, ClangTidyKey, RulesKey,
    ];

    private static readonly HashSet<string> s_knownTidyKeys = [ChecksKey, OptionsKey];

    public string? CompileCommands { get; private init; }

    public IReadOnlyList<string> VcxprojPatterns { get; private init; } = [];

    public string Configuration { get; private init; } = DefaultConfiguration;

    public string Platform { get; private init; } = DefaultPlatform;

    public string? LlvmPath { get; private init; }

    public Int32 Jobs { get; private init; } = Environment.ProcessorCount;

    public string? TidyChecks { get; private init; }

    public IReadOnlyDictionary<string, string> TidyOptions { get; private init; } = new Dictionary<string, string>();

    public JsonElement? Rules { get; private init; }

    public static CppOptions Parse(JsonElement section)
    {
        if (section.ValueKind != JsonValueKind.Object)
        {
            return new CppOptions();
        }

        JsonValues.EnsureKnownKeys(section, SectionName, s_knownKeys);
        var tidy = JsonValues.ReadObject(section, ClangTidyKey, SectionName);
        var tidySection = $"{SectionName}.{ClangTidyKey}";
        if (tidy is { } tidyValue)
        {
            JsonValues.EnsureKnownKeys(tidyValue, tidySection, s_knownTidyKeys);
        }

        return new CppOptions
        {
            CompileCommands = JsonValues.ReadString(section, CompileCommandsKey, SectionName),
            VcxprojPatterns = JsonValues.ReadStrings(section, VcxprojKey, SectionName) ?? [],
            Configuration = ReadName(section, ConfigurationKey) ?? DefaultConfiguration,
            Platform = ReadName(section, PlatformKey) ?? DefaultPlatform,
            LlvmPath = JsonValues.ReadString(section, LlvmPathKey, SectionName),
            Jobs = JsonValues.ReadPositiveInt(section, JobsKey, SectionName) ?? Environment.ProcessorCount,
            TidyChecks = tidy is { } checks ? JsonValues.ReadString(checks, ChecksKey, tidySection) : null,
            TidyOptions = (tidy is { } options ? JsonValues.ReadStringMap(options, OptionsKey, tidySection) : null) ??
                new Dictionary<string, string>(),
            Rules = JsonValues.ReadObject(section, RulesKey, SectionName),
        };
    }

    private static string? ReadName(JsonElement section, string key)
    {
        var text = JsonValues.ReadString(section, key, SectionName);
        var isName = text is null || text.All(character => char.IsAsciiLetterOrDigit(character) || character == '_');
        if (!isName)
        {
            throw new ConfigException($"{SectionName}.{key}는 Debug, x64 같은 이름이어야 한다");
        }

        return text;
    }
}

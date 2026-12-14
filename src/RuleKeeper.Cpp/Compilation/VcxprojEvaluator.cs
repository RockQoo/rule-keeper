using System.Text.Json;
using RuleKeeper.Core.Processes;

namespace RuleKeeper.Cpp.Compilation;

// vcxproj 하나를 MSBuild로 평가만 해서(빌드하지 않는다) 소스 파일마다 clang-cl 모양 컴파일 명령을 만든다.
// MSBuild -getItem:ClCompile -getProperty:IncludePath 의 JSON에서 정의, include 폴더, 언어 표준, 강제 include를 읽는다.
internal static class VcxprojEvaluator
{
    private const string Compiler = "clang-cl.exe";
    private const string VcpkgFolder = "vcpkg_installed";
    private const Int32 SummaryLineCount = 3;

    // 경고는 끈다(컴파일 경고는 빌드가 본다). _USE_STD_VECTOR_ALGORITHMS=0: MSVC STL의 벡터화 알고리즘이
    // clang에서 일부 타입에 static_assert로 멈추는 것을 피한다(검사 결과와는 상관없다).
    private static readonly string[] s_baseArguments =
        [Compiler, "/c", "/EHsc", "/w", "/utf-8", "/D_USE_STD_VECTOR_ALGORITHMS=0"];

    private static readonly Dictionary<string, string> s_languageStandards = new(StringComparer.OrdinalIgnoreCase)
    {
        ["stdcpp14"] = "/std:c++14",
        ["stdcpp17"] = "/std:c++17",
        ["stdcpp20"] = "/std:c++20",
        ["stdcpp23"] = "/clang:-std=c++23",
        ["stdcpplatest"] = "/std:c++latest",
    };

    public static async Task<(IReadOnlyList<VcxprojSource> Sources, string? Failure)> EvaluateAsync(
        string msBuild,
        string project,
        string configuration,
        string platform,
        TimeSpan timeout,
        CancellationToken token)
    {
        string[] arguments =
        [
            project, "-nologo", $"-p:Configuration={configuration}", $"-p:Platform={platform}",
            "-getItem:ClCompile", "-getProperty:IncludePath",
        ];
        var directory = Path.GetDirectoryName(project)!;
        var result = await ProcessRunner.RunAsync(msBuild, arguments, directory, timeout, token);
        if (result.ExitCode != 0)
        {
            return ([], $"{Path.GetFileName(project)} 평가 실패: {result.Summarize(maxLines: SummaryLineCount)}");
        }

        try
        {
            return (Parse(result.Output, directory), null);
        }
        catch (JsonException exception)
        {
            return ([], $"{Path.GetFileName(project)} 평가 결과를 읽지 못했다: {exception.Message}");
        }
    }

    public static IReadOnlyList<VcxprojSource> Parse(string json, string projectDirectory)
    {
        using var document = JsonDocument.Parse(json[Math.Max(json.IndexOf('{'), 0)..]);
        var root = document.RootElement;
        var systemIncludes = SplitList(GetString(root, "Properties", "IncludePath"));
        if (!root.TryGetProperty("Items", out var items) || !items.TryGetProperty("ClCompile", out var sources))
        {
            return [];
        }

        return [.. sources.EnumerateArray()
            .Where(item => !IsExcludedFromBuild(item))
            .Select(item => ToSource(item, projectDirectory, systemIncludes))];
    }

    // 이 구성(Configuration|Platform)에서 빌드하지 않는 소스. 그 구성의 정의로 읽으면 없던 컴파일 오류가 난다.
    private static bool IsExcludedFromBuild(JsonElement item)
    {
        return GetString(item, "ExcludedFromBuild").Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    private static VcxprojSource ToSource(
        JsonElement item,
        string projectDirectory,
        IReadOnlyList<string> systemIncludes)
    {
        var file = GetString(item, "FullPath");
        var arguments = new List<string>(s_baseArguments);
        var standard = GetString(item, "LanguageStandard");
        arguments.Add(s_languageStandards.GetValueOrDefault(standard, "/std:c++14"));
        arguments.AddRange(SplitList(GetString(item, "PreprocessorDefinitions")).Select(define => "/D" + define));
        arguments.AddRange(SplitList(GetString(item, "AdditionalIncludeDirectories")).Select(ToIncludeArgument));
        arguments.AddRange(systemIncludes.Select(folder => "/imsvc" + folder));
        arguments.AddRange(SplitList(GetString(item, "ForcedIncludeFiles")).Select(forced => "/FI" + forced));
        arguments.Add(file);
        var isPchUser = GetString(item, "PrecompiledHeader").Equals("Use", StringComparison.OrdinalIgnoreCase);
        var pchHeader = isPchUser ? GetString(item, "PrecompiledHeaderFile") : string.Empty;
        return new VcxprojSource(new CompileCommand(projectDirectory, file, arguments), pchHeader);
    }

    // vcpkg 헤더는 시스템 헤더로 둔다: 그 안의 진단은 검사 대상이 아니다.
    private static string ToIncludeArgument(string folder)
    {
        return folder.Contains(VcpkgFolder, StringComparison.OrdinalIgnoreCase) ? "/imsvc" + folder : "/I" + folder;
    }

    private static IReadOnlyList<string> SplitList(string value)
    {
        return value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(part => !part.StartsWith('%'))
            .ToList();
    }

    private static string GetString(JsonElement element, params string[] keys)
    {
        var current = element;
        foreach (var key in keys)
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(key, out current))
            {
                return string.Empty;
            }
        }

        return current.ValueKind == JsonValueKind.String ? current.GetString()! : string.Empty;
    }
}

// vcxproj의 소스 하나와 그 소스가 미리 컴파일된 헤더로 쓰는 헤더 이름(없으면 빈 문자열).
internal sealed record VcxprojSource(CompileCommand Command, string PrecompiledHeader);

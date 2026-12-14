using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Git;
using RuleKeeper.Cpp.Configuration;
using RuleKeeper.Cpp.Tools;

namespace RuleKeeper.Cpp.Compilation;

// cpp.vcxproj 패턴에 맞는 프로젝트를 MSBuild로 평가해 compile_commands.json을 만든다. 결과는 .rule-keeper/cpp에
// 두고, 프로젝트·props·targets 내용과 소스 파일 목록이 그대로면 다시 평가하지 않는다(훅을 빠르게).
// 같은 소스를 여러 프로젝트가 컴파일하면(서버와 그 테스트) 테스트가 아닌 프로젝트의 명령 하나만 쓴다.
internal sealed class VcxprojDatabase
{
    private const string DatabaseFileName = "vcxproj-compile_commands.json";
    private const string CacheFileName = "vcxproj-cache.json";
    private const string TestsFolder = "Tests";

    private static readonly string[] s_projectInputPatterns = ["*.vcxproj", "*.props", "*.targets"];
    private static readonly string[] s_sourcePatterns = ["*.cpp", "*.cc", "*.cxx", "*.c++"];

    private readonly string _repoRoot;
    private readonly string _workFolder;

    public VcxprojDatabase(string repoRoot, string workFolder)
    {
        _repoRoot = repoRoot;
        _workFolder = workFolder;
    }

    public async Task<DatabaseResult> LoadOrCreateAsync(
        CppOptions options,
        Int32 jobs,
        DateTimeOffset deadline,
        CancellationToken token)
    {
        var projects = await FindProjectsAsync(options.VcxprojPatterns, token);
        if (projects.Count == 0)
        {
            var patterns = string.Join(", ", options.VcxprojPatterns);
            return DatabaseResult.Failed($"cpp.vcxproj 패턴({patterns})에 맞는 vcxproj가 없다");
        }

        var msBuild = await VisualStudio.FindMsBuildAsync(token);
        if (msBuild is null)
        {
            return DatabaseResult.Failed("vcxproj를 평가할 MSBuild.exe를 찾지 못했다(Visual Studio 설치가 필요하다)");
        }

        var key = await ComputeKeyAsync(options, msBuild, projects, token);
        var evaluation = new VcxprojEvaluation(msBuild, options, jobs, deadline);
        return LoadCache(key) ?? await EvaluateAsync(key, evaluation, projects, token);
    }

    private async Task<DatabaseResult> EvaluateAsync(
        string key,
        VcxprojEvaluation evaluation,
        IReadOnlyList<string> projects,
        CancellationToken token)
    {
        var created = await evaluation.RunAsync(projects, token);
        if (created.Failure is null)
        {
            SaveCache(key, created);
        }

        return created;
    }

    private async Task<IReadOnlyList<string>> FindProjectsAsync(IReadOnlyList<string> patterns, CancellationToken token)
    {
        var globs = patterns.Select(pattern => new GlobPattern(pattern)).ToList();
        var files = await GitClient.ListFilesAsync(_repoRoot, ["*.vcxproj"], token);
        return [.. files
            .Where(file => GlobPattern.IsAnyMatch(globs, file))
            .OrderBy(IsTestProject)
            .ThenBy(file => file, StringComparer.OrdinalIgnoreCase)
            .Select(file => Path.GetFullPath(Path.Combine(_repoRoot, file)))];
    }

    private static bool IsTestProject(string relativePath)
    {
        return relativePath.Split('/').Contains(TestsFolder, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<string> ComputeKeyAsync(
        CppOptions options,
        string msBuild,
        IReadOnlyList<string> projects,
        CancellationToken token)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"{options.Configuration}|{options.Platform}|{msBuild}|{string.Join(';', projects)}");
        foreach (var input in await GitClient.ListFilesAsync(_repoRoot, s_projectInputPatterns, token))
        {
            var path = Path.Combine(_repoRoot, input);
            var content = File.Exists(path) ? await File.ReadAllTextAsync(path, token) : string.Empty;
            builder.AppendLine(input).AppendLine(content);
        }

        builder.AppendJoin('\n', await GitClient.ListFilesAsync(_repoRoot, s_sourcePatterns, token));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    private DatabaseResult? LoadCache(string key)
    {
        var cachePath = Path.Combine(_workFolder, CacheFileName);
        var databasePath = Path.Combine(_workFolder, DatabaseFileName);
        if (!File.Exists(cachePath) || !File.Exists(databasePath))
        {
            return null;
        }

        try
        {
            var cache = JsonSerializer.Deserialize<VcxprojCache>(File.ReadAllText(cachePath));
            return cache?.Key == key
                ? new DatabaseResult(CompileDatabase.Load(databasePath), cache.PrecompiledHeaders, null)
                : null;
        }
        catch (Exception exception) when (exception is JsonException or InvalidDataException or IOException)
        {
            return null;
        }
    }

    private void SaveCache(string key, DatabaseResult result)
    {
        CompileDatabase.Save(Path.Combine(_workFolder, DatabaseFileName), result.Commands);
        var cache = new VcxprojCache(key, result.PrecompiledHeaders);
        File.WriteAllText(Path.Combine(_workFolder, CacheFileName), JsonSerializer.Serialize(cache));
    }

    private sealed record VcxprojCache(string Key, IReadOnlyList<string> PrecompiledHeaders);
}

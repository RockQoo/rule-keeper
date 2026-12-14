using System.Text.Json;

namespace RuleKeeper.CSharp;

// 검사 대상(.sln, .slnx, .csproj)의 프로젝트와 그 속성을 MSBuild 평가만으로 읽는다(빌드하지 않는다).
internal static class ProjectEvaluator
{
    private static readonly string[] s_solutionExtensions = [".sln", ".slnx"];
    private static readonly string[] s_properties =
    [
        "Language", "TargetFramework", "TargetFrameworks", "CustomAfterMicrosoftCommonTargets",
        "CustomBeforeMicrosoftCSharpTargets",
    ];

    public static bool IsSolution(string path)
    {
        return s_solutionExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
    }

    public static async Task<IReadOnlyList<ProjectInfo>> EvaluateAsync(
        string target,
        string configuration,
        DateTimeOffset deadline,
        CancellationToken token)
    {
        var projects = IsSolution(target) ? await ListSolutionProjectsAsync(target, deadline, token) : [target];
        var tasks = projects.Select(project => EvaluateProjectAsync(project, configuration, deadline, token));
        var evaluatedProjects = await Task.WhenAll(tasks);
        return [.. evaluatedProjects.OfType<ProjectInfo>()];
    }

    private static async Task<IReadOnlyList<string>> ListSolutionProjectsAsync(
        string solution,
        DateTimeOffset deadline,
        CancellationToken token)
    {
        var directory = Path.GetDirectoryName(solution)!;
        var result = await DotNet.RunAsync(["sln", solution, "list"], directory, deadline, token);
        if (result.ExitCode != 0)
        {
            return [];
        }

        return [.. result.Output
            .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.EndsWith("proj", StringComparison.OrdinalIgnoreCase))
            .Select(line => Path.GetFullPath(Path.Combine(directory, line)))];
    }

    private static async Task<ProjectInfo?> EvaluateProjectAsync(
        string project,
        string configuration,
        DateTimeOffset deadline,
        CancellationToken token)
    {
        string[] arguments =
        [
            "msbuild", project, "-nologo", $"-p:Configuration={configuration}",
            .. s_properties.Select(property => $"-getProperty:{property}"),
        ];
        var result = await DotNet.RunAsync(arguments, Path.GetDirectoryName(project)!, deadline, token);
        var start = result.Output.IndexOf('{', StringComparison.Ordinal);
        if (result.ExitCode != 0 || start < 0)
        {
            return null;
        }

        using var document = JsonDocument.Parse(result.Output[start..]);
        var properties = document.RootElement.GetProperty("Properties");
        return new ProjectInfo(
            project,
            ReadProperty(properties, "Language"),
            ReadFrameworks(properties),
            SplitList(ReadProperty(properties, "CustomAfterMicrosoftCommonTargets")),
            SplitList(ReadProperty(properties, "CustomBeforeMicrosoftCSharpTargets")));
    }

    private static IReadOnlyList<string> ReadFrameworks(JsonElement properties)
    {
        var frameworks = SplitList(ReadProperty(properties, "TargetFrameworks"));
        return frameworks.Count > 0 ? frameworks : SplitList(ReadProperty(properties, "TargetFramework"));
    }

    private static string ReadProperty(JsonElement properties, string name)
    {
        return properties.TryGetProperty(name, out var value) ? value.GetString() ?? string.Empty : string.Empty;
    }

    private static List<string> SplitList(string value)
    {
        return [.. value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)];
    }
}

internal sealed record ProjectInfo(
    string Path,
    string Language,
    IReadOnlyList<string> Frameworks,
    IReadOnlyList<string> ExistingAfterTargets,
    IReadOnlyList<string> ExistingBeforeTargets)
{
    public bool IsCSharp => Language == "C#";
}

using RuleKeeper.Core.Processes;

namespace RuleKeeper.Cpp.Tools;

// vswhere로 Visual Studio 설치 폴더와 MSBuild.exe를 찾는다. Windows가 아니거나 VS가 없으면 null이다.
internal static class VisualStudio
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    public static async Task<string?> FindInstallationAsync(CancellationToken token)
    {
        var lines = await RunVsWhereAsync(["-property", "installationPath"], token);
        return lines.FirstOrDefault(Directory.Exists);
    }

    public static async Task<string?> FindMsBuildAsync(CancellationToken token)
    {
        var lines = await RunVsWhereAsync(["-find", @"MSBuild\**\Bin\MSBuild.exe"], token);
        return lines.FirstOrDefault(File.Exists);
    }

    private static async Task<IReadOnlyList<string>> RunVsWhereAsync(
        IReadOnlyList<string> queryArguments,
        CancellationToken token)
    {
        var vsWhere = FindVsWhere();
        if (vsWhere is null)
        {
            return [];
        }

        string[] commonArguments =
            ["-latest", "-prerelease", "-products", "*", "-requires", "Microsoft.Component.MSBuild"];
        var directory = Path.GetDirectoryName(vsWhere)!;
        string[] arguments = [.. commonArguments, .. queryArguments];
        var result = await ProcessRunner.RunAsync(vsWhere, arguments, directory, s_timeout, token);
        return result.ExitCode != 0
            ? []
            : result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static string? FindVsWhere()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var path = Path.Combine(programFiles, "Microsoft Visual Studio", "Installer", "vswhere.exe");
        return File.Exists(path) ? path : null;
    }
}

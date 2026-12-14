using RuleKeeper.Core.Processes;

namespace RuleKeeper.Cpp.Tools;

// clang-tidy.exe와 libclang.dll이 함께 든 LLVM bin 폴더를 찾는다. 두 도구의 버전을 맞추려고 같은 폴더에서 고른다.
// 찾는 순서: cpp.llvmPath → PATH의 clang-tidy → 기본 LLVM 설치(Program Files\LLVM\bin) → Visual Studio(VC\Tools\Llvm).
internal sealed record LlvmTools(string BinFolder, string ClangTidy, string LibClang)
{
    private static readonly string s_executableSuffix = OperatingSystem.IsWindows() ? ".exe" : string.Empty;
    private static readonly string s_clangTidyName = "clang-tidy" + s_executableSuffix;
    private static readonly string s_libClangName = OperatingSystem.IsWindows() ? "libclang.dll" : "libclang.so";

    public static async Task<(LlvmTools? Tools, string? Failure)> FindAsync(
        string? configuredFolder,
        CancellationToken token)
    {
        if (configuredFolder is not null)
        {
            var configured = FromFolder(configuredFolder);
            var failure = configured is null
                ? $"cpp.llvmPath 폴더에 {s_clangTidyName}과 {s_libClangName}이 없다: {configuredFolder}"
                : null;
            return (configured, failure);
        }

        foreach (var folder in await EnumerateCandidatesAsync(token))
        {
            var found = FromFolder(folder);
            if (found is not null)
            {
                return (found, null);
            }
        }

        return (null, $"{s_clangTidyName}과 {s_libClangName}을 찾지 못했다. LLVM을 설치하거나(winget install LLVM.LLVM) " +
            "Visual Studio 설치 관리자에서 'C++ Clang tools for Windows'를 넣거나, rule-keeper.json의 cpp.llvmPath에 폴더를 적는다");
    }

    public static LlvmTools? FromFolder(string folder)
    {
        var clangTidy = Path.Combine(folder, s_clangTidyName);
        var libClang = Path.Combine(folder, s_libClangName);
        return File.Exists(clangTidy) && File.Exists(libClang)
            ? new LlvmTools(Path.GetFullPath(folder), clangTidy, libClang)
            : null;
    }

    public async Task<string> GetVersionAsync(CancellationToken token)
    {
        var result = await ProcessRunner.RunAsync(ClangTidy, ["--version"], BinFolder, TimeSpan.FromMinutes(1), token);
        var versionLine = result.Output
            .Split('\n', StringSplitOptions.TrimEntries)
            .FirstOrDefault(line => line.Contains("version", StringComparison.OrdinalIgnoreCase));
        return versionLine ?? result.Summarize(1);
    }

    private static async Task<IReadOnlyList<string>> EnumerateCandidatesAsync(CancellationToken token)
    {
        var folders = new List<string>();
        folders.AddRange(FindOnPath());
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrEmpty(programFiles))
        {
            folders.Add(Path.Combine(programFiles, "LLVM", "bin"));
        }

        var visualStudio = await VisualStudio.FindInstallationAsync(token);
        if (visualStudio is not null)
        {
            folders.Add(Path.Combine(visualStudio, "VC", "Tools", "Llvm", "x64", "bin"));
        }

        return folders;
    }

    private static IEnumerable<string> FindOnPath()
    {
        var pathValue = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        return pathValue
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(folder => File.Exists(Path.Combine(folder, s_clangTidyName)));
    }
}

using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Cpp.Configuration;
using RuleKeeper.Cpp.Tidy;
using RuleKeeper.Cpp.Tools;

namespace RuleKeeper.Cpp;

// doctor 명령의 C++ 항목: 규칙 파일, clang-tidy·libclang, 컴파일 명령 설정.
internal static class CppDoctor
{
    public static async Task<IReadOnlyList<DoctorItem>> DiagnoseAsync(DoctorRequest request, CancellationToken token)
    {
        var items = new List<DoctorItem>();
        var rulesFolder = CppToolFiles.GetRulesFolder(request.ToolRoot);
        var missingFiles = new[] { CppSettings.FileName, TidyConfig.FileName }
            .Where(name => !File.Exists(Path.Combine(rulesFolder, name)))
            .ToList();
        var installDetail = missingFiles.Count == 0 ? rulesFolder : string.Join(", ", missingFiles);
        items.Add(new DoctorItem("cpp 규칙 파일", missingFiles.Count == 0, installDetail));
        items.Add(await DiagnoseToolsAsync(request, token));
        if (request.RepoRoot is not null)
        {
            items.Add(DiagnoseSource(request));
        }

        return items;
    }

    private static async Task<DoctorItem> DiagnoseToolsAsync(DoctorRequest request, CancellationToken token)
    {
        try
        {
            var options = CppOptions.Parse(request.Section);
            var (tools, failure) = await LlvmTools.FindAsync(options.LlvmPath, token);
            if (tools is null)
            {
                return new DoctorItem("clang-tidy, libclang", false, failure!);
            }

            var version = await tools.GetVersionAsync(token);
            return new DoctorItem("clang-tidy, libclang", true, $"{tools.BinFolder} ({version})");
        }
        catch (ConfigException exception)
        {
            return new DoctorItem("clang-tidy, libclang", false, exception.Message);
        }
    }

    private static DoctorItem DiagnoseSource(DoctorRequest request)
    {
        try
        {
            var options = CppOptions.Parse(request.Section);
            var detail = options.CompileCommands is not null
                ? $"compile_commands.json: {options.CompileCommands}"
                : options.VcxprojPatterns.Count > 0
                    ? $"vcxproj 평가: {string.Join(", ", options.VcxprojPatterns)} " +
                        $"({options.Configuration}|{options.Platform})"
                    : "compile_commands.json을 저장소 최상위·build/ 등에서 찾는다";
            return new DoctorItem("cpp 컴파일 명령", true, detail);
        }
        catch (ConfigException exception)
        {
            return new DoctorItem("cpp 컴파일 명령", false, exception.Message);
        }
    }
}

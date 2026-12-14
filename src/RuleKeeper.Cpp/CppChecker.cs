using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Cpp.Configuration;

namespace RuleKeeper.Cpp;

// C++ 검사기. 컴파일 명령(compile_commands.json 또는 vcxproj 평가)으로 세 가지를 돌린다:
// clang-tidy(내장 검사, rules/cpp.clang-tidy), libclang 자작 규칙(RKCPP), 소스 글자만 보는 텍스트 규칙.
// 대상 저장소의 파일은 고치지 않고, 만든 파일(설정, 컴파일 명령)은 .rule-keeper/cpp에 둔다.
public sealed class CppChecker : ILanguageChecker
{
    public const string LanguageName = "cpp";

    public string Language => LanguageName;

    public IReadOnlyList<string> FileExtensions { get; } =
        [".h", ".hh", ".hpp", ".hxx", ".h++", ".inl", ".ipp", ".tpp", ".cpp", ".cc", ".cxx", ".c++"];

    public IReadOnlyList<string> DefaultExcludes { get; } =
        ["**/Gen/**", "**/vcpkg_installed/**", "*.pb.h", "*.pb.cc", "*.generated.h"];

    public IReadOnlyList<string> InputFilePatterns { get; } =
        ["*.clang-tidy", "*compile_commands.json", "*.vcxproj", "*.props", "*.targets", "*.sln", "*.slnx"];

    public async Task<CheckerResult> CheckAsync(CheckerRequest request, CancellationToken cancellationToken)
    {
        CppOptions options;
        CppSettings settings;
        try
        {
            options = CppOptions.Parse(request.Section);
            settings = CppSettings.Load(CppToolFiles.GetRulesFolder(request.ToolRoot), options.Rules);
        }
        catch (Exception exception) when (exception is ConfigException or System.Text.Json.JsonException)
        {
            return CheckerResult.Failed(LanguageName, exception.Message);
        }

        var run = new CppCheckRun(request, options, settings);
        return await run.RunAsync(cancellationToken);
    }

    public IReadOnlyList<string> FindConfigDisables(ConfigFileChange change)
    {
        return CppConfigDisables.Find(change);
    }

    public Task<IReadOnlyList<DoctorItem>> DiagnoseAsync(DoctorRequest request, CancellationToken cancellationToken)
    {
        return CppDoctor.DiagnoseAsync(request, cancellationToken);
    }
}

internal static class CppToolFiles
{
    public const string RulesFolderName = "rules";

    public static string GetRulesFolder(string toolRoot)
    {
        return Path.Combine(toolRoot, RulesFolderName);
    }
}

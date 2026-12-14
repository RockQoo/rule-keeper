using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.CSharp;

// C# 검사기. 대상 솔루션·프로젝트를 한 번 빌드하면서 rule-keeper 분석기와 규칙 묶음을 그 빌드에만 붙이고
// (대상 파일은 고치지 않는다), 컴파일러가 쓴 SARIF에서 위반을 읽는다. 그다음 dotnet format whitespace로 공백 서식을 본다.
public sealed class CSharpChecker : ILanguageChecker
{
    public const string LanguageName = "csharp";
    private const string BuildLogFileName = "csharp-build.log";

    public string Language => LanguageName;

    public IReadOnlyList<string> FileExtensions { get; } = [".cs"];

    public IReadOnlyList<string> DefaultExcludes { get; } =
        ["**/obj/**", "**/bin/**", "*.g.cs", "*.g.i.cs", "*.designer.cs", "*.generated.cs"];

    public IReadOnlyList<string> InputFilePatterns { get; } =
    [
        "*.editorconfig", "*.globalconfig", "*.csproj", "*.props", "*.targets", "*.sln", "*.slnx", "*global.json",
    ];

    public async Task<CheckerResult> CheckAsync(CheckerRequest request, CancellationToken cancellationToken)
    {
        CSharpOptions options;
        try
        {
            options = CSharpOptions.Parse(request.Section);
        }
        catch (ConfigException exception)
        {
            return CheckerResult.Failed(LanguageName, exception.Message);
        }

        var files = ToolFiles.From(request.ToolRoot);
        var missingFile = files.FindMissing().FirstOrDefault();
        if (missingFile is not null)
        {
            return CheckerResult.Failed(LanguageName, $"rule-keeper 설치가 불완전하다(파일 없음): {missingFile}");
        }

        var (targets, failure) = TargetResolver.Resolve(request.RepoRoot, options);
        if (failure is not null)
        {
            return CheckerResult.Failed(LanguageName, failure);
        }

        var selectedTargets = TargetResolver.SelectForChanges(request.RepoRoot, targets, request.ChangedFiles);
        return await CheckTargetsAsync(request, options, files, selectedTargets, cancellationToken);
    }

    private static async Task<CheckerResult> CheckTargetsAsync(
        CheckerRequest request,
        CSharpOptions options,
        ToolFiles files,
        IReadOnlyList<string> targets,
        CancellationToken token)
    {
        var analyses = new List<BuildAnalysis>();
        var buildLogs = new List<string>();
        foreach (var target in targets)
        {
            var (analysis, buildLog) = await CheckTargetAsync(request, options, files, target, token);
            analyses.Add(analysis);
            buildLogs.Add(buildLog);
        }

        WriteBuildLog(request.RepoRoot, buildLogs);
        return new CheckerResult
        {
            Language = LanguageName,
            IsCompleted = analyses.All(analysis => analysis.IsCompleted),
            Violations = [.. analyses.SelectMany(analysis => analysis.Violations)],
            Suppressions = [.. analyses.SelectMany(analysis => analysis.Suppressions)],
            Failures = [.. analyses.SelectMany(analysis => analysis.Failures).Distinct(StringComparer.Ordinal)],
            Notices = [.. analyses.SelectMany(analysis => analysis.Notices).Distinct(StringComparer.Ordinal)],
            AnalyzedUnits =
                [.. analyses.SelectMany(analysis => analysis.AnalyzedUnits).Distinct(StringComparer.Ordinal)],
        };
    }

    private static async Task<(BuildAnalysis Analysis, string BuildLog)> CheckTargetAsync(
        CheckerRequest request,
        CSharpOptions options,
        ToolFiles files,
        string target,
        CancellationToken token)
    {
        var relativeTarget = Path.GetRelativePath(request.RepoRoot, target);
        await request.Log.WriteLineAsync($"[csharp] 검사 빌드: {relativeTarget}");
        var run = await CheckBuild.RunAsync(request, options, files, target, token);
        if (options.IsFormatCheckEnabled && !run.Process.IsTimedOut)
        {
            await request.Log.WriteLineAsync($"[csharp] 공백 서식 검사: {relativeTarget}");
            var (violations, failure) = await FormatChecker.CheckAsync(
                target,
                request.RepoRoot,
                request.ChangedFiles,
                request.Deadline,
                token);
            run.Analysis.Violations.AddRange(violations);
            if (failure is not null)
            {
                run.Analysis.Failures.Add(failure);
            }
        }

        var process = run.Process;
        var buildLog = $"===== {relativeTarget} (종료 코드 {process.ExitCode}) =====\n{process.Output}\n{process.Error}";
        return (run.Analysis, buildLog);
    }

    private static void WriteBuildLog(string repoRoot, IReadOnlyList<string> buildLogs)
    {
        var folder = ReportWriter.EnsureFolder(repoRoot);
        File.WriteAllText(Path.Combine(folder, BuildLogFileName), string.Join("\n", buildLogs));
    }

    public IReadOnlyList<string> FindConfigDisables(ConfigFileChange change)
    {
        return CSharpConfigDisables.Find(change);
    }

    public Task<IReadOnlyList<DoctorItem>> DiagnoseAsync(DoctorRequest request, CancellationToken cancellationToken)
    {
        return CSharpDoctor.DiagnoseAsync(request, cancellationToken);
    }
}

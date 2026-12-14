using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Processes;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.CSharp;

// 검사 빌드 한 번. 대상의 프로젝트를 평가해 기대하는 프로젝트·TFM 목록을 만들고, rule-keeper targets를 붙여
// --no-incremental로 빌드한 뒤 표시와 SARIF를 읽는다. 임시 결과 폴더는 끝나면 지운다.
// 빌드 출력(bin·obj)은 --artifacts-path로 <대상>/.rule-keeper/csharp-build에 따로 둔다. 대상의 bin·obj를 지우거나
// 덮어쓰지 않으므로, 대상 앱이 실행 중이라 출력 DLL이 잠겨 있어도 검사가 돈다. 분석기는 컴파일할 때만 돌므로
// 이 폴더 안에서는 --no-incremental로 언제나 다시 컴파일한다.
internal static class CheckBuild
{
    private const string ArtifactsFolderName = "csharp-build";

    public static async Task<BuildRun> RunAsync(
        CheckerRequest request,
        CSharpOptions options,
        ToolFiles files,
        string target,
        CancellationToken token)
    {
        var resultsRoot = Path.Combine(Path.GetTempPath(), "rule-keeper-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(resultsRoot);
        try
        {
            var projects = await ProjectEvaluator.EvaluateAsync(target, options.Configuration, request.Deadline, token);
            var builtInRuleIds = CSharpRuleSet.ReadBuiltInRuleIds(files.GlobalConfigPath);
            var ruleIds = CSharpRuleSet.OwnRuleIds.Concat(builtInRuleIds).ToList();
            var targetFiles = WriteTargetFiles(request.RepoRoot, resultsRoot, projects, ruleIds, files);
            var arguments = BuildArguments(target, options, files, resultsRoot, targetFiles);
            var process = await DotNet.RunAsync(arguments, Path.GetDirectoryName(target)!, request.Deadline, token);
            var uniqueRuleIds = ruleIds.ToHashSet(StringComparer.Ordinal);
            var analysis = BuildResultReader.Read(resultsRoot, request.RepoRoot, projects, process, uniqueRuleIds);
            return new BuildRun(process, analysis);
        }
        finally
        {
            TryDelete(resultsRoot);
        }
    }

    private static BuildTargetFiles WriteTargetFiles(
        string repoRoot,
        string resultsRoot,
        IReadOnlyList<ProjectInfo> projects,
        IReadOnlyList<string> ruleIds,
        ToolFiles files)
    {
        var combinedTargets = Path.Combine(resultsRoot, "rule-keeper.combined.targets");
        CombinedTargets.Write(combinedTargets, projects, ruleIds, files.TargetsPath);
        var artifactsPath = Path.Combine(ReportWriter.EnsureFolder(repoRoot), ArtifactsFolderName);
        var beforeTargets = Path.Combine(resultsRoot, "rule-keeper.before.targets");
        CombinedTargets.WriteBefore(beforeTargets, projects, Path.Combine(artifactsPath, "out"));
        return new BuildTargetFiles(combinedTargets, beforeTargets, artifactsPath);
    }

    private static List<string> BuildArguments(
        string target,
        CSharpOptions options,
        ToolFiles files,
        string resultsRoot,
        BuildTargetFiles targetFiles)
    {
        return
        [
            "build", target, "--configuration", options.Configuration,
            "--no-incremental", "-nologo", "-nodeReuse:false", "--artifacts-path", targetFiles.ArtifactsPath,
            $"-p:CustomAfterMicrosoftCommonTargets={targetFiles.CombinedTargets}",
            $"-p:CustomBeforeMicrosoftCSharpTargets={targetFiles.BeforeTargets}",
            $"-p:RuleKeeperAnalyzerPath={files.AnalyzerPath}",
            $"-p:RuleKeeperGlobalConfig={files.GlobalConfigPath}",
            $"-p:RuleKeeperResultsRoot={resultsRoot}",
            "-p:RunAnalyzers=true",
            "-p:RunAnalyzersDuringBuild=true",
            "-p:EnforceCodeStyleInBuild=true",
            "-p:EnableNETAnalyzers=true",
            "-p:CodeAnalysisTreatWarningsAsErrors=false",
            // MSBuild가 기록된 경고를 모두 오류로 바꾸면 컴파일러가 WarningsNotAsErrors로 경고로 낸 규칙 진단도
            // 오류가 되어 컴파일이 실패하고, 참조하는 프로젝트가 분석되지 못한다. 대상 코드의 컴파일 오류는 그대로 남는다.
            "-p:MSBuildTreatWarningsAsErrors=false",
            "-p:UseSharedCompilation=false",
        ];
    }

    private static void TryDelete(string folder)
    {
        try
        {
            Directory.Delete(folder, recursive: true);
        }
        catch (IOException)
        {
            // 임시 폴더는 남아도 된다.
        }
    }
}

internal sealed record BuildRun(ProcessResult Process, BuildAnalysis Analysis);

internal sealed record BuildTargetFiles(string CombinedTargets, string BeforeTargets, string ArtifactsPath);

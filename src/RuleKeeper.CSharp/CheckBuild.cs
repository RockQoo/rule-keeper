using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Processes;

namespace RuleKeeper.CSharp;

// 검사 빌드 한 번. 대상의 프로젝트를 평가해 기대하는 프로젝트·TFM 목록을 만들고, rule-keeper targets를 붙여
// --no-incremental로 빌드한 뒤 표시와 SARIF를 읽는다. 임시 결과 폴더는 끝나면 지운다.
internal static class CheckBuild
{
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
            var combinedTargets = Path.Combine(resultsRoot, "rule-keeper.combined.targets");
            CombinedTargets.Write(combinedTargets, projects, ruleIds, files.TargetsPath);
            var arguments = BuildArguments(target, options, files, resultsRoot, combinedTargets);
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

    private static List<string> BuildArguments(
        string target,
        CSharpOptions options,
        ToolFiles files,
        string resultsRoot,
        string combinedTargets)
    {
        return
        [
            "build", target, "--configuration", options.Configuration,
            "--no-incremental", "-nologo", "-nodeReuse:false",
            $"-p:CustomAfterMicrosoftCommonTargets={combinedTargets}",
            $"-p:RuleKeeperAnalyzerPath={files.AnalyzerPath}",
            $"-p:RuleKeeperGlobalConfig={files.GlobalConfigPath}",
            $"-p:RuleKeeperResultsRoot={resultsRoot}",
            "-p:RunAnalyzers=true",
            "-p:RunAnalyzersDuringBuild=true",
            "-p:EnforceCodeStyleInBuild=true",
            "-p:EnableNETAnalyzers=true",
            "-p:CodeAnalysisTreatWarningsAsErrors=false",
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

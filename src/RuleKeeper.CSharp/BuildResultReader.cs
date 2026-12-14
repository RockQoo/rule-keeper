using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Processes;

namespace RuleKeeper.CSharp;

// 검사 빌드가 남긴 표시와 SARIF를 읽어 위반을 모으고, 어느 프로젝트·TFM이 실제로 분석됐는지 확인한다.
// 진단 0개가 "분석하지 않음"을 뜻할 수도 있으므로 RKCS 규칙이 SARIF에 실려 있어야 분석한 것으로 본다.
internal static class BuildResultReader
{
    private const Int32 MaxCompileErrors = 10;
    private const Int32 MaxFailureLines = 4;
    private const string AnalyzerName = "RuleKeeper";

    private static readonly HashSet<string> s_loadFailureIds =
        new(["CS8032", "CS8033", "CS8034", "CS9057", "AD0001"], StringComparer.Ordinal);

    public static BuildAnalysis Read(
        string resultsRoot,
        string repoRoot,
        IReadOnlyList<ProjectInfo> expectedProjects,
        ProcessResult build,
        IReadOnlySet<string> ruleIds)
    {
        var analysis = new BuildAnalysis();
        var markers = BuildMarker.ReadAll(resultsRoot);
        foreach (var marker in markers)
        {
            ReadMarker(analysis, marker, repoRoot, ruleIds, build.IsTimedOut);
        }

        AddUnstarted(analysis, markers, expectedProjects, build);
        AddBuildFailures(analysis, markers, build);
        return analysis;
    }

    private static void ReadMarker(
        BuildAnalysis analysis,
        BuildMarker marker,
        string repoRoot,
        IReadOnlySet<string> ruleIds,
        bool isTimedOut)
    {
        var log = SarifReader.Read(marker.SarifPath);
        var loadFailures = ReadResults(analysis, log, repoRoot, ruleIds);

        var hasRules = log?.RuleIds.Any(CSharpRuleSet.IsOwnRule) == true;
        if (hasRules && loadFailures.Count == 0)
        {
            analysis.AnalyzedUnits.Add(marker.Unit);
            return;
        }

        var reason = isTimedOut ? "시간 상한에 걸려 멈췄다"
            : loadFailures.Count > 0 ? $"분석기를 불러오지 못했다: {loadFailures[0]}"
            : log is not null ? "분석기 없이 컴파일됐다(SARIF에 RKCS 규칙이 없다)"
            : "컴파일되지 않았다(참조하는 프로젝트의 빌드가 실패했을 수 있다)";
        analysis.MissingUnits.Add($"{marker.Unit}: {reason}");
    }

    // 결과를 위반·끄기·알림으로 나누고, 분석기를 불러오지 못한 오류를 돌려준다.
    private static List<string> ReadResults(
        BuildAnalysis analysis,
        SarifLog? log,
        string repoRoot,
        IReadOnlySet<string> ruleIds)
    {
        var loadFailures = new List<string>();
        foreach (var result in log?.Results ?? [])
        {
            if (result.RuleId == CSharpRuleSet.SuppressionRecordRuleId)
            {
                AddSuppression(analysis, result, repoRoot);
                continue;
            }

            ReadResult(analysis, result, repoRoot, ruleIds, loadFailures);
        }

        return loadFailures;
    }

    private static void ReadResult(
        BuildAnalysis analysis,
        SarifResult result,
        string repoRoot,
        IReadOnlySet<string> ruleIds,
        List<string> loadFailures)
    {
        if (result.IsSuppressed || result.Level == "none")
        {
            return;
        }

        if (s_loadFailureIds.Contains(result.RuleId) && result.Message.Contains(AnalyzerName, StringComparison.Ordinal))
        {
            loadFailures.Add($"{result.RuleId}: {result.Message.Split('\n')[0]}");
        }
        else if (result.RuleId == CSharpRuleSet.InvalidOptionRuleId)
        {
            analysis.Notices.Add($"설정 값 오류(.editorconfig를 고친다): {result.Message}");
        }
        else if (ruleIds.Contains(result.RuleId))
        {
            analysis.Violations.Add(ToViolation(result, repoRoot));
        }
        else if (result.Level == "error")
        {
            AddCompileError(analysis, result, repoRoot);
        }
    }

    private static void AddCompileError(BuildAnalysis analysis, SarifResult result, string repoRoot)
    {
        var path = RepoPaths.ToRelative(repoRoot, result.Uri);
        var key = $"{result.RuleId}|{path}|{result.Line}";
        analysis.CompileErrors.TryAdd(key, $"{result.RuleId} {path}:{result.Line} {result.Message}");
    }

    private static Violation ToViolation(SarifResult result, string repoRoot)
    {
        var severity = (result.PolicySeverity ?? result.Level) switch
        {
            "error" => Severity.Error,
            "warning" => Severity.Warning,
            _ => Severity.Info,
        };
        var path = RepoPaths.ToRelative(repoRoot, result.Uri);
        var language = CSharpChecker.LanguageName;
        return new Violation(result.RuleId, severity, path, result.Line, result.Column, result.Message, language)
        {
            FixHint = FixHints.Get(result.RuleId),
        };
    }

    // 분석기가 이유를 적고 끈 곳마다 남긴 기록(RKCS901). 규칙 ID, 이유, 모양은 진단 속성에 있다.
    // 그 기록 자체가 #pragma로 꺼졌으면(모든 경고를 끈 다른 #pragma 아래) 건너뛴다.
    private static void AddSuppression(BuildAnalysis analysis, SarifResult result, string repoRoot)
    {
        if (!result.IsSuppressed)
        {
            analysis.Suppressions.Add(ToSuppression(result, repoRoot));
        }
    }

    private static Suppression ToSuppression(SarifResult result, string repoRoot)
    {
        var path = RepoPaths.ToRelative(repoRoot, result.Uri);
        var ruleIds = result.Properties.GetValueOrDefault(SuppressionProperties.RuleIds, string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var reason = result.Properties.GetValueOrDefault(SuppressionProperties.Reason, result.Message);
        var form = result.Properties.GetValueOrDefault(SuppressionProperties.Form, string.Empty);
        return new Suppression(path, result.Line, ruleIds, reason, form, CSharpChecker.LanguageName);
    }

    // 빌드가 실패했을 때만 센다. 성공한 빌드에서 시작하지 않은 프로젝트는 솔루션 구성이 뺀 것이다.
    private static void AddUnstarted(
        BuildAnalysis analysis,
        IReadOnlyList<BuildMarker> markers,
        IReadOnlyList<ProjectInfo> expectedProjects,
        ProcessResult build)
    {
        if (build.ExitCode == 0)
        {
            return;
        }

        foreach (var project in expectedProjects.Where(project => project.IsCSharp))
        {
            var isStarted = markers.Any(
                marker => string.Equals(marker.Project, project.Path, StringComparison.OrdinalIgnoreCase));
            if (!isStarted)
            {
                analysis.MissingUnits.Add($"{Path.GetFileName(project.Path)}: 빌드가 거기까지 가지 못했다");
            }
        }
    }

    private static void AddBuildFailures(
        BuildAnalysis analysis,
        IReadOnlyList<BuildMarker> markers,
        ProcessResult build)
    {
        if (build.IsTimedOut)
        {
            analysis.Failures.Add("C# 검사 빌드가 시간 상한을 넘겨 멈췄다");
        }

        var compileErrors = analysis.CompileErrors.Values.Take(MaxCompileErrors);
        analysis.Failures.AddRange(compileErrors.Select(error => $"컴파일 오류 {error}"));
        analysis.Failures.AddRange(analysis.MissingUnits.Select(unit => $"분석하지 못함: {unit}"));
        if (build.ExitCode != 0 && !build.IsTimedOut && analysis.Failures.Count == 0)
        {
            analysis.Failures.Add($"C# 검사 빌드가 실패했다(종료 코드 {build.ExitCode}): {build.Summarize(MaxFailureLines)}");
        }

        if (markers.Count == 0 && build.ExitCode == 0)
        {
            analysis.Failures.Add("컴파일한 C# 프로젝트가 없어 아무것도 분석하지 않았다");
        }
    }
}

// 분석기 SuppressionAnalyzer가 RKCS901 진단에 붙이는 속성 이름. 분석기 어셈블리를 참조하지 않으므로 여기에 같은 값을 둔다.
internal static class SuppressionProperties
{
    public const string RuleIds = "ruleIds";
    public const string Reason = "reason";
    public const string Form = "form";
}

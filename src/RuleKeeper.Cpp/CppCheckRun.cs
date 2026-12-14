using System.Diagnostics;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Git;
using RuleKeeper.Core.Reporting;
using RuleKeeper.Cpp.Ast;
using RuleKeeper.Cpp.Compilation;
using RuleKeeper.Cpp.Configuration;
using RuleKeeper.Cpp.Text;
using RuleKeeper.Cpp.Tidy;
using RuleKeeper.Cpp.Tools;

namespace RuleKeeper.Cpp;

// C++ 검사 한 번: 도구 찾기 → 컴파일 명령 → 검사 계획 → clang-tidy와 libclang을 함께 → 텍스트 규칙 → NOLINT 억제.
internal sealed class CppCheckRun
{
    private const string WorkFolderName = "cpp";
    private const string WorkConfigFileName = "clang-tidy.yaml";

    private readonly CheckerRequest _request;
    private readonly CppOptions _options;
    private readonly FindingFactory _factory;
    private readonly FindingCollector _collector = new();
    private readonly SourceScope _scope;
    private readonly string _workFolder;

    public CppCheckRun(CheckerRequest request, CppOptions options, CppSettings settings)
    {
        _request = request;
        _options = options;
        _factory = new FindingFactory(settings);
        _scope = new SourceScope(request.RepoRoot, request.Excludes, settings.TestPaths, request.ChangedFiles);
        _workFolder = Path.Combine(ReportWriter.GetFolder(request.RepoRoot), WorkFolderName);
    }

    public async Task<CheckerResult> RunAsync(CancellationToken token)
    {
        var (tools, toolFailure) = await LlvmTools.FindAsync(_options.LlvmPath, token);
        var loadFailure = tools is null ? null : LibClangLoader.Use(tools.LibClang);
        if (tools is null || loadFailure is not null)
        {
            return CheckerResult.Failed(CppChecker.LanguageName, toolFailure ?? loadFailure!);
        }

        ReportWriter.EnsureFolder(_request.RepoRoot);
        Directory.CreateDirectory(_workFolder);
        var enabledChecks = await ListEnabledChecksAsync(tools, token);
        var stopwatch = Stopwatch.StartNew();
        var database = await DatabaseSource.LoadAsync(
            _request.RepoRoot, _workFolder, _options, _request.Deadline, token);
        if (database.Failure is not null)
        {
            return CheckerResult.Failed(CppChecker.LanguageName, database.Failure);
        }

        var precompiledHeaders = _factory.Settings.PrecompiledHeaders.Concat(database.PrecompiledHeaders).ToList();
        var plan = CheckPlanner.Create(_scope, database.Commands, precompiledHeaders, _request.ChangedFiles);
        var databaseSeconds = stopwatch.Elapsed.TotalSeconds;
        await LogAsync($"[cpp] {tools.BinFolder}, 컴파일 명령 {databaseSeconds:F1}초, 컴파일 단위 {plan.Units.Count}개");
        await RunEnginesAsync(tools, plan.Units, plan.Units, token);
        var headerUnitCount = await RunUnseenHeadersAsync(tools, plan, precompiledHeaders, token);
        var textFileCount = RunTextRules(plan, enabledChecks);
        return CreateResult(plan, headerUnitCount, textFileCount);
    }

    // 저장소 전체를 볼 때, 어느 소스도 include하지 않아 아직 못 본 헤더를 따로 읽는다.
    private async Task<Int32> RunUnseenHeadersAsync(
        LlvmTools tools,
        CheckPlan plan,
        IReadOnlyList<string> precompiledHeaders,
        CancellationToken token)
    {
        if (_scope.IsChangedOnly)
        {
            return 0;
        }

        var seenFiles = _collector.GetSeenFiles().ToHashSet(StringComparer.OrdinalIgnoreCase);
        var headers = (await ListHeadersAsync(token)).Where(header => !seenFiles.Contains(header));
        var headerUnits = CheckPlanner.CreateHeaderUnits(_scope, plan.Units, precompiledHeaders, headers);
        if (headerUnits.Count > 0)
        {
            await LogAsync($"[cpp] 어느 소스도 include하지 않은 헤더 {headerUnits.Count}개를 따로 읽는다");
            await RunEnginesAsync(tools, [.. plan.Units, .. headerUnits], headerUnits, token);
        }

        return headerUnits.Count;
    }

    private async Task<IReadOnlyList<string>> ListHeadersAsync(CancellationToken token)
    {
        try
        {
            return await GitClient.ListFilesAsync(_request.RepoRoot, CheckPlanner.HeaderPatterns, token);
        }
        catch (InvalidOperationException exception)
        {
            await LogAsync($"[cpp] 헤더 목록을 얻지 못해 include되지 않은 헤더는 건너뛴다: {exception.Message}");
            return [];
        }
    }

    private async Task RunEnginesAsync(
        LlvmTools tools,
        IReadOnlyList<CompileCommand> databaseCommands,
        IReadOnlyList<CompileCommand> units,
        CancellationToken token)
    {
        CompileDatabase.Save(Path.Combine(_workFolder, CompileDatabase.FileName), databaseCommands);
        var configFile = WriteTidyConfig();
        var tidy = new TidyRunner(tools.ClangTidy, _workFolder, configFile, _scope, _factory, _collector);
        var ast = new AstRunner(new AstContext(_scope, _factory, _collector));
        var astJobs = Math.Max(1, _options.Jobs / 2);
        var tidyTask = MeasureAsync("clang-tidy", () => tidy.RunAsync(units, _options.Jobs, _request.Deadline, token));
        var astTask = MeasureAsync("libclang", () => ast.RunAsync(units, astJobs, _request.Deadline, token));
        await Task.WhenAll(tidyTask, astTask);
    }

    private string WriteTidyConfig()
    {
        var path = Path.Combine(_workFolder, WorkConfigFileName);
        File.WriteAllText(path, LoadTidyConfig().ToYaml());
        return path;
    }

    // rules/cpp.clang-tidy에 rule-keeper.json의 cpp.clangTidy를 합친 것.
    private TidyConfig LoadTidyConfig()
    {
        var basePath = Path.Combine(CppToolFiles.GetRulesFolder(_request.ToolRoot), TidyConfig.FileName);
        var config = TidyConfig.Parse(File.ReadAllText(basePath));
        config.Apply(_options.TidyChecks, _options.TidyOptions);
        return config;
    }

    private async Task MeasureAsync(string name, Func<Task> action)
    {
        var stopwatch = Stopwatch.StartNew();
        await action();
        await LogAsync($"[cpp] {name} {stopwatch.Elapsed.TotalSeconds:F1}초");
    }

    // 바뀐 파일만 볼 때는 바뀐 파일, 저장소 전체를 볼 때는 libclang이 본 파일(소스 + 저장소 안 헤더).
    private Int32 RunTextRules(CheckPlan plan, IReadOnlyList<string> enabledChecks)
    {
        var files = _scope.IsChangedOnly
            ? _request.ChangedFiles!.Where(file => !_scope.IsExcluded(file))
            : _collector.GetSeenFiles()
                .Concat(plan.Units.Select(unit => _scope.ToReportPath(unit.File)!))
                .Concat(plan.TextOnlyFiles);
        var paths = files.Where(file => file is not null).Distinct(StringComparer.Ordinal).ToList();
        var suppressionScanner = new SuppressionScanner(enabledChecks);
        foreach (var path in paths)
        {
            TextRules.Check(_factory, _collector, suppressionScanner, _scope.ToFullPath(path), path);
        }

        return paths.Count;
    }

    // NOLINT 이유 검사(RKCPP019)가 볼 켜진 검사 목록. 엔진보다 먼저 얻어, 엔진이 시간 상한 가까이 끝나도 목록 때문에 실패하지 않게 한다.
    // 얻지 못하면 C++ 검사가 끝나지 않은 것으로 센다(다른 도구 실패와 같게 C++ 위반은 막지 않고 사람에게 알린다).
    private async Task<IReadOnlyList<string>> ListEnabledChecksAsync(LlvmTools tools, CancellationToken token)
    {
        var enabledChecks = await TidyRunner.ListEnabledChecksAsync(
            tools.ClangTidy, WriteTidyConfig(), _workFolder, _request.Deadline, token);
        if (enabledChecks is null)
        {
            _collector.AddFailure(
                "clang-tidy --list-checks로 켜진 검사 목록을 얻지 못했다. " +
                "NOLINT 이유를 다 확인하지 못해 C++ 검사를 끝나지 않은 것으로 보고 C++ 위반을 막지 않는다");
        }

        return enabledChecks ?? [];
    }

    private CheckerResult CreateResult(CheckPlan plan, Int32 headerUnitCount, Int32 textFileCount)
    {
        var violations = NolintFilter.Apply(_scope, _collector.GetViolations());
        var failures = _collector.GetFailures();
        return new CheckerResult
        {
            Language = CppChecker.LanguageName,
            IsCompleted = failures.Count == 0,
            Violations = violations,
            Suppressions = _collector.GetSuppressions(),
            Failures = failures,
            Notices = plan.Notices,
            AnalyzedUnits =
            [
                $"cpp: 컴파일 단위 {plan.Units.Count + headerUnitCount}개(clang-tidy, libclang)",
                $"cpp: 텍스트 규칙 파일 {textFileCount}개",
            ],
        };
    }

    private async Task LogAsync(string message)
    {
        await _request.Log.WriteLineAsync(message);
    }
}

using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;

namespace RuleKeeper.Tests;

[TestClass]
public sealed class EngineTests
{
    private const string Config = """{ "fake": {}, "exclude": ["skip/**"] }""";

    [TestMethod]
    public async Task ExcludedPathsAreNotReportedAsync()
    {
        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("a.fake", "BAD\n");
        repo.Write("skip/b.fake", "BAD\n");
        repo.Write("src/gen/c.fake", "BAD\n");
        var run = await RunAsync(new FakeChecker(), repo.Root, null);
        Assert.AreEqual(ExitCodes.Violations, run.Report.ExitCode);
        Assert.AreEqual("a.fake", run.Report.Violations.Single().Path);
    }

    [TestMethod]
    public async Task BaselineAndChangedFilesDecideBlockingAsync()
    {
        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("a.fake", "BAD old\n");
        repo.Write("b.fake", "BAD other\n");
        var first = await RunAsync(new FakeChecker(), repo.Root, null);
        BaselineMatcher.Create(first.Violations, new SourceLineReader(repo.Root)).Save(repo.Root);

        repo.Write("a.fake", "// 줄이 밀렸다\nBAD old\nBAD new\n");
        var run = await RunAsync(new FakeChecker(), repo.Root, ["a.fake"]);
        var blockingViolations = run.Report.BlockingViolations.ToList();
        Assert.AreEqual(1, blockingViolations.Count);
        Assert.AreEqual(3, blockingViolations[0].Line);
        Assert.AreEqual(ExitCodes.Violations, run.Report.ExitCode);
        Assert.AreEqual(2, run.Report.Baseline.Existing);
    }

    [TestMethod]
    public async Task DuplicatedViolationsAreCountedOnceAsync()
    {
        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("a.fake", "BAD\nBAD\n");
        var run = await RunAsync(new FakeChecker { IsDuplicating = true }, repo.Root, null);
        Assert.AreEqual(2, run.Violations.Count);
        Assert.AreEqual(2, run.Report.Violations.Count);
        var baseline = BaselineMatcher.Create(run.Violations, new SourceLineReader(repo.Root));
        Assert.AreEqual(2, baseline.Entries.Single().Count);
    }

    [TestMethod]
    public async Task InfoIsReportedButNotBlockingAsync()
    {
        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("a.fake", "BAD\n");
        var run = await RunAsync(new FakeChecker { Severity = Severity.Info }, repo.Root, null);
        Assert.AreEqual(ExitCodes.Passed, run.Report.ExitCode);
        Assert.AreEqual(1, run.Report.Violations.Count);
    }

    [TestMethod]
    public async Task FailuresAndBadConfigGiveExitCodeTwoAsync()
    {
        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write(RuleKeeperConfig.FileName, Config);
        var failed = await RunAsync(new FakeChecker { FailureMessage = "도구 없음" }, repo.Root, null);
        Assert.AreEqual(ExitCodes.Failed, failed.Report.ExitCode);

        repo.Write(RuleKeeperConfig.FileName, """{ "unknown": {} }""");
        var broken = await RunAsync(new FakeChecker(), repo.Root, null);
        Assert.AreEqual(ExitCodes.Failed, broken.Report.ExitCode);
    }

    [TestMethod]
    public async Task UnchangedLanguageIsSkippedAsync()
    {
        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write(RuleKeeperConfig.FileName, Config);
        var checker = new FakeChecker();
        var run = await RunAsync(checker, repo.Root, ["README.md"]);
        Assert.AreEqual(0, checker.CallCount);
        Assert.AreEqual(ExitCodes.Passed, run.Report.ExitCode);
    }

    [TestMethod]
    public async Task ChangedFileWithOtherCaseStillBlocksOnWindowsAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("대소문자를 가리지 않는 파일 시스템에서만 뜻이 있다");
        }

        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("Src/a.fake", "BAD\n");
        var run = await RunAsync(new FakeChecker(), repo.Root, ["src/A.fake"]);
        Assert.AreEqual(ExitCodes.Violations, run.Report.ExitCode);
    }

    private static Task<CheckRun> RunAsync(FakeChecker checker, string root, IReadOnlyList<string>? changedFiles)
    {
        var engine = new CheckEngine([checker], root);
        var changedPaths = changedFiles?.ToHashSet(StringComparer.Ordinal);
        var options = new CheckOptions { RepoRoot = root, ChangedFiles = changedPaths };
        return engine.RunAsync(options, CancellationToken.None);
    }
}

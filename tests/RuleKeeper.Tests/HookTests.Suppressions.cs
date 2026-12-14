using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Hooks;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Tests;

// 규칙 끄기: 이유 없는 끄기는 막고, 이유를 적고 새로 끈 곳과 설정으로 끈 변경은 막지 않고 사람에게 알린다.
public sealed partial class HookTests
{
    [TestMethod]
    public async Task SuppressionWithoutReasonBlocksWithPolicyAsync()
    {
        using var repo = CreateRepoWithChange("b.fake", "OFF:\n");
        var response = await RunHookAsync(new FakeChecker(), repo, Input("s1", false));
        Assert.IsTrue(response.IsBlock);
        StringAssert.Contains(response.BlockReason, FakeChecker.NoReasonRuleId);
        StringAssert.Contains(response.BlockReason, "이유를 적고 끈다");
        StringAssert.Contains(response.BlockReason, "exclude");
    }

    [TestMethod]
    public async Task NewSuppressionWithReasonPassesWithNoticeAsync()
    {
        using var repo = CreateRepoWithChange("b.fake", "good\nOFF: 외부 계약이 정한 이름\n");
        var checker = new FakeChecker();
        var response = await RunHookAsync(checker, repo, Input("s1", false));
        Assert.IsFalse(response.IsBlock);
        StringAssert.Contains(response.SystemMessage, "b.fake:2");
        StringAssert.Contains(response.SystemMessage, "외부 계약이 정한 이름");
        StringAssert.Contains(response.SystemMessage, FakeChecker.RuleId);

        var report = JsonFiles.Read<CheckReport>(Path.Combine(ReportWriter.GetFolder(repo.Root), "report.json"));
        Assert.IsNotNull(report);
        Assert.HasCount(1, report.Suppressions);
        Assert.IsTrue(report.Suppressions[0].IsNew);
        var markdown = File.ReadAllText(Path.Combine(ReportWriter.GetFolder(repo.Root), "report.md"));
        StringAssert.Contains(markdown, "외부 계약이 정한 이름");

        Assert.AreEqual(HookResponse.Allow, await RunHookAsync(checker, repo, Input("s1", false)));
    }

    [TestMethod]
    public async Task BaselinedSuppressionIsSilentAsync()
    {
        using var repo = TempRepo.Create();
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("a.fake", "OFF: 예전에 끈 곳\n");
        repo.Commit();
        var run = await new CheckEngine([new FakeChecker()], repo.Root)
            .RunAsync(new CheckOptions { RepoRoot = repo.Root }, CancellationToken.None);
        var pseudoViolations = run.Suppressions.Select(suppression => suppression.ToFingerprintViolation()).ToList();
        BaselineMatcher.Create(pseudoViolations, new SourceLineReader(repo.Root)).Save(repo.Root);
        repo.Commit("baseline");

        repo.Write("a.fake", "good\nOFF: 예전에 끈 곳\n");
        Assert.AreEqual(HookResponse.Allow, await RunHookAsync(new FakeChecker(), repo, Input("s1", false)));

        repo.Write("a.fake", "good\nOFF: 예전에 끈 곳\nOFF: 새로 끈 곳\n");
        var response = await RunHookAsync(new FakeChecker(), repo, Input("s1", false));
        Assert.IsFalse(response.IsBlock);
        StringAssert.Contains(response.SystemMessage, "새로 끈 곳");
        Assert.IsFalse(response.SystemMessage!.Contains("예전에 끈 곳", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ConfigExcludeIsNotifiedWithoutBlockingAsync()
    {
        using var repo = CreateRepoWithChange("b.fake", "good\n");
        repo.Write(RuleKeeperConfig.FileName, """{ "exclude": ["vendor/**"], "fake": {} }""");
        var response = await RunHookAsync(new FakeChecker(), repo, Input("s1", false));
        Assert.IsFalse(response.IsBlock);
        StringAssert.Contains(response.SystemMessage, "vendor/**");
        var report = JsonFiles.Read<CheckReport>(Path.Combine(ReportWriter.GetFolder(repo.Root), "report.json"));
        Assert.HasCount(1, report!.ConfigDisables);
    }

    [TestMethod]
    public async Task ConfigOnlyChangeIsNotifiedOnceAsync()
    {
        using var repo = TempRepo.Create();
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("a.fake", "good\n");
        repo.Commit();
        repo.Write(RuleKeeperConfig.FileName, """{ "exclude": ["third_party/**"], "fake": {} }""");
        var checker = new FakeChecker();
        var response = await RunHookAsync(checker, repo, Input("s1", false));
        Assert.IsFalse(response.IsBlock);
        StringAssert.Contains(response.SystemMessage, "third_party/**");
        Assert.AreEqual(0, checker.CallCount);

        Assert.AreEqual(HookResponse.Allow, await RunHookAsync(checker, repo, Input("s1", false)));
    }

    private static TempRepo CreateRepoWithChange(string path, string content)
    {
        var repo = TempRepo.Create();
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("a.fake", "good\n");
        repo.Commit();
        repo.Write(path, content);
        return repo;
    }
}

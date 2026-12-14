using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Hooks;

namespace RuleKeeper.Tests;

// 훅이 사람에게만 알려야 할 때(검사 실패, baseline 손상)와 여러 세션·여러 실행이 겹칠 때.
public sealed partial class HookTests
{
    [TestMethod]
    public async Task AlternatingSessionsStillReleaseAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var checker = new FakeChecker();
        for (var attempt = 1; attempt <= HookRunner.MaxConsecutiveBlocks; attempt++)
        {
            Assert.IsTrue((await RunHookAsync(checker, repo, Input("s1", attempt > 1))).IsBlock, $"s1 {attempt}번째");
            Assert.IsTrue((await RunHookAsync(checker, repo, Input("s2", attempt > 1))).IsBlock, $"s2 {attempt}번째");
        }

        Assert.IsFalse((await RunHookAsync(checker, repo, Input("s1", true))).IsBlock);
        Assert.IsFalse((await RunHookAsync(checker, repo, Input("s2", true))).IsBlock);
    }

    [TestMethod]
    public async Task ViolationsFromFailedCheckDoNotBlockAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var checker = new FakeChecker { FailureMessage = "일부 빌드 실패", IsReturningViolationsOnFailure = true };
        var response = await RunHookAsync(checker, repo, Input("s1", false));
        Assert.IsFalse(response.IsBlock);
        StringAssert.Contains(response.SystemMessage, "일부 빌드 실패");
    }

    [TestMethod]
    public async Task BrokenBaselineDoesNotBlockAsync()
    {
        using var repo = TempRepo.Create();
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("b.fake", "BAD known\n");
        repo.Commit();
        var engine = new CheckEngine([new FakeChecker()], repo.Root);
        var run = await engine.RunAsync(new CheckOptions { RepoRoot = repo.Root }, CancellationToken.None);
        BaselineMatcher.Create(run.Violations, new SourceLineReader(repo.Root)).Save(repo.Root);
        repo.Commit("baseline");

        repo.Write(BaselineFile.FileName, "<<<<<<< HEAD\n{ broken\n");
        repo.Write("b.fake", "// 위에 한 줄\nBAD known\n");
        var response = await RunHookAsync(new FakeChecker(), repo, Input("s1", false));
        Assert.IsFalse(response.IsBlock);
        StringAssert.Contains(response.SystemMessage, BaselineFile.FileName);
    }

    [TestMethod]
    public async Task CheckInputChangeChecksAgainAsync()
    {
        using var repo = CreateRepoWithBadChange();
        repo.Write("b.fake", "good\n");
        var checker = new FakeChecker();
        Assert.AreEqual(HookResponse.Allow, await RunHookAsync(checker, repo, Input("s1", false)));
        repo.Write(".editorconfig", "root = true\n");
        repo.Write("sub/.editorconfig", "[*]\n");
        await RunHookAsync(checker, repo, Input("s1", false));
        Assert.AreEqual(2, checker.CallCount);
    }

    [TestMethod]
    public async Task AmendedCommitWithoutUpstreamIsCheckedAsync()
    {
        using var repo = TempRepo.Create();
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("a.fake", "good\n");
        repo.Commit();
        repo.Write("a.fake", "good too\n");
        repo.Commit("second");
        Assert.AreEqual(HookResponse.Allow, await RunHookAsync(new FakeChecker(), repo, Input("s1", false)));

        repo.Write("b.fake", "BAD\n");
        repo.Git("add", "-A");
        repo.Git("commit", "-q", "--amend", "-m", "amended");
        Assert.IsTrue((await RunHookAsync(new FakeChecker(), repo, Input("s1", false))).IsBlock);
    }

    [TestMethod]
    public async Task ConcurrentHooksOnSameRepoRunOneAtATimeAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var checker = new FakeChecker { Delay = TimeSpan.FromSeconds(1) };
        var first = RunHookAsync(checker, repo, Input("s1", false));
        var second = RunHookAsync(checker, repo, Input("s2", false));
        var responses = await Task.WhenAll(first, second);
        Assert.AreEqual(1, checker.MaxRunningCount);
        Assert.IsTrue(responses.All(response => response.IsBlock));
    }
}

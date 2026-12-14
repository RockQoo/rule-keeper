using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Hooks;

namespace RuleKeeper.Tests;

// 훅 상태(.rule-keeper/hook-state.json)는 남았는데 rule-keeper.json이 없어진 저장소: 막지 않고 사람에게 한 번 알린다.
public sealed partial class HookTests
{
    [TestMethod]
    public async Task RemovedConfigIsNotifiedOnceAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var checker = new FakeChecker();
        Assert.IsTrue((await RunHookAsync(checker, repo, Input("s1", false))).IsBlock);

        File.Delete(Path.Combine(repo.Root, RuleKeeperConfig.FileName));
        var first = await RunHookAsync(checker, repo, Input("s1", true));
        Assert.IsFalse(first.IsBlock);
        StringAssert.Contains(first.SystemMessage, RuleKeeperConfig.FileName);
        StringAssert.Contains(first.SystemMessage, repo.Root);

        var second = await RunHookAsync(checker, repo, Input("s1", false));
        Assert.AreEqual(HookResponse.Allow, second);
        Assert.AreEqual(1, checker.CallCount);
    }

    [TestMethod]
    public async Task ConfigRemovedAgainIsNotifiedAgainAsync()
    {
        using var repo = CreateRepoWithBadChange();
        repo.Write("b.fake", "good\n");
        var checker = new FakeChecker();
        var configPath = Path.Combine(repo.Root, RuleKeeperConfig.FileName);
        Assert.AreEqual(HookResponse.Allow, await RunHookAsync(checker, repo, Input("s1", false)));
        File.Delete(configPath);
        Assert.IsNotNull((await RunHookAsync(checker, repo, Input("s1", false))).SystemMessage);

        repo.Write(RuleKeeperConfig.FileName, Config);
        Assert.AreEqual(HookResponse.Allow, await RunHookAsync(checker, repo, Input("s1", false)));
        File.Delete(configPath);
        var again = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(again.SystemMessage, RuleKeeperConfig.FileName);
    }

    [TestMethod]
    public async Task WorkspaceNotifiesOnlyRepoThatLostConfigAsync()
    {
        using var workspace = TempRepo.Create(isGitRepo: false);
        using var lostRepo = CreateRepoWithBadChange();
        using var plainRepo = TempRepo.Create();
        plainRepo.Write("a.fake", "BAD\n");
        var checker = new FakeChecker();
        Assert.IsTrue((await RunHookAsync(checker, lostRepo, Input("s1", false))).IsBlock);
        File.Delete(Path.Combine(lostRepo.Root, RuleKeeperConfig.FileName));

        var lostChild = MoveIntoWorkspace(lostRepo, workspace, "lost");
        var plainChild = MoveIntoWorkspace(plainRepo, workspace, "plain");
        try
        {
            var runner = CreateRunner(checker, workspace.Root, []);
            var response = await runner.RunAsync(Input("s1", false, workspace.Root), CancellationToken.None);
            Assert.IsFalse(response.IsBlock);
            StringAssert.Contains(response.SystemMessage, lostChild);
            Assert.IsFalse(response.SystemMessage!.Contains(plainChild, StringComparison.Ordinal));

            var second = await runner.RunAsync(Input("s1", false, workspace.Root), CancellationToken.None);
            Assert.AreEqual(HookResponse.Allow, second);
        }
        finally
        {
            Directory.Move(lostChild, lostRepo.Root);
            Directory.Move(plainChild, plainRepo.Root);
        }
    }

    private static string MoveIntoWorkspace(TempRepo repo, TempRepo workspace, string name)
    {
        var child = Path.Combine(workspace.Root, "Projects", name);
        Directory.CreateDirectory(Path.GetDirectoryName(child)!);
        Directory.Move(repo.Root, child);
        return child;
    }

    [TestMethod]
    public async Task BlockMessageForbidsRemovingConfigAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var response = await RunHookAsync(new FakeChecker(), repo, Input("s1", false));
        StringAssert.Contains(response.BlockReason, "지우거나");
    }
}

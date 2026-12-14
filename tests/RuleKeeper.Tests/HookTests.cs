using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Hooks;

namespace RuleKeeper.Tests;

[TestClass]
public sealed partial class HookTests
{
    private const string Config = """{ "fake": {} }""";

    [TestMethod]
    public void PayloadIsParsed()
    {
        var payload = HookPayload.Parse("""
            {"session_id":"s1","cwd":"C:/w","hook_event_name":"Stop","stop_hook_active":true,"transcript_path":"x"}
            """);
        Assert.AreEqual(new HookPayload("s1", "C:/w", "Stop", true), payload);
        Assert.AreEqual(HookPayload.Empty, HookPayload.Parse("  "));
        Assert.IsNull(HookPayload.Parse("not json"));
        Assert.IsNull(HookPayload.Parse("[1]"));
    }

    [TestMethod]
    public void ResponseJsonHasHookFields()
    {
        Assert.AreEqual(string.Empty, HookResponse.Allow.ToJson());
        Assert.AreEqual("""{"decision":"block","reason":"고친다"}""", new HookResponse("고친다", null).ToJson());
        Assert.AreEqual("""{"systemMessage":"알림"}""", new HookResponse(null, "알림").ToJson());
    }

    [TestMethod]
    public async Task DisableSwitchDoesNothingAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var checker = new FakeChecker();
        var environmentVariables = new Dictionary<string, string> { [HookRunner.DisableVariable] = "1" };
        var response = await RunHookAsync(checker, repo, Input("s1", false), environmentVariables);
        Assert.AreEqual(HookResponse.Allow, response);
        Assert.AreEqual(0, checker.CallCount);
    }

    [TestMethod]
    public async Task NonJsonInputIsReportedWithoutBlockingAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var response = await RunHookAsync(new FakeChecker(), repo, "not json");
        Assert.IsFalse(response.IsBlock);
        Assert.IsNotNull(response.SystemMessage);
    }

    [TestMethod]
    public async Task RepoWithoutConfigIsSkippedAsync()
    {
        using var repo = TempRepo.Create();
        repo.Write("a.fake", "BAD\n");
        var checker = new FakeChecker();
        var response = await RunHookAsync(checker, repo, Input("s1", false));
        Assert.AreEqual(HookResponse.Allow, response);
        Assert.AreEqual(0, checker.CallCount);
    }

    [TestMethod]
    public async Task RepoWithoutCodeChangesIsSkippedAsync()
    {
        using var repo = TempRepo.Create();
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("a.fake", "BAD\n");
        repo.Commit();
        repo.Write("README.md", "문서만 바꿨다\n");
        var checker = new FakeChecker();
        var response = await RunHookAsync(checker, repo, Input("s1", false));
        Assert.AreEqual(HookResponse.Allow, response);
        Assert.AreEqual(0, checker.CallCount);
    }

    [TestMethod]
    public async Task NewViolationBlocksWithListAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var response = await RunHookAsync(new FakeChecker(), repo, Input("s1", false));
        Assert.IsTrue(response.IsBlock);
        StringAssert.Contains(response.BlockReason, "FAKE001");
        StringAssert.Contains(response.BlockReason, "b.fake:1");
        StringAssert.Contains(response.ToJson(), "\"decision\":\"block\"");
    }

    [TestMethod]
    public async Task ReleasesAfterThreeBlocksAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var checker = new FakeChecker();
        for (var attempt = 1; attempt <= HookRunner.MaxConsecutiveBlocks; attempt++)
        {
            var blocked = await RunHookAsync(checker, repo, Input("s1", attempt > 1));
            Assert.IsTrue(blocked.IsBlock, $"{attempt}번째");
        }

        var released = await RunHookAsync(checker, repo, Input("s1", true));
        Assert.IsFalse(released.IsBlock);
        StringAssert.Contains(released.SystemMessage, "FAKE001");

        var nextTurn = await RunHookAsync(checker, repo, Input("s1", false));
        Assert.IsTrue(nextTurn.IsBlock);
    }

    [TestMethod]
    public async Task BlockCountIsKeptPerSessionAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var checker = new FakeChecker();
        await RunHookAsync(checker, repo, Input("s1", false));
        await RunHookAsync(checker, repo, Input("s1", true));
        await RunHookAsync(checker, repo, Input("s2", true));
        var state = HookState.Load(repo.Root);
        Assert.AreEqual(1, state.GetBlocks("s2"));
        Assert.AreEqual(2, state.GetBlocks("s1"));

        await RunHookAsync(checker, repo, Input("s1", false));
        Assert.AreEqual(1, HookState.Load(repo.Root).GetBlocks("s1"));
    }

    [TestMethod]
    public async Task PassedStateIsNotCheckedAgainAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var checker = new FakeChecker();
        Assert.IsTrue((await RunHookAsync(checker, repo, Input("s1", false))).IsBlock);
        repo.Write("b.fake", "fixed\n");
        Assert.AreEqual(HookResponse.Allow, await RunHookAsync(checker, repo, Input("s1", true)));
        Assert.AreEqual(2, checker.CallCount);

        Assert.AreEqual(HookResponse.Allow, await RunHookAsync(checker, repo, Input("s1", false)));
        Assert.AreEqual(2, checker.CallCount);

        repo.Write("b.fake", "BAD again\n");
        Assert.IsTrue((await RunHookAsync(checker, repo, Input("s1", false))).IsBlock);
    }

    [TestMethod]
    public async Task ToolFailureDoesNotBlockAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var checker = new FakeChecker { FailureMessage = "빌드 실패" };
        var response = await RunHookAsync(checker, repo, Input("s1", false));
        Assert.IsFalse(response.IsBlock);
        StringAssert.Contains(response.SystemMessage, "빌드 실패");
    }

    [TestMethod]
    public async Task OldViolationsAndUnchangedFilesDoNotBlockAsync()
    {
        using var repo = TempRepo.Create();
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("a.fake", "BAD committed\n");
        repo.Write("b.fake", "BAD known\n");
        repo.Commit();
        var engine = new CheckEngine([new FakeChecker()], repo.Root);
        var options = new CheckOptions { RepoRoot = repo.Root };
        var run = await engine.RunAsync(options, CancellationToken.None);
        BaselineMatcher.Create(run.Violations, new SourceLineReader(repo.Root)).Save(repo.Root);
        repo.Commit("baseline");

        repo.Write("b.fake", "// 위에 한 줄\nBAD known\n");
        var response = await RunHookAsync(new FakeChecker(), repo, Input("s1", false));
        Assert.AreEqual(HookResponse.Allow, response);
    }

    [TestMethod]
    public async Task WorkspaceFolderFindsChildReposAsync()
    {
        using var workspace = TempRepo.Create(isGitRepo: false);
        using var repo = CreateRepoWithBadChange();
        var child = Path.Combine(workspace.Root, "Projects", "one");
        Directory.CreateDirectory(Path.GetDirectoryName(child)!);
        Directory.Move(repo.Root, child);
        try
        {
            var runner = CreateRunner(new FakeChecker(), workspace.Root, []);
            var response = await runner.RunAsync(Input("s1", false, workspace.Root), CancellationToken.None);
            Assert.IsTrue(response.IsBlock);
        }
        finally
        {
            Directory.Move(child, repo.Root);
        }
    }

    [TestMethod]
    public async Task OtherEventsAreIgnoredAsync()
    {
        using var repo = CreateRepoWithBadChange();
        var input = $$"""{"session_id":"s1","cwd":{{Quote(repo.Root)}},"hook_event_name":"PreToolUse"}""";
        Assert.AreEqual(HookResponse.Allow, await RunHookAsync(new FakeChecker(), repo, input));
    }

    private static TempRepo CreateRepoWithBadChange()
    {
        var repo = TempRepo.Create();
        repo.Write(RuleKeeperConfig.FileName, Config);
        repo.Write("a.fake", "good\n");
        repo.Commit();
        repo.Write("b.fake", "BAD\n");
        return repo;
    }

    private static Task<HookResponse> RunHookAsync(
        FakeChecker checker,
        TempRepo repo,
        string input,
        Dictionary<string, string>? environmentVariables = null)
    {
        var runner = CreateRunner(checker, repo.Root, environmentVariables ?? []);
        var text = input.Replace("<cwd>", Quote(repo.Root), StringComparison.Ordinal);
        return runner.RunAsync(text, CancellationToken.None);
    }

    private static HookRunner CreateRunner(
        FakeChecker checker,
        string directory,
        Dictionary<string, string> environmentVariables)
    {
        var engine = new CheckEngine([checker], directory);
        return new HookRunner(engine, directory, name => environmentVariables.GetValueOrDefault(name), directory);
    }

    private static string Input(string sessionId, bool isActive, string? cwd = null)
    {
        var cwdText = cwd is null ? "<cwd>" : Quote(cwd);
        var activeText = isActive ? "true" : "false";
        return $$"""
            {"session_id":"{{sessionId}}","cwd":{{cwdText}},"hook_event_name":"Stop","stop_hook_active":{{activeText}}}
            """;
    }

    private static string Quote(string value)
    {
        return System.Text.Json.JsonSerializer.Serialize(value);
    }
}

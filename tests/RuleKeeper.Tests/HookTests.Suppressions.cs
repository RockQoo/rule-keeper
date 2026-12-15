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

    // 커밋하지 않은 채 다른 파일만 고쳐 다시 끝내도 이미 알린 끈 곳은 다시 알리지 않는다.
    [TestMethod]
    public async Task NotifiedSuppressionIsNotRepeatedAsync()
    {
        using var repo = CreateRepoWithChange("b.fake", "OFF: 외부 계약이 정한 이름\n");
        var checker = new FakeChecker();
        var first = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(first.SystemMessage, "외부 계약이 정한 이름");

        repo.Write("c.fake", "good\n");
        var second = await RunHookAsync(checker, repo, Input("s1", false));
        Assert.AreEqual(2, checker.CallCount);
        Assert.IsFalse(second.SystemMessage?.Contains("외부 계약이 정한 이름") ?? false, second.SystemMessage);

        repo.Write("c.fake", "OFF: 새로 끈 곳\n");
        var third = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(third.SystemMessage, "새로 끈 곳");
        Assert.IsFalse(third.SystemMessage!.Contains("외부 계약이 정한 이름", StringComparison.Ordinal));
    }

    // 같은 파일에 같은 규칙·같은 이유로 하나 더 끄면 그 하나는 새로 알린다.
    [TestMethod]
    public async Task SameReasonSuppressionAddedLaterIsNotifiedAsync()
    {
        using var repo = CreateRepoWithChange("b.fake", "OFF: 같은 이유\n");
        var checker = new FakeChecker();
        var first = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(first.SystemMessage, "b.fake:1");

        repo.Write("b.fake", "OFF: 같은 이유\ngood\nOFF: 같은 이유\n");
        var second = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(second.SystemMessage, "b.fake:3");
        Assert.IsFalse(second.SystemMessage!.Contains("b.fake:1", StringComparison.Ordinal), second.SystemMessage);
    }

    // 같은 이유로 하나 더 끈 곳이 이미 알린 것보다 위에 생겨도 새로 끈 줄을 알린다(앞뒤 줄로 짝짓는다).
    [TestMethod]
    public async Task SameReasonSuppressionAddedAboveIsNotifiedAsync()
    {
        using var repo = CreateRepoWithChange("b.fake", "good\nOFF: 같은 이유\n");
        var checker = new FakeChecker();
        var first = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(first.SystemMessage, "b.fake:2");

        repo.Write("b.fake", "OFF: 같은 이유\nother\ngood\nOFF: 같은 이유\n");
        var second = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(second.SystemMessage, "b.fake:1");
        Assert.IsFalse(second.SystemMessage!.Contains("b.fake:4", StringComparison.Ordinal), second.SystemMessage);
    }

    // 이미 알린 끈 곳의 끈 줄만 바뀌고(앞뒤 줄은 그대로) 같은 이유로 옛 줄과 같은 모양을 새로 끄면,
    // 앞뒤 줄이 같은 것을 옛 것으로 보고 새로 끈 줄을 알린다.
    [TestMethod]
    public async Task SuppressionWithChangedLineIsMatchedByNeighborsAsync()
    {
        using var repo = CreateRepoWithChange("b.fake", "good\nx OFF: 같은 이유\nnext\n");
        var checker = new FakeChecker();
        var first = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(first.SystemMessage, "b.fake:2");

        repo.Write("b.fake", "x OFF: 같은 이유\nmid\ngood\ny OFF: 같은 이유\nnext\n");
        var second = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(second.SystemMessage, "b.fake:1");
        Assert.IsFalse(second.SystemMessage!.Contains("b.fake:4", StringComparison.Ordinal), second.SystemMessage);
    }

    // 이미 알린 끈 곳의 앞뒤 줄 하나만 바뀌고 같은 이유로 옛 앞뒤 줄({, })과 같은 곳에 새로 끄면,
    // 끈 줄과 남은 앞뒤 줄 하나가 같은 것을 옛 것으로 보고 새로 끈 줄을 알린다.
    [TestMethod]
    public async Task SuppressionWithChangedNeighborIsMatchedByLineAsync()
    {
        using var repo = CreateRepoWithChange("b.fake", "{\na OFF: 같은 이유\n}\n");
        var checker = new FakeChecker();
        var first = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(first.SystemMessage, "b.fake:2");

        repo.Write("b.fake", "{\na OFF: 같은 이유\nmore\n}\n{\nb OFF: 같은 이유\n}\n");
        var second = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(second.SystemMessage, "b.fake:6");
        Assert.IsFalse(second.SystemMessage!.Contains("b.fake:2", StringComparison.Ordinal), second.SystemMessage);
    }

    // 이미 알린 끈 곳의 바로 위 줄에 같은 이유로 하나 더 꺼도(앞뒤 줄이 둘 다 바뀌어도) 새로 끈 줄을 알린다.
    [TestMethod]
    public async Task SameReasonSuppressionAddedRightAboveIsNotifiedAsync()
    {
        using var repo = CreateRepoWithChange("b.fake", "good\na OFF: 같은 이유\nnext\n");
        var checker = new FakeChecker();
        var first = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(first.SystemMessage, "b.fake:2");

        repo.Write("b.fake", "good\nb OFF: 같은 이유\na OFF: 같은 이유\nnext\n");
        var second = await RunHookAsync(checker, repo, Input("s1", false));
        StringAssert.Contains(second.SystemMessage, "b.fake:2");
        Assert.IsFalse(second.SystemMessage!.Contains("b.fake:3", StringComparison.Ordinal), second.SystemMessage);
    }

    // 이전 버전이 남긴 훅 상태의 열쇠(지문 없음, 앞뒤 줄 지문만, 끈 줄과 앞뒤 줄 지문)도 이미 알린 것으로 알아본다.
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public async Task SuppressionNotifiedByOlderVersionIsNotRepeatedAsync(Int32 fingerprintCount)
    {
        using var repo = CreateRepoWithChange("b.fake", "good\nOFF: 같은 이유\n");
        var oldKey = string.Join('\n', "b.fake", "OFF", FakeChecker.RuleId, "같은 이유");
        var neighbors = Fingerprint.Compute("SUPPRESSION-NEIGHBORS", "b.fake", "good\n");
        if (fingerprintCount == 1)
        {
            oldKey += "\n" + neighbors;
        }
        else if (fingerprintCount == 2)
        {
            oldKey += "\n" + LineFingerprint("OFF: 같은 이유") + " " + neighbors;
        }

        new HookState { NotifiedSuppressions = [oldKey] }.Save(repo.Root);
        var response = await RunHookAsync(new FakeChecker(), repo, Input("s1", false));
        Assert.IsFalse(response.SystemMessage?.Contains("같은 이유") ?? false, response.SystemMessage);
    }

    // 이전 버전의 두 지문 열쇠는 끈 줄 지문으로 짝짓는다: 같은 이유로 끈 곳 둘 가운데 둘째 줄 지문이 든 열쇠면 첫째를 알린다.
    [TestMethod]
    public async Task OlderVersionKeyIsMatchedByLineFingerprintAsync()
    {
        using var repo = CreateRepoWithChange("b.fake", "a OFF: 같은 이유\ngood\nb OFF: 같은 이유\n");
        var otherNeighbors = Fingerprint.Compute("SUPPRESSION-NEIGHBORS", "b.fake", "none\nnone");
        var oldKey = string.Join(
            '\n',
            "b.fake",
            "OFF",
            FakeChecker.RuleId,
            "같은 이유",
            LineFingerprint("b OFF: 같은 이유") + " " + otherNeighbors);
        new HookState { NotifiedSuppressions = [oldKey] }.Save(repo.Root);
        var response = await RunHookAsync(new FakeChecker(), repo, Input("s1", false));
        StringAssert.Contains(response.SystemMessage, "b.fake:1");
        Assert.IsFalse(response.SystemMessage!.Contains("b.fake:3", StringComparison.Ordinal), response.SystemMessage);
    }

    // 이전 버전 열쇠(앞뒤 줄 지문이 든 것)로 알린 끈 곳의 끈 줄만 바뀌고 같은 이유로 옛 줄과 같은 모양을 새로 끄면,
    // 업그레이드 직후 첫 검사에서도 앞뒤 줄이 같은 것을 옛 것으로 보고 새로 끈 줄을 알린다.
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    public async Task OlderVersionKeyIsMatchedByNeighborsAsync(Int32 fingerprintCount)
    {
        using var repo = CreateRepoWithChange("b.fake", "x OFF: 같은 이유\nmid\ngood\ny OFF: 같은 이유\nnext\n");
        var neighbors = Fingerprint.Compute("SUPPRESSION-NEIGHBORS", "b.fake", "good\nnext");
        var fingerprints = fingerprintCount == 2 ? LineFingerprint("x OFF: 같은 이유") + " " + neighbors : neighbors;
        var oldKey = string.Join('\n', "b.fake", "OFF", FakeChecker.RuleId, "같은 이유", fingerprints);
        new HookState { NotifiedSuppressions = [oldKey] }.Save(repo.Root);
        var response = await RunHookAsync(new FakeChecker(), repo, Input("s1", false));
        StringAssert.Contains(response.SystemMessage, "b.fake:1");
        Assert.IsFalse(response.SystemMessage!.Contains("b.fake:4", StringComparison.Ordinal), response.SystemMessage);
    }

    private static string LineFingerprint(string line)
    {
        return Fingerprint.Compute("SUPPRESSION-LINE", "b.fake", Fingerprint.NormalizeLine(line));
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

    // 새 위반을 baseline에 넣으면 막히지 않는다. 막지는 않되 사람에게 알린다.
    [TestMethod]
    public async Task BaselineGrowthIsNotifiedAsync()
    {
        using var repo = CreateRepoWithChange("b.fake", "BAD\n");
        var run = await new CheckEngine([new FakeChecker()], repo.Root)
            .RunAsync(new CheckOptions { RepoRoot = repo.Root }, CancellationToken.None);
        BaselineMatcher.Create(run.Violations, new SourceLineReader(repo.Root)).Save(repo.Root);

        var response = await RunHookAsync(new FakeChecker(), repo, Input("s1", false));
        Assert.IsFalse(response.IsBlock);
        StringAssert.Contains(response.SystemMessage, BaselineFile.FileName);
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

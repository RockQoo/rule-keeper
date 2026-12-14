using RuleKeeper.Cli;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Git;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Tests;

// 실패를 "변경 없음"이나 처리되지 않은 예외로 바꾸지 않는지, 동시에 써도 깨지지 않는지 본다.
[TestClass]
public sealed class ContractTests
{
    private const string Config = """{ "fake": {} }""";

    [TestMethod]
    public async Task CommittedChangesFailureIsNotEmptyAsync()
    {
        using var repo = TempRepo.Create();
        repo.Write("a.fake", "good\n");
        repo.Commit();
        const string missingCommit = "0123456789abcdef0123456789abcdef01234567";
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => GitClient.GetCommittedChangesAsync(repo.Root, missingCommit, CancellationToken.None));
    }

    [TestMethod]
    public void ConcurrentJsonWritesDoNotCollide()
    {
        using var repo = TempRepo.Create(isGitRepo: false);
        var path = Path.Combine(repo.Root, "state.json");
        const Int32 writerCount = 64;
        Parallel.For(0, writerCount, index => JsonFiles.Write(path, new[] { index }));
        Assert.IsNotNull(JsonFiles.Read<Int32[]>(path));
    }

    [TestMethod]
    public async Task CheckErrorGivesExitCodeTwoAsync()
    {
        using var folder = TempRepo.Create(isGitRepo: false);
        folder.Write(RuleKeeperConfig.FileName, Config);
        var error = new StringWriter();
        var application = new CliApplication(folder.Root, new StringWriter(), error, [new FakeChecker()]);
        string[] args = ["check", "--repo", folder.Root, "--changed-only"];
        var exitCode = await application.RunAsync(args, TextReader.Null, _ => null, CancellationToken.None);
        Assert.AreEqual(ExitCodes.Failed, exitCode);
        Assert.IsFalse(string.IsNullOrWhiteSpace(error.ToString()));
    }
}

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

    // 하위 폴더를 대상으로 볼 때도 커밋에 있는데 읽지 못한 파일(개체 손상)을 새 파일(null)로 보지 않는다.
    [TestMethod]
    public async Task UnreadableFileInSubfolderIsNotNewAsync()
    {
        using var repo = TempRepo.Create();
        repo.Write("sub/a.fake", "good\n");
        repo.Commit();
        var blob = repo.Git("rev-parse", "HEAD:sub/a.fake").Trim();
        var objectPath = Path.Combine(repo.Root, ".git", "objects", blob[..2], blob[2..]);
        File.SetAttributes(objectPath, FileAttributes.Normal);
        File.Delete(objectPath);
        var subfolder = Path.Combine(repo.Root, "sub");
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => GitClient.ShowFileAsync(subfolder, "HEAD", "sub/a.fake", CancellationToken.None));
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

using System.Diagnostics;
using RuleKeeper.Core.Processes;

namespace RuleKeeper.Tests;

[TestClass]
public sealed class ProcessTests
{
    // 부모는 곧바로 끝나고, 출력 핸들을 물려받은 손자 프로세스가 오래 남는 경우.
    [TestMethod]
    [Timeout(120_000, CooperativeCancellation = true)]
    public async Task InheritedOutputPipeDoesNotHangAsync()
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Inconclusive("cmd start /b로 손자 프로세스를 만든다");
        }

        var stopwatch = Stopwatch.StartNew();
        string[] arguments = ["/c", "echo parent& start /b ping -n 40 127.0.0.1"];
        var result = await ProcessRunner.RunAsync(
            "cmd.exe", arguments, Path.GetTempPath(), TimeSpan.FromSeconds(60), CancellationToken.None);
        Assert.IsLessThan(TimeSpan.FromSeconds(20), stopwatch.Elapsed);
        Assert.AreEqual(0, result.ExitCode);
        StringAssert.Contains(result.Output, "parent");
    }
}

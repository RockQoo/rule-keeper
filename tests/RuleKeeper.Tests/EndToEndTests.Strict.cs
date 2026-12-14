using RuleKeeper.Core.Checking;

namespace RuleKeeper.Tests;

// 경고를 오류로 다루는 대상 저장소(TreatWarningsAsErrors, MSBuildTreatWarningsAsErrors, AnalysisLevel)도
// rule-keeper가 붙인 규칙의 진단 때문에 컴파일이 멈추지 않고, 참조 관계의 모든 프로젝트가 분석된다.
public sealed partial class EndToEndTests
{
    private const string BrokenSource = """
        namespace StrictApp.Core;

        internal static class Broken
        {
            private static Int32 s_value = "text";
        }

        """;

    [TestMethod]
    [Timeout(600_000, CooperativeCancellation = true)]
    public async Task WarningsAsErrorsTargetIsAnalyzedEveryProjectAsync()
    {
        using var repo = CopyStrictSample();
        var (exitCode, output) = await RunCliAsync("check", "--repo", repo.Root);
        Assert.AreEqual(ExitCodes.Violations, exitCode, output);
        var foundKeys = ReadReport(repo.Root).Violations
            .Select(violation => $"{violation.Path}|{violation.RuleId}")
            .ToHashSet(StringComparer.Ordinal);
        foreach (var expected in new[]
        {
            "Core/Counter.cs|RKCS014",
            "Core/Counter.cs|RKCS011",
            "App/Program.cs|RKCS011",
            "App/Program.cs|IDE0007",
        })
        {
            Assert.Contains(expected, foundKeys, output);
        }
    }

    // 대상 자신의 진짜 컴파일 오류는 지금처럼 실행하지 못함(2)이다.
    [TestMethod]
    [Timeout(600_000, CooperativeCancellation = true)]
    public async Task WarningsAsErrorsTargetWithCompileErrorFailsAsync()
    {
        using var repo = CopyStrictSample();
        repo.Write("Core/Broken.cs", BrokenSource);
        var (exitCode, output) = await RunCliAsync("check", "--repo", repo.Root);
        Assert.AreEqual(ExitCodes.Failed, exitCode, output);
    }

    private static TempRepo CopyStrictSample()
    {
        var repo = TempRepo.Create();
        CopyFolder(Path.Combine(FindSourceRoot(), "samples", "StrictApp"), repo.Root);
        repo.Commit("strict sample");
        return repo;
    }
}

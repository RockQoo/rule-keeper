using RuleKeeper.Core.Checking;

namespace RuleKeeper.Tests;

// C++ 이름 규칙(RKCPP002, RKCPP003)을 C# 규칙(RKCS002, RKCS003)과 같은 기준으로 보는지 실제 검사기로 확인한다.
// 테스트마다 samples/CppNaming/src의 예제 파일을 임시 저장소에 복사해 검사하고, 파일의 "// @ID" 표시와 보고서를 비교한다
// (CppEndToEndTests와 같은 표시).
public sealed partial class CppEndToEndTests
{
    // RKCS002 BooleanMethodsMayStartWithTryAsync와 짝: bool을 돌려주는 함수는 출력 매개변수가 없어도 Try로 시작할 수 있다.
    // 템플릿 함수도 같다. 변수·멤버 bool은 Try로 시작할 수 없다(C#의 속성·필드와 같다).
    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task BooleanFunctionsMayStartWithTryAsync()
    {
        await AssertMarkedSamplesAsync("try_names.cpp");
    }

    // samples/CppNaming/src의 파일들을 임시 저장소 src/에 복사한다(시험용 표준 헤더는 samples/CppSample/sysinc).
    // .cpp만 컴파일 단위다. 검사가 끝났는지 확인하고 파일마다 표시와 보고서를 비교한다.
    private static async Task AssertMarkedSamplesAsync(params string[] fileNames)
    {
        await SkipWithoutLlvmAsync();
        using var repo = TempRepo.Create();
        var samples = Path.Combine(FindSourceRoot(), "samples");
        repo.Write("sysinc/fake_std.h", File.ReadAllText(Path.Combine(samples, "CppSample", "sysinc", "fake_std.h")));
        repo.Write("rule-keeper.json", SampleConfig);
        var paths = fileNames.Select(fileName => "src/" + fileName).ToList();
        foreach (var fileName in fileNames)
        {
            repo.Write("src/" + fileName, File.ReadAllText(Path.Combine(samples, "CppNaming", "src", fileName)));
        }

        WriteCompileCommands(repo.Root, paths.Where(path => path.EndsWith(".cpp", StringComparison.Ordinal)), "sysinc");
        repo.Commit("naming");
        var (exitCode, output) = await RunCliAsync("check", "--repo", repo.Root);
        Assert.AreNotEqual(ExitCodes.Failed, exitCode, output);
        var violations = ReadReport(repo.Root).Violations;
        var problems = paths
            .SelectMany(path => CompareFile(path, File.ReadAllLines(Path.Combine(repo.Root, path)), violations))
            .ToList();
        Assert.IsEmpty(problems, string.Join(Environment.NewLine, [.. problems, output]));
    }
}

using System.Text.Json;
using RuleKeeper.Cli;
using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Checking;

namespace RuleKeeper.Tests;

// samples/SampleApp을 임시 git 저장소로 복사해 실제 C# 검사기(빌드 + 분석기)로 끝까지 돌린다.
[TestClass]
public sealed partial class EndToEndTests
{
    [TestMethod]
    [Timeout(600_000, CooperativeCancellation = true)]
    public async Task SampleCheckBaselineAndNewViolationAsync()
    {
        using var repo = CopySample();
        var (exitCode, _) = await RunCliAsync("check", "--repo", repo.Root);
        Assert.AreEqual(ExitCodes.Violations, exitCode);
        var report = ReadReport(repo.Root);
        var rules = report.Violations.Select(violation => violation.RuleId).ToHashSet(StringComparer.Ordinal);
        foreach (var rule in new[] { "RKCS001", "RKCS005", "RKCS006", "RKCS008", "RKCS011", "RKCS014", "IDE0007" })
        {
            Assert.Contains(rule, rules);
        }

        Assert.IsFalse(report.Violations.Any(violation => violation.Path.Contains("Gen/", StringComparison.Ordinal)));
        Assert.IsFalse(report.Violations.Any(violation => violation.Path == "Shelf.cs"));

        Assert.AreEqual(ExitCodes.Passed, (await RunCliAsync("baseline", "--repo", repo.Root)).ExitCode);
        Assert.IsTrue(File.Exists(Path.Combine(repo.Root, BaselineFile.FileName)));
        Assert.AreEqual(ExitCodes.Passed, (await RunCliAsync("check", "--repo", repo.Root)).ExitCode);

        repo.Write("Added.cs", "namespace SampleApp;\n\ninternal sealed class Added\n{\n    private int _count;\n}\n");
        Assert.AreEqual(ExitCodes.Violations, (await RunCliAsync("check", "--repo", repo.Root)).ExitCode);
        var blockingViolations = ReadReport(repo.Root).Violations.Where(violation => violation.IsBlocking).ToList();
        Assert.IsTrue(blockingViolations.All(violation => violation.Path == "Added.cs"));
        Assert.IsTrue(blockingViolations.Any(violation => violation.RuleId == "RKCS011"));
    }

    [TestMethod]
    public async Task MissingConfigGivesExitCodeTwoAsync()
    {
        using var repo = TempRepo.Create();
        Assert.AreEqual(ExitCodes.Failed, (await RunCliAsync("check", "--repo", repo.Root)).ExitCode);
    }

    [TestMethod]
    public async Task HookCommandAlwaysEndsWithZeroAsync()
    {
        var output = new StringWriter();
        var application = new CliApplication(FindToolRoot(), output, new StringWriter());
        var input = new StringReader("not json");
        var exitCode = await application.RunAsync(["hook"], input, _ => null, CancellationToken.None);
        Assert.AreEqual(ExitCodes.Passed, exitCode);
        StringAssert.Contains(output.ToString(), "systemMessage");
    }

    // 대상 앱이 실행 중이라 출력 DLL이 잠겨 있어도 검사는 끝까지 돌고, 대상의 빌드 결과물(bin, obj의 DLL)은 그대로다.
    // obj의 캐시(*.cache)는 dotnet format이 프로젝트를 읽으며 다시 쓸 수 있어 비교하지 않는다.
    [TestMethod]
    [Timeout(600_000, CooperativeCancellation = true)]
    public async Task CheckLeavesTargetOutputAloneAsync()
    {
        using var repo = CopySample();
        var build = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            "dotnet", ["build", repo.Root, "-nologo", "-nodeReuse:false", "-p:UseSharedCompilation=false"])
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
        })!;
        await build.StandardOutput.ReadToEndAsync();
        await build.WaitForExitAsync();
        Assert.AreEqual(0, build.ExitCode);
        var dll = Path.Combine(repo.Root, "bin", "Debug", "net10.0", "SampleApp.dll");
        var originalOutputs = SnapshotOutputs(repo.Root);

        Int32 exitCode;
        string output;
        using (new FileStream(dll, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            (exitCode, output) = await RunCliAsync("check", "--repo", repo.Root);
        }

        Assert.AreEqual(ExitCodes.Violations, exitCode, output);
        CollectionAssert.AreEquivalent(originalOutputs, SnapshotOutputs(repo.Root));
    }

    private static List<string> SnapshotOutputs(string root)
    {
        return [.. new[] { "bin", "obj" }
            .Select(folder => Path.Combine(root, folder))
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            .Where(file => !file.EndsWith(".cache", StringComparison.Ordinal))
            .Select(file => $"{Path.GetRelativePath(root, file)}|{File.GetLastWriteTimeUtc(file).Ticks}")];
    }

    private static async Task<(Int32 ExitCode, string Output)> RunCliAsync(params string[] args)
    {
        var output = new StringWriter();
        var application = new CliApplication(FindToolRoot(), output, output);
        var exitCode = await application.RunAsync(args, TextReader.Null, _ => null, CancellationToken.None);
        return (exitCode, output.ToString());
    }

    private static ReportShape ReadReport(string root)
    {
        var text = File.ReadAllText(Path.Combine(root, ".rule-keeper", "report.json"));
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        return JsonSerializer.Deserialize<ReportShape>(text, options)!;
    }

    private static TempRepo CopySample()
    {
        var samples = Path.Combine(FindSourceRoot(), "samples");
        var repo = TempRepo.Create();
        CopyFolder(Path.Combine(samples, "SampleApp"), repo.Root);
        File.Copy(Path.Combine(samples, "Directory.Build.props"), Path.Combine(repo.Root, "Directory.Build.props"));
        File.Copy(Path.Combine(samples, "Directory.Build.targets"), Path.Combine(repo.Root, "Directory.Build.targets"));
        repo.Commit("sample");
        return repo;
    }

    private static void CopyFolder(string source, string target)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, file);
            var isOutput = relative
                .Split(Path.DirectorySeparatorChar)
                .Any(part => part is "bin" or "obj" or ".rule-keeper");
            if (!isOutput)
            {
                var destination = Path.Combine(target, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.Copy(file, destination);
            }
        }
    }

    private static string FindToolRoot()
    {
        return AppContext.BaseDirectory;
    }

    private static string FindSourceRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "RuleKeeper.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("RuleKeeper.slnx를 찾지 못했다");
    }

    private sealed record ReportShape(List<ViolationShape> Violations);

    private sealed record ViolationShape(string RuleId, string Path, bool IsBlocking, string Message);
}

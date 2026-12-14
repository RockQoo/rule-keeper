using System.Text.Json;
using System.Text.RegularExpressions;
using RuleKeeper.Cli;
using RuleKeeper.Core.Checking;
using RuleKeeper.Cpp.Tools;

namespace RuleKeeper.Tests;

// samples/CppSample을 임시 git 저장소로 복사해 실제 C++ 검사기(clang-tidy + libclang + 텍스트 규칙)로 끝까지 돌린다.
// 예제 파일의 표시가 기대값이다. 첫 줄 "// rules: ID..."가 그 파일에서 비교할 규칙이고,
// "// @ID"는 다음 줄, "// @ID+N"은 N줄 아래, "@ID=N"은 N번째 줄에 위반이 있어야 한다는 뜻이다.
[TestClass]
public sealed partial class CppEndToEndTests
{
    private const string RulesPrefix = "// rules:";

    private const string SampleConfig = """
        {
          "cpp": {
            "compileCommands": "compile_commands.json",
            "rules": {
              "functionLines": { "warning": 3, "error": 6 },
              "typeLines": { "warning": 4, "error": 8 },
              "fileLines": { "warning": 40, "error": 400 }
            }
          }
        }
        """;

    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task SampleMarkersMatchReportAsync()
    {
        await SkipWithoutLlvmAsync();
        using var repo = CopySample();
        var (exitCode, output) = await RunCliAsync("check", "--repo", repo.Root);
        Assert.AreEqual(ExitCodes.Violations, exitCode, output);
        var report = ReadReport(repo.Root);
        Assert.IsTrue(report.Languages.All(language => language.IsCompleted), output);

        var problems = new List<string>();
        var sourceFolder = Path.Combine(repo.Root, "src");
        foreach (var file in Directory.EnumerateFiles(sourceFolder, "*.*", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(repo.Root, file).Replace('\\', '/');
            problems.AddRange(CompareFile(path, File.ReadAllLines(file), report.Violations));
        }

        Assert.IsEmpty(problems, string.Join(Environment.NewLine, problems));
        Assert.IsFalse(report.Violations.Any(
            violation => violation.Message.Contains(repo.Root, StringComparison.OrdinalIgnoreCase)));
        Assert.IsFalse(report.Violations.Any(violation => violation.Path.Contains("Gen/", StringComparison.Ordinal)));
        Assert.IsFalse(report.Violations.Any(
            violation => violation.Path.StartsWith("sysinc/", StringComparison.Ordinal)));
        AssertSuppressions(report, output);
    }

    // 이유를 적고 끈 곳은 위반이 아니라 끄기 목록에 남는다.
    private static void AssertSuppressions(ReportShape report, string output)
    {
        var suppressedLines = report.Suppressions
            .Where(suppression => suppression.Path == "src/suppressions.cpp")
            .Select(suppression => suppression.Line);
        Assert.AreEqual("6,10,12", string.Join(",", suppressedLines), output);
    }

    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task ChangedHeaderIsCheckedAloneAsync()
    {
        await SkipWithoutLlvmAsync();
        using var repo = CopySample();
        var path = Path.Combine(repo.Root, "src", "types.h");
        File.AppendAllText(path, "\nclass Late\n{\n    int32_t _late = 0;\n};\n");
        var (exitCode, output) = await RunCliAsync("check", "--repo", repo.Root, "--changed-only");
        Assert.AreEqual(ExitCodes.Violations, exitCode, output);
        var violations = ReadReport(repo.Root).Violations;
        Assert.IsTrue(violations.All(violation => violation.Path == "src/types.h"), output);
        Assert.IsTrue(violations.Any(violation => violation.RuleId == "RKCPP008" && violation.Line == 116), output);
        Assert.IsTrue(violations.Any(violation => violation.RuleId == "RKCPP001"), output);
    }

    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task ParseErrorGivesExitCodeTwoAsync()
    {
        await SkipWithoutLlvmAsync();
        using var repo = TempRepo.Create();
        repo.Write("rule-keeper.json", SampleConfig);
        repo.Write("broken.cpp", "int Broken(\n");
        WriteCompileCommands(repo.Root, ["broken.cpp"], includeFolder: null);
        repo.Commit("broken");
        var (exitCode, output) = await RunCliAsync("check", "--repo", repo.Root);
        Assert.AreEqual(ExitCodes.Failed, exitCode, output);
        StringAssert.Contains(output, "broken.cpp");
    }

    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task SlowUnitStopsAtTimeoutAsync()
    {
        await SkipWithoutLlvmAsync();
        using var repo = TempRepo.Create();
        const string SlowConfig = """{ "timeoutSeconds": 2, "cpp": { "compileCommands": "compile_commands.json" } }""";
        repo.Write("rule-keeper.json", SlowConfig);
        repo.Write("slow.cpp",
            "constexpr long long Fib(long long n)\n{\n    return n < 2 ? n : Fib(n - 1) + Fib(n - 2);\n}\n\n" +
            "static_assert(Fib(35) > 0);\n");
        var file = Path.Combine(repo.Root, "slow.cpp");
        string[] arguments = ["clang++", "-std=c++20", "-fconstexpr-steps=2147483647", "-c", file];
        WriteEntries(repo.Root, [new { directory = repo.Root, file, arguments }]);
        repo.Commit("slow");
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var (exitCode, output) = await RunCliAsync("check", "--repo", repo.Root);
        Assert.AreEqual(ExitCodes.Failed, exitCode, output);
        Assert.IsLessThan(TimeSpan.FromSeconds(15), stopwatch.Elapsed, output);
    }

    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task RelativeForcedIncludeFollowsCommandDirectoryAsync()
    {
        await SkipWithoutLlvmAsync();
        using var repo = TempRepo.Create();
        repo.Write("rule-keeper.json", SampleConfig);
        repo.Write("config/settings.h", "#pragma once\n\n#define SETTINGS_VALUE 1\n");
        repo.Write("src/game/use.cpp", "static_assert(SETTINGS_VALUE == 1);\n");
        var directory = Path.Combine(repo.Root, "build");
        Directory.CreateDirectory(directory);
        var file = Path.Combine(repo.Root, "src", "game", "use.cpp");
        string[] arguments = ["clang++", "-std=c++20", "-include", "../config/settings.h", "-c", file];
        WriteEntries(repo.Root, [new { directory, file, arguments }]);
        repo.Commit("forced include");
        var (exitCode, output) = await RunCliAsync("check", "--repo", repo.Root);
        Assert.AreNotEqual(ExitCodes.Failed, exitCode, output);
    }

    [TestMethod]
    [Timeout(300_000, CooperativeCancellation = true)]
    public async Task StandaloneHeaderOfEveryExtensionIsCheckedAsync()
    {
        await SkipWithoutLlvmAsync();
        using var repo = TempRepo.Create();
        repo.Write("rule-keeper.json", SampleConfig);
        repo.Write("src/main.cpp", "int main()\n{\n    return 0;\n}\n");
        repo.Write("src/alone.h++", "#pragma once\n\nclass Alone\n{\n    long _value = 0;\n};\n");
        WriteCompileCommands(repo.Root, ["src/main.cpp"], includeFolder: null);
        repo.Commit("alone");
        var (_, output) = await RunCliAsync("check", "--repo", repo.Root);
        var violations = ReadReport(repo.Root).Violations;
        Assert.IsTrue(violations.Any(violation => violation.Path == "src/alone.h++"), output);
    }

    private static IEnumerable<string> CompareFile(
        string path,
        string[] lines,
        IReadOnlyList<ViolationShape> violations)
    {
        var firstLine = lines.FirstOrDefault() ?? "";
        if (!firstLine.StartsWith(RulesPrefix, StringComparison.Ordinal))
        {
            return violations.Where(violation => violation.Path == path).Select(violation => $"예상 밖: {violation}");
        }

        var words = firstLine[RulesPrefix.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var rules = words.Where(word => !word.StartsWith('@')).ToHashSet(StringComparer.Ordinal);
        var expectedMarks = ReadMarkers(lines).ToHashSet();
        var actualMarks = violations
            .Where(violation => violation.Path == path && rules.Contains(violation.RuleId))
            .Select(violation => (violation.RuleId, violation.Line))
            .ToHashSet();
        var missingMarks = expectedMarks.Except(actualMarks).Select(item => $"없음: {path}:{item.Line} {item.RuleId}");
        var extraMarks = actualMarks.Except(expectedMarks).Select(item => $"예상 밖: {path}:{item.Line} {item.RuleId}");
        return [.. missingMarks, .. extraMarks];
    }

    private static IEnumerable<(string RuleId, Int32 Line)> ReadMarkers(string[] lines)
    {
        for (var index = 0; index < lines.Length; index++)
        {
            foreach (Match match in MarkerPattern().Matches(lines[index]))
            {
                var offset = match.Groups["offset"].Success ? Int32.Parse(match.Groups["offset"].Value) : 1;
                var line = match.Groups["absolute"].Success
                    ? Int32.Parse(match.Groups["absolute"].Value)
                    : index + 1 + offset;
                yield return (match.Groups["rule"].Value, line);
            }
        }
    }

    private static async Task SkipWithoutLlvmAsync()
    {
        var (tools, failure) = await LlvmTools.FindAsync(null, CancellationToken.None);
        if (tools is null)
        {
            Assert.Inconclusive($"LLVM(clang-tidy, libclang)이 없어 건너뛴다: {failure}");
        }
    }

    private static TempRepo CopySample()
    {
        var sample = Path.Combine(FindSourceRoot(), "samples", "CppSample");
        var repo = TempRepo.Create();
        var sources = new List<string>();
        foreach (var file in Directory.EnumerateFiles(sample, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sample, file);
            var destination = Path.Combine(repo.Root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination);
            if (relative.EndsWith(".cpp", StringComparison.Ordinal))
            {
                sources.Add(relative);
            }
        }

        repo.Write("rule-keeper.json", SampleConfig);
        WriteCompileCommands(repo.Root, sources, "sysinc");
        repo.Commit("sample");
        return repo;
    }

    private static void WriteCompileCommands(string root, IEnumerable<string> sources, string? includeFolder)
    {
        var entries = sources.Select(source =>
        {
            var file = Path.Combine(root, source);
            string[] includes = includeFolder is null ? [] : ["-isystem", includeFolder];
            string[] arguments = ["clang++", "-std=c++20", .. includes, "-c", file];
            return new { directory = root, file, arguments };
        });
        File.WriteAllText(Path.Combine(root, "compile_commands.json"), JsonSerializer.Serialize(entries));
    }

    private static void WriteEntries(string root, IEnumerable<object> entries)
    {
        File.WriteAllText(Path.Combine(root, "compile_commands.json"), JsonSerializer.Serialize(entries));
    }

    private static async Task<(Int32 ExitCode, string Output)> RunCliAsync(params string[] args)
    {
        var output = new StringWriter();
        var application = new CliApplication(AppContext.BaseDirectory, output, output);
        var exitCode = await application.RunAsync(args, TextReader.Null, _ => null, CancellationToken.None);
        return (exitCode, output.ToString());
    }

    private static ReportShape ReadReport(string root)
    {
        var text = File.ReadAllText(Path.Combine(root, ".rule-keeper", "report.json"));
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        return JsonSerializer.Deserialize<ReportShape>(text, options)!;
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

    [GeneratedRegex(@"@(?<rule>[A-Za-z][\w.-]*[A-Za-z0-9])(?:\+(?<offset>\d+)|=(?<absolute>\d+))?")]
    private static partial Regex MarkerPattern();

    private sealed record ReportShape(
        List<ViolationShape> Violations,
        List<LanguageShape> Languages,
        List<SuppressionShape> Suppressions);

    private sealed record SuppressionShape(string Path, Int32 Line, string Reason);

    private sealed record LanguageShape(string Language, bool IsCompleted);

    private sealed record ViolationShape(string RuleId, string Path, Int32 Line, string Severity, string Message);
}

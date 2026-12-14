using System.Text.Json;
using RuleKeeper.Cli;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;

namespace RuleKeeper.Tests;

// 실제 C# 검사기로 Stop 훅을 끝까지 돌린다: 공백 서식 기본 켬, 규칙 끄기 알림과 막기.
public sealed partial class EndToEndTests
{
    private const string NonMsSwitch = """
        namespace SampleApp;

        internal static class Switcher
        {
            public static Int32 Pick(Int32 value)
            {
                switch (value)
                {
                case 0:
                    return 1;
                default:
                    return value;
                }
            }
        }

        """;

    private const string ReasonedSuppressions = """
        namespace SampleApp;

        internal static class Numbers
        {
            // 프로토콜 표의 고정 값이다
        #pragma warning disable RKCS005
            public static Int32 Size => 4;
        #pragma warning restore RKCS005

            [System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "RKCS002", Justification = "외부 계약 이름")]
            public static bool Ready => true;
        }

        """;

    [TestMethod]
    [Timeout(600_000, CooperativeCancellation = true)]
    public async Task WhitespaceCheckIsOnByDefaultAndCanBeTurnedOffAsync()
    {
        using var repo = CopySample();
        const string DefaultConfig = """{ "exclude": ["**/Gen/**"], "csharp": { "targets": ["SampleApp.csproj"] } }""";
        repo.Write(RuleKeeperConfig.FileName, DefaultConfig);
        repo.Commit("formatCheck 기본값");
        repo.Write("Switcher.cs", NonMsSwitch);

        var hookOutput = await RunHookAsync(repo.Root);
        StringAssert.Contains(hookOutput, "\"decision\":\"block\"");
        StringAssert.Contains(hookOutput, "Switcher.cs:9");
        StringAssert.Contains(hookOutput, "WHITESPACE");

        repo.Write(
            RuleKeeperConfig.FileName,
            """{ "exclude": ["**/Gen/**"], "csharp": { "targets": ["SampleApp.csproj"], "formatCheck": false } }""");
        var (exitCode, output) = await RunCliAsync("check", "--repo", repo.Root, "--changed-only");
        Assert.AreNotEqual(ExitCodes.Failed, exitCode, output);
        var report = ReadReport(repo.Root);
        Assert.IsFalse(report.Violations.Any(violation => violation.RuleId == "WHITESPACE"));
    }

    [TestMethod]
    [Timeout(600_000, CooperativeCancellation = true)]
    public async Task CSharpSuppressionsAreNotifiedOrBlockedAsync()
    {
        using var repo = CopySample();
        repo.Write("Numbers.cs", ReasonedSuppressions);

        var passed = await RunHookAsync(repo.Root);
        Assert.IsFalse(passed.Contains("\"decision\"", StringComparison.Ordinal), passed);
        StringAssert.Contains(passed, "Numbers.cs:6 #pragma warning disable(RKCS005): 프로토콜 표의 고정 값이다");
        StringAssert.Contains(passed, "[SuppressMessage](RKCS002): 외부 계약 이름");

        // 내장 검사(CA1852)를 이유 없이 끈 것도 실제 빌드에서 RKCS016이다(빌드 속성으로 넘긴 규칙 목록이 잘리지 않는다).
        var withoutReason = ReasonedSuppressions
            .Replace("    // 프로토콜 표의 고정 값이다\n", string.Empty)
            .Replace("namespace SampleApp;\n", "namespace SampleApp;\n\n#pragma warning disable CA1852\n");
        repo.Write("Numbers.cs", withoutReason);
        var blocked = await RunHookAsync(repo.Root);
        StringAssert.Contains(blocked, "\"decision\":\"block\"");
        StringAssert.Contains(blocked, "RKCS016");
        StringAssert.Contains(blocked, "exclude");
        var reasonless = ReadReport(repo.Root).Violations.Where(violation => violation.RuleId == "RKCS016").ToList();
        Assert.IsTrue(reasonless.Any(violation => violation.Message.Contains("CA1852")), blocked);
    }

    private static async Task<string> RunHookAsync(string repoRoot)
    {
        var output = new StringWriter();
        var application = new CliApplication(FindToolRoot(), output, new StringWriter());
        var payloadFields = new Dictionary<string, object>
        {
            ["session_id"] = "e2e",
            ["cwd"] = repoRoot,
            ["hook_event_name"] = "Stop",
            ["stop_hook_active"] = false,
        };
        var input = new StringReader(JsonSerializer.Serialize(payloadFields));
        var exitCode = await application.RunAsync(["hook"], input, _ => null, CancellationToken.None);
        Assert.AreEqual(ExitCodes.Passed, exitCode);
        var text = output.ToString();
        return text.Length == 0 ? text : JsonDocument.Parse(text).RootElement.ToString() + "\n" + Decode(text);
    }

    // 훅 JSON은 한글을 그대로 쓰지만 따옴표 등은 이스케이프된다. 비교하기 쉽게 문자열 값을 풀어 붙인다.
    private static string Decode(string json)
    {
        using var document = JsonDocument.Parse(json);
        return string.Join("\n", document.RootElement.EnumerateObject().Select(property => property.Value.ToString()));
    }
}

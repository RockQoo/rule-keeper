using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.SourceText;
using RuleKeeper.CSharp;
using RuleKeeper.Cpp;
using RuleKeeper.Cpp.Configuration;
using RuleKeeper.Cpp.Text;

namespace RuleKeeper.Tests;

// 규칙 끄기 부품: C++ NOLINT 이유 검사, 설정 파일로 끈 변경 찾기. LLVM 없이 돈다.
[TestClass]
public sealed class SuppressionUnitTests
{
    // 설정 "-*,readability-*,-readability-magic-numbers,bugprone-branch-clone"을 clang-tidy가 푼 켜진 검사 목록(일부).
    private static readonly string[] s_enabledChecks =
        ["readability-identifier-naming", "readability-make-member-function-const", "bugprone-branch-clone"];

    [TestMethod]
    public void NolintFormsNeedReason()
    {
        const string Text = """
            int a = 0; // NOLINT(RKCPP011): 외부 API가 int를 요구한다
            int b = 0; // NOLINT(RKCPP011)
            // NOLINTNEXTLINE(readability-identifier-naming): 직렬화 필드 이름
            int c = 0;
            // NOLINTNEXTLINE(bugprone-branch-clone)
            int d = 0;
            // NOLINTBEGIN(RKCPP0*): 생성 코드를 붙여 넣은 구역
            int e = 0;
            // NOLINTEND(RKCPP0*)
            // NOLINTBEGIN(RKCPP014)
            // NOLINTEND(RKCPP014)
            int f = 0; // NOLINT
            int g = 0; // NOLINT: 매크로가 만든 줄
            """;
        var (violations, suppressions) = Scan(Text);
        Assert.AreEqual("2,5,10,12", string.Join(",", violations.Select(violation => violation.Line)));
        Assert.IsTrue(violations.All(violation => violation.RuleId == CppRuleIds.SuppressionReason));
        Assert.AreEqual("1,3,7,13", string.Join(",", suppressions.Select(suppression => suppression.Line)));
        Assert.AreEqual("외부 API가 int를 요구한다", suppressions[0].Reason);
        Assert.AreEqual("NOLINTNEXTLINE", suppressions[1].Form);
        Assert.AreEqual("NOLINTBEGIN", suppressions[2].Form);
        Assert.AreEqual("*", suppressions[3].RuleIds[0]);
    }

    [TestMethod]
    public void NolintForChecksNotRunIsIgnored()
    {
        const string Text = """
            int a = 0; // NOLINT(readability-magic-numbers)
            int b = 0; // NOLINT(cppcoreguidelines-avoid-magic-numbers)
            // NOLINTNEXTLINE(clang-diagnostic-unused-variable)
            int c = 0;
            int d = 0; // NOLINT(modernize-*)
            int e = 0; // NOLINT(readability-identifier-*)
            """;
        var (violations, _) = Scan(Text);
        Assert.AreEqual("6", string.Join(",", violations.Select(violation => violation.Line)));
    }

    [TestMethod]
    public void WildcardNolintForChecksTurnedOffLaterIsIgnored()
    {
        const string Text = """
            int a = 0; // NOLINT(readability-magic-*)
            int b = 0; // NOLINT(readability-*)
            """;
        var (violations, _) = Scan(Text);
        Assert.AreEqual("2", string.Join(",", violations.Select(violation => violation.Line)));
    }

    [TestMethod]
    public void NolintWithoutReasonCannotHideItself()
    {
        const string Text = "int b = 0; // NOLINT\n";
        var (violations, _) = Scan(Text);
        using var repo = TempRepo.Create(isGitRepo: false);
        repo.Write("a.cpp", Text);
        var scope = new SourceScope(repo.Root, [], [], null);
        var movedViolations = violations.Select(violation => violation with { Path = "a.cpp" }).ToList();
        var keptViolations = NolintFilter.Apply(scope, movedViolations);
        Assert.HasCount(1, keptViolations);
    }

    private static (IReadOnlyList<Violation> Violations, IReadOnlyList<Suppression> Suppressions) Scan(string text)
    {
        var settings = CppSettings.Load(Path.Combine(AppContext.BaseDirectory, "rules"), null);
        var collector = new FindingCollector();
        var scanner = new SuppressionScanner(s_enabledChecks);
        scanner.Scan(new FindingFactory(settings), collector, text, CFamilyLexer.Tokenize(text), "a.cpp");
        return (collector.GetViolations(), collector.GetSuppressions());
    }

    [TestMethod]
    public void EditorConfigSeverityLoweringIsFound()
    {
        const string OldText = "[*.cs]\ndotnet_diagnostic.RKCS005.severity = warning\n";
        const string NewText = """
            [*.cs]
            dotnet_diagnostic.RKCS005.severity = suggestion
            dotnet_diagnostic.RKCS014.severity = none
            dotnet_diagnostic.IDE0007.severity = silent
            dotnet_diagnostic.CS0618.severity = none
            dotnet_diagnostic.RKCS012.severity = error

            [Gen/**.cs]
            dotnet_analyzer_diagnostic.severity = none
            """;
        var disables = CSharpConfigDisables.Find(new ConfigFileChange(".editorconfig", OldText, NewText, ToolRoot));
        Assert.HasCount(4, disables);
        StringAssert.Contains(disables[0], "RKCS005");
        StringAssert.Contains(disables[1], "RKCS014");
        StringAssert.Contains(disables[2], "IDE0007");
        StringAssert.Contains(disables[3], "[Gen/**.cs]");
    }

    // 끈 곳 기록(RKCS901)을 끄거나 파일을 생성 코드로 표시하면 알림과 검사가 함께 사라진다.
    [TestMethod]
    public void RecordRuleOffAndGeneratedCodeAreFound()
    {
        const string OldText = "[*.cs]\nindent_size = 4\n";
        const string NewText = """
            [*.cs]
            indent_size = 4
            dotnet_diagnostic.RKCS901.severity = none
            generated_code = true
            """;
        var disables = CSharpConfigDisables.Find(new ConfigFileChange(".editorconfig", OldText, NewText, ToolRoot));
        Assert.HasCount(2, disables);
        StringAssert.Contains(disables[0], "RKCS901");
        StringAssert.Contains(disables[1], "generated_code");
        var reverse = new ConfigFileChange(".editorconfig", NewText, OldText, ToolRoot);
        Assert.HasCount(0, CSharpConfigDisables.Find(reverse));
    }

    // 한 구역에 generated_code가 여러 번 있으면 마지막 값이 이긴다.
    [TestMethod]
    public void GeneratedCodeUsesLastValueInSection()
    {
        const string TrueThenFalse = "[*.cs]\ngenerated_code = true\ngenerated_code = false\n";
        const string TrueOnly = "[*.cs]\ngenerated_code = true\n";
        var removed = new ConfigFileChange(".editorconfig", TrueThenFalse, TrueOnly, ToolRoot);
        Assert.HasCount(1, CSharpConfigDisables.Find(removed));
        var added = new ConfigFileChange(".editorconfig", "[*.cs]\n", TrueThenFalse, ToolRoot);
        Assert.HasCount(0, CSharpConfigDisables.Find(added));
    }

    [TestMethod]
    public void ProjectNoWarnAndFormatCheckOffAreFound()
    {
        const string OldProject = "<Project><PropertyGroup><NoWarn>CS1591</NoWarn></PropertyGroup></Project>";
        const string NewProject =
            "<Project><PropertyGroup><NoWarn>$(NoWarn);CS1591;RKCS005;CA1852</NoWarn></PropertyGroup></Project>";
        var projectChange = new ConfigFileChange("App/App.csproj", OldProject, NewProject, ToolRoot);
        Assert.HasCount(2, CSharpConfigDisables.Find(projectChange));

        const string OldConfig = """{ "csharp": {} }""";
        const string NewConfig = """{ "csharp": { "formatCheck": false } }""";
        var change = new ConfigFileChange(RuleKeeperConfig.FileName, OldConfig, NewConfig, ToolRoot);
        Assert.HasCount(1, CSharpConfigDisables.Find(change));
        var reverse = new ConfigFileChange(RuleKeeperConfig.FileName, NewConfig, OldConfig, ToolRoot);
        Assert.HasCount(0, CSharpConfigDisables.Find(reverse));
    }

    [TestMethod]
    public void CppConfigLoweringIsFound()
    {
        const string OldConfig = """
            {
              "cpp": {
                "rules": { "severity": { "RKCPP002": "info" } },
                "clangTidy": { "checks": "-modernize-use-auto" }
              }
            }
            """;
        const string NewConfig = """
            {
              "cpp": {
                "rules": { "severity": { "RKCPP002": "info", "RKCPP014": "none" }, "defaultTidySeverity": "info" },
                "clangTidy": { "checks": "-modernize-use-auto,-readability-magic-numbers,bugprone-*" }
              }
            }
            """;
        var change = new ConfigFileChange(RuleKeeperConfig.FileName, OldConfig, NewConfig, ToolRoot);
        var disables = CppConfigDisables.Find(change);
        Assert.HasCount(3, disables);
        StringAssert.Contains(disables[0], "RKCPP014");
        StringAssert.Contains(disables[1], "defaultTidySeverity");
        StringAssert.Contains(disables[2], "-readability-magic-numbers");
    }

    [TestMethod]
    public void CppCheckTurnedOffByOrderIsFound()
    {
        const string OldConfig = """{"cpp":{"clangTidy":{"checks":"-modernize-use-auto,modernize-use-auto"}}}""";
        const string NewConfig = """{"cpp":{"clangTidy":{"checks":"modernize-use-auto,-modernize-use-auto"}}}""";
        var change = new ConfigFileChange(RuleKeeperConfig.FileName, OldConfig, NewConfig, ToolRoot);
        var disables = CppConfigDisables.Find(change);
        Assert.HasCount(1, disables);
        StringAssert.Contains(disables[0], "-modernize-use-auto");
        var reverse = new ConfigFileChange(RuleKeeperConfig.FileName, NewConfig, OldConfig, ToolRoot);
        Assert.HasCount(0, CppConfigDisables.Find(reverse));
    }

    // 켜져 있던 검사를 와일드카드로 꺼도 알린다(와일드카드 문자열 자체가 아니라 켜져 있던 검사로 따진다).
    [TestMethod]
    public void CppCheckTurnedOffByWildcardIsFound()
    {
        const string OldConfig = """{"cpp":{"clangTidy":{"checks":"-*,readability-identifier-naming"}}}""";
        const string NewConfig =
            """{"cpp":{"clangTidy":{"checks":"-*,readability-identifier-naming,-readability-*"}}}""";
        var change = new ConfigFileChange(RuleKeeperConfig.FileName, OldConfig, NewConfig, ToolRoot);
        var disables = CppConfigDisables.Find(change);
        Assert.HasCount(1, disables);
        StringAssert.Contains(disables[0], "-readability-*");
    }

    // baseline에 더한 것은 위반과 끈 곳을 나눠 센다. 끈 곳 지문만 바뀌어도 "기존 위반"이라고 하지 않는다.
    [TestMethod]
    public void BaselineGrowthSeparatesViolationsAndSuppressions()
    {
        const string OldEntry = """{ "fingerprint": "a1", "ruleId": "SUPPRESSION", "path": "a.cs", "text": "x" }""";
        const string NewEntry = """{ "fingerprint": "b2", "ruleId": "SUPPRESSION:#pragma:RKCS005", "path": "a.cs" }""";
        const string Violation = """{ "fingerprint": "c3", "ruleId": "RKCS005", "path": "a.cs", "count": 2 }""";
        var oldBaseline = $$"""{ "version": 1, "entries": [{{OldEntry}}] }""";
        var formatChanged = $$"""{ "version": 1, "entries": [{{NewEntry}}] }""";
        var withViolation = $$"""{ "version": 1, "entries": [{{NewEntry}}, {{Violation}}] }""";

        var change = new ConfigFileChange(BaselineFile.FileName, oldBaseline, formatChanged, ToolRoot);
        var disables = ConfigDisableFinder.Find([], [change]);
        Assert.HasCount(1, disables);
        Assert.IsFalse(disables[0].Contains("기존 위반", StringComparison.Ordinal), disables[0]);
        StringAssert.Contains(disables[0], "끈 곳 1곳");

        var grown = new ConfigFileChange(BaselineFile.FileName, oldBaseline, withViolation, ToolRoot);
        var grownDisables = ConfigDisableFinder.Find([], [grown]);
        Assert.HasCount(1, grownDisables);
        StringAssert.Contains(grownDisables[0], "기존 위반 2건");
        StringAssert.Contains(grownDisables[0], "끈 곳 1곳");
    }

    [TestMethod]
    public void CoreFindsExcludeAndLanguageRemoval()
    {
        const string OldConfig = """{ "exclude": ["a/**"], "csharp": {}, "cpp": {} }""";
        const string NewConfig = """{ "exclude": ["a/**", "third_party/**"], "csharp": {} }""";
        var change = new ConfigFileChange(RuleKeeperConfig.FileName, OldConfig, NewConfig, ToolRoot);
        var disables = ConfigDisableFinder.Find([new CSharpChecker(), new CppChecker()], [change]);
        Assert.HasCount(2, disables);
        StringAssert.Contains(disables[0], "third_party/**");
        StringAssert.Contains(disables[1], "cpp");
    }

    private static string ToolRoot => AppContext.BaseDirectory;
}

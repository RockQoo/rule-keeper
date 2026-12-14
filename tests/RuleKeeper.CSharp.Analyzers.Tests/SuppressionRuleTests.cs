using Microsoft.CodeAnalysis;
using RuleKeeper.CSharp.Analyzers.Rules;

namespace RuleKeeper.CSharp.Analyzers.Tests;

[TestClass]
public sealed class SuppressionRuleTests
{
    private static readonly Dictionary<string, string> s_ruleIdOptions = new()
    {
        ["build_property.RuleKeeperRuleIds"] = "RKCS001;RKCS005;IDE0007;CA1852",
    };

    private static Task<IReadOnlyList<Diagnostic>> RunAsync(string source)
    {
        return AnalyzerRunner.RunAsync(new SuppressionAnalyzer(), source, s_ruleIdOptions);
    }

    [TestMethod]
    public async Task PragmaWithCommentAboveIsRecordedAsync()
    {
        const string Source = """
            public static class Numbers
            {
                // 프로토콜 표의 고정 값이다
            #pragma warning disable RKCS005, IDE0007
                public static System.Int32 Size => 4;
            #pragma warning restore RKCS005, IDE0007
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS901:4", AnalyzerRunner.Describe(diagnostics));
        var properties = diagnostics[0].Properties;
        Assert.AreEqual("RKCS005,IDE0007", properties[SuppressionAnalyzer.RuleIdsProperty]);
        Assert.AreEqual("프로토콜 표의 고정 값이다", properties[SuppressionAnalyzer.ReasonProperty]);
        Assert.AreEqual(SuppressionAnalyzer.PragmaForm, properties[SuppressionAnalyzer.FormProperty]);
    }

    [TestMethod]
    public async Task PragmaWithoutCommentAboveIsViolationAsync()
    {
        const string Source = """
            public static class Numbers
            {
                public static System.Int32 Count => 1;
            #pragma warning disable RKCS005 // 줄 끝 주석은 이유로 보지 않는다
                public static System.Int32 Size => 4;
            #pragma warning restore RKCS005

                //
            #pragma warning disable CA1852
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS016:4,RKCS016:9", AnalyzerRunner.Describe(diagnostics));
        StringAssert.Contains(diagnostics[0].GetMessage(), "RKCS005");
    }

    [TestMethod]
    public async Task BarePragmaDisablesEveryRuleAndNeedsReasonAsync()
    {
        const string Source = """
            public static class Numbers
            {
            #pragma warning disable
                public static System.Int32 Size => 4;
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS016:3", AnalyzerRunner.Describe(diagnostics));
        StringAssert.Contains(diagnostics[0].GetMessage(), SuppressionAnalyzer.AllRules);
    }

    [TestMethod]
    public async Task UnrelatedPragmaIsIgnoredAsync()
    {
        const string Source = """
            public static class Numbers
            {
            #pragma warning disable CS0618, 1591
                public static System.Int32 Size => 4;
            #pragma warning restore CS0618, 1591
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual(string.Empty, AnalyzerRunner.Describe(diagnostics));
    }

    private const string AttributeSource = """
            using System.Diagnostics.CodeAnalysis;

            public static class Numbers
            {
                [SuppressMessage("Maintainability", "RKCS005:매직 넘버", Justification = "외부 API가 정한 값")]
                public static System.Int32 Size => 4;

                [SuppressMessage("Maintainability", "RKCS005")]
                public static System.Int32 Other => 5;

                [System.Diagnostics.CodeAnalysis.SuppressMessageAttribute(
                    "Style",
                    "IDE0007",
                    Justification = "<Pending>")]
                public static System.Int32 Third => 6;

                [SuppressMessage("Usage", "CA2201", Justification = "")]
                public static System.Int32 Unrelated => 7;
            }
            """;

    [TestMethod]
    public async Task SuppressMessageNeedsJustificationAsync()
    {
        var diagnostics = await RunAsync(AttributeSource);
        Assert.AreEqual("RKCS901:5,RKCS016:8,RKCS016:11", AnalyzerRunner.Describe(diagnostics));
        Assert.AreEqual("외부 API가 정한 값", diagnostics[0].Properties[SuppressionAnalyzer.ReasonProperty]);
        Assert.AreEqual("RKCS005", diagnostics[0].Properties[SuppressionAnalyzer.RuleIdsProperty]);
        var form = diagnostics[0].Properties[SuppressionAnalyzer.FormProperty];
        Assert.AreEqual(SuppressionAnalyzer.AttributeForm, form);
    }

    [TestMethod]
    public async Task AssemblySuppressMessageIsCheckedAsync()
    {
        const string Source = """
            using System.Diagnostics.CodeAnalysis;

            [assembly: SuppressMessage("Design", "RKCS001", Justification = "직렬화 계약", Target = "~T:Packet")]
            [assembly: SuppressMessage("Design", "CA1852", Scope = "type", Target = "~T:Packet")]

            public class Packet
            {
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS901:3,RKCS016:4", AnalyzerRunner.Describe(diagnostics));
        Assert.AreEqual(
            SuppressionAnalyzer.AssemblyAttributeForm,
            diagnostics[0].Properties[SuppressionAnalyzer.FormProperty]);
    }

    [TestMethod]
    public async Task AliasAndUnconditionalSuppressMessageAreCheckedAsync()
    {
        const string Source = """
            using System.Diagnostics.CodeAnalysis;
            using SM = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;

            public static class Numbers
            {
                [SM("Maintainability", "RKCS005")]
                public static System.Int32 Size => 4;

                [UnconditionalSuppressMessage("Maintainability", "RKCS005")]
                public static System.Int32 Other => 5;
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS016:6,RKCS016:9", AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task NamedCategoryWithPositionalCheckIdIsCheckedAsync()
    {
        const string Source = """
            using System.Diagnostics.CodeAnalysis;

            public static class Numbers
            {
                [SuppressMessage(category: "Maintainability", "RKCS005")]
                public static System.Int32 Size => 4;
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS016:5", AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task PragmaInInactiveRegionIsIgnoredAsync()
    {
        const string Source = """
            public static class Numbers
            {
            #if NEVER_DEFINED
            #pragma warning disable RKCS005
            #endif
                public static System.Int32 Size => 4;
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual(string.Empty, AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task OwnRulesAreCheckedWithoutBuildPropertyAsync()
    {
        const string Source = """
            public static class Numbers
            {
            #pragma warning disable RKCS011
                public static int Size => 4;
            #pragma warning disable IDE0007
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new SuppressionAnalyzer(), Source);
        Assert.AreEqual("RKCS016:3", AnalyzerRunner.Describe(diagnostics));
    }
}

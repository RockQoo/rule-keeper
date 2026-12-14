using RuleKeeper.CSharp.Analyzers.Rules;

namespace RuleKeeper.CSharp.Analyzers.Tests;

[TestClass]
public sealed class StyleRuleTests
{
    [TestMethod]
    public async Task MissingAccessibilityIsReportedAsync()
    {
        const string Source = """
            class Hidden
            {
                System.Int32 _count;
                void Run() { }
                Hidden() { }
                class Nested { }
                System.Int32 Value { get; set; }
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new ExplicitAccessibilityAnalyzer(), Source);
        const string Expected = "RKCS008:1,RKCS008:3,RKCS008:4,RKCS008:5,RKCS008:6,RKCS008:7";
        Assert.AreEqual(Expected, AnalyzerRunner.Describe(diagnostics));
        StringAssert.Contains(diagnostics[0].GetMessage(), "internal");
        StringAssert.Contains(diagnostics[1].GetMessage(), "private");
    }

    private const string ExemptSource = """
            public interface IRunner
            {
                void Run();
            }

            internal sealed partial class Worker : IRunner, System.IDisposable
            {
                static Worker() { }

                private readonly System.Int32 _count = 1;

                void IRunner.Run() { }

                public void Dispose() { }

                partial void OnRun();

                ~Worker() { }
            }

            partial class Worker
            {
            }
            """;

    [TestMethod]
    public async Task ExplicitAccessibilityAndExemptPlacesAreAllowedAsync()
    {
        var diagnostics = await AnalyzerRunner.RunAsync(new ExplicitAccessibilityAnalyzer(), ExemptSource);
        Assert.AreEqual(string.Empty, AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task IntegerKeywordsAreReportedAndOtherKeywordsAreNotAsync()
    {
        const string Source = """
            public static class Numbers
            {
                public static long Sum(int a, short b, byte c, sbyte d, uint e, ulong f, ushort g) =>
                    a + b + c + d + e + (long)f + g;

                public static string Text(float a, double b, bool c, char d, decimal e, object f, string g) => g;
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new IntegerTypeNameAnalyzer(), Source);
        var expected = string.Join(",", Enumerable.Repeat("RKCS011:3", 8).Append("RKCS011:4"));
        Assert.AreEqual(expected, AnalyzerRunner.Describe(diagnostics));
        var messages = string.Join(" ", diagnostics.Select(item => item.GetMessage()));
        foreach (var name in new[] { "Int16", "Byte", "SByte", "UInt16", "UInt32", "UInt64", "Int32", "Int64" })
        {
            StringAssert.Contains(messages, $"'{name}'");
        }
    }

    [TestMethod]
    public async Task LayoutRulesAsync()
    {
        var longLine = "    public const string Text = \"" + new string('a', 100) + "\";";
        var source = string.Join("\n",
            "public static class Layout",
            "{",
            "    public const System.Int32 A = 1; // 줄 끝 주석",
            "",
            "",
            longLine,
            "    // 따로 한 줄 주석",
            "    public const string Raw = \"\"\"",
            "        a",
            "",
            "",
            "        b",
            "        \"\"\";",
            "}");
        var diagnostics = await AnalyzerRunner.RunAsync(new LayoutAnalyzer(), source);
        Assert.AreEqual("RKCS009:3,RKCS010:5,RKCS012:6", AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task LineLengthFollowsOptionAsync()
    {
        const string Source = "public static class Short { public const System.Int32 Value = 1; }";
        var options = new Dictionary<string, string> { ["rule_keeper.max_line_length"] = "40" };
        var diagnostics = await AnalyzerRunner.RunAsync(new LayoutAnalyzer(), Source, options);
        Assert.AreEqual("RKCS012:1", AnalyzerRunner.Describe(diagnostics));
    }
}

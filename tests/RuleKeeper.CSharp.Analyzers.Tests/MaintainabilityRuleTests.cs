using System.Text;
using Microsoft.CodeAnalysis;
using RuleKeeper.CSharp.Analyzers.Rules;

namespace RuleKeeper.CSharp.Analyzers.Tests;

[TestClass]
public sealed class MaintainabilityRuleTests
{
    [TestMethod]
    public async Task MethodLengthWarningAndErrorAsync()
    {
        var source = Wrap(Method("Short", 27), Method("Long", 28), Method("Huge", 99));
        var diagnostics = await AnalyzerRunner.RunAsync(new MethodLengthAnalyzer(), source);
        Assert.AreEqual(2, diagnostics.Count);
        Assert.AreEqual(DiagnosticSeverity.Warning, diagnostics[0].Severity);
        StringAssert.Contains(diagnostics[0].GetMessage(), "'Long'");
        Assert.AreEqual(DiagnosticSeverity.Error, diagnostics[1].Severity);
        StringAssert.Contains(diagnostics[1].GetMessage(), "'Huge'");
    }

    [TestMethod]
    public async Task MethodLengthFollowsOptionAsync()
    {
        var options = new Dictionary<string, string> { ["rule_keeper.method_lines_warning"] = "40" };
        var diagnostics = await AnalyzerRunner.RunAsync(new MethodLengthAnalyzer(), Wrap(Method("Long", 28)), options);
        Assert.AreEqual(string.Empty, AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task TypeLengthWarningAsync()
    {
        var builder = new StringBuilder("public sealed class Big\n{\n");
        for (var index = 0; index < 300; index++)
        {
            builder.Append("    public const System.Int32 Value").Append(index).Append(" = 1;\n");
        }

        var diagnostics = await AnalyzerRunner.RunAsync(new TypeLengthAnalyzer(), builder.Append("}\n").ToString());
        Assert.AreEqual("RKCS007:1", AnalyzerRunner.Describe(diagnostics));
        Assert.AreEqual(DiagnosticSeverity.Warning, diagnostics[0].Severity);
    }

    [TestMethod]
    public async Task FileLengthWarningAsync()
    {
        var builder = new StringBuilder("public static class Small { }\n");
        builder.Append(string.Concat(Enumerable.Repeat("// 설명\n", 500)));
        var diagnostics = await AnalyzerRunner.RunAsync(new FileLengthAnalyzer(), builder.ToString());
        Assert.AreEqual("RKCS015:1", AnalyzerRunner.Describe(diagnostics));
        const string ShortSource = "public static class Small { }\n";
        var shortDiagnostics = await AnalyzerRunner.RunAsync(new FileLengthAnalyzer(), ShortSource);
        Assert.AreEqual(string.Empty, AnalyzerRunner.Describe(shortDiagnostics));
    }

    [TestMethod]
    public async Task InvalidOptionIsReportedAsync()
    {
        var options = new Dictionary<string, string> { ["rule_keeper.method_lines_warning"] = "abc" };
        const string Source = "public static class A { }";
        var diagnostics = await AnalyzerRunner.RunAsync(new OptionValidationAnalyzer(), Source, options);
        Assert.AreEqual("RKCS900:1", AnalyzerRunner.Describe(diagnostics));
        StringAssert.Contains(diagnostics[0].GetMessage(), "rule_keeper.method_lines_warning");
    }

    // 몸통이 bodyLines줄인 메서드(선언, 여는 중괄호, 닫는 중괄호를 더해 bodyLines + 3줄).
    private static string Method(string name, Int32 bodyLines)
    {
        var body = string.Concat(Enumerable.Repeat("        System.Console.WriteLine();\n", bodyLines));
        return $"    public static void {name}()\n    {{\n{body}    }}\n";
    }

    private static string Wrap(params string[] methods)
    {
        return "public static class Host\n{\n" + string.Join("\n", methods) + "}\n";
    }
}

using Microsoft.CodeAnalysis;
using RuleKeeper.CSharp.Analyzers.Rules;

namespace RuleKeeper.CSharp.Analyzers.Tests;

[TestClass]
public sealed class DesignRuleTests
{
    [TestMethod]
    public async Task PublicInstanceFieldInClassIsReportedAsync()
    {
        const string Source = """
            public sealed class Holder
            {
                public System.Int32 Value;
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new PublicFieldAnalyzer(), Source);
        Assert.AreEqual("RKCS001:3", AnalyzerRunner.Describe(diagnostics));
        Assert.AreEqual(DiagnosticSeverity.Error, diagnostics[0].Severity);
    }

    [TestMethod]
    public async Task StructStaticAndConstFieldsAreAllowedAsync()
    {
        const string Source = """
            public struct Packet
            {
                public System.Int32 Id;
            }

            public record struct Row(System.Int32 Key)
            {
                public System.Int32 Extra;
            }

            public static class Settings
            {
                public const System.Int32 Max = 10;
                public static readonly System.String Name = "a";
            }

            public sealed class Holder
            {
                public System.Int32 Value { get; set; }
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new PublicFieldAnalyzer(), Source);
        Assert.AreEqual(string.Empty, AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task StandaloneBuildReportsErrorAsWarningWithPolicyAsync()
    {
        const string Source = "public sealed class Holder { public System.Int32 Value; }";
        var options = new Dictionary<string, string> { ["build_property.RuleKeeperStandalone"] = "true" };
        var diagnostics = await AnalyzerRunner.RunAsync(new PublicFieldAnalyzer(), Source, options);
        Assert.AreEqual(DiagnosticSeverity.Warning, diagnostics[0].Severity);
        Assert.AreEqual("error", diagnostics[0].Properties["policySeverity"]);
    }

    [TestMethod]
    public async Task ArgumentExceptionWithParameterStringIsReportedAsync()
    {
        const string Source = """
            public static class Guard
            {
                public static void Check(string name)
                {
                    if (name.Length == 0)
                    {
                        throw new System.ArgumentException("empty", "name");
                    }

                    throw new System.ArgumentException("empty", nameof(name));
                }
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new NameofAnalyzer(), Source);
        Assert.AreEqual("RKCS004:7", AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task TargetTypedNewWithParameterStringIsReportedAsync()
    {
        const string Source = """
            public static class Guard
            {
                public static void Check(string name)
                {
                    System.ArgumentException error = new("empty", "name");
                    throw error;
                }
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new NameofAnalyzer(), Source);
        Assert.AreEqual("RKCS004:5", AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task MagicNumberIsReportedOutsideNamedPlacesAsync()
    {
        const string Source = """
            public static class Math2
            {
                private const System.Int32 Limit = 64;

                public static System.Int32 Scale(System.Int32 value)
                {
                    var factor = 3;
                    return value * 37 + factor + Limit + 1;
                }
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new MagicNumberAnalyzer(), Source);
        Assert.AreEqual("RKCS005:8", AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task MagicNumberIsSkippedInTestAssembliesAsync()
    {
        const string Source = "public static class T { public static System.Int32 F() => 37; }";
        var diagnostics = await AnalyzerRunner.RunAsync(new MagicNumberAnalyzer(), Source, assemblyName: "App.Tests");
        Assert.AreEqual(string.Empty, AnalyzerRunner.Describe(diagnostics));
    }
}

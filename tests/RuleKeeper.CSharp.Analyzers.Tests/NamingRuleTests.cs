using RuleKeeper.CSharp.Analyzers.Rules;

namespace RuleKeeper.CSharp.Analyzers.Tests;

[TestClass]
public sealed class NamingRuleTests
{
    [TestMethod]
    public async Task BooleanNamesNeedStatePrefixAsync()
    {
        const string Source = """
            public sealed class Door
            {
                private bool _open;
                private bool _isLocked;

                public bool Open => _open;

                public bool IsClosed => !_open && !_isLocked;

                public bool TryOpen(out bool opened)
                {
                    var ready = true;
                    opened = ready;
                    return opened;
                }
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new BooleanNameAnalyzer(), Source);
        Assert.AreEqual("RKCS002:3,RKCS002:6,RKCS002:12", AnalyzerRunner.Describe(diagnostics));
    }

    // bool을 돌려주는 메서드는 out 매개변수가 없어도 Try로 시작할 수 있다(2026-12-15 사용자 결정). 속성은 그대로다.
    [TestMethod]
    public async Task BooleanMethodsMayStartWithTryAsync()
    {
        const string Source = """
            public sealed class Registry
            {
                public bool TryRemove(string id) => id.Length > 0;

                public bool Remove(string id) => id.Length > 0;

                public bool Tryhard(string id) => id.Length > 0;

                public bool TryReady => true;
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new BooleanNameAnalyzer(), Source);
        Assert.AreEqual("RKCS002:5,RKCS002:7,RKCS002:9", AnalyzerRunner.Describe(diagnostics));
    }

    // 변환 메서드(To·Read·Write·Parse·Opt로 시작하고 Bool·Boolean으로 끝남)와 그 매개변수는 보지 않는다
    // (2026-12-16 사용자 결정). 앞말이나 끝말 하나만 맞으면 그대로 본다. 속성·필드는 대상이 아니다.
    [TestMethod]
    public async Task ConversionMethodsAreExemptAsync()
    {
        const string Source = """
            public sealed class Reader
            {
                public bool ReadBool() => true;

                public void WriteBool(bool value) { }

                public bool OptBool(string key, bool fallback) => fallback;

                public static bool ToBoolean(int number) => number != 0;

                public bool ParseBool(string text, out bool result) => bool.TryParse(text, out result);

                public bool ReadFlag() => true;

                public bool CheckBool(bool value) => value;

                public bool Readable() => true;

                public bool ReadBoolean => true;
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new BooleanNameAnalyzer(), Source);
        Assert.AreEqual(
            "RKCS002:13,RKCS002:15,RKCS002:15,RKCS002:17,RKCS002:19",
            AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task CollectionNamesArePluralAsync()
    {
        const string Source = """
            using System.Collections.Generic;

            public sealed class Bag
            {
                private readonly List<string> _item = new();
                private readonly List<string> _names = new();
                private readonly List<string> _children = new();
                private readonly string _title = "a";

                public IReadOnlyList<string> Items => _item;
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new CollectionNameAnalyzer(), Source);
        Assert.AreEqual("RKCS003:5", AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task BooleanAndCollectionLocalsFromForeachAndPatternsAsync()
    {
        const string Source = """
            using System.Collections.Generic;

            public static class Flags
            {
                public static System.Int32 Count(List<bool> states, object value, Dictionary<string, string[]> groups)
                {
                    var total = 0;
                    foreach (bool ready in states)
                    {
                        total += ready ? 1 : 0;
                    }

                    if (value is bool open && open && groups.TryGetValue("a", out var name))
                    {
                        total += name.Length;
                    }

                    return total;
                }
            }
            """;
        var booleanDiagnostics = await AnalyzerRunner.RunAsync(new BooleanNameAnalyzer(), Source);
        Assert.AreEqual("RKCS002:8,RKCS002:13", AnalyzerRunner.Describe(booleanDiagnostics));
        var collectionDiagnostics = await AnalyzerRunner.RunAsync(new CollectionNameAnalyzer(), Source);
        Assert.AreEqual("RKCS003:13", AnalyzerRunner.Describe(collectionDiagnostics));
    }

    [TestMethod]
    public async Task TypeAndAsyncNamingPatternsAsync()
    {
        const string Source = """
            using System.Threading.Tasks;

            public interface Store { }
            public interface IStore { }
            public sealed class Marker : System.Attribute { }
            public sealed class MarkerAttribute : System.Attribute { }
            public abstract class Animal { }
            public abstract class AnimalBase { }

            public sealed class Saver
            {
                public Task Save() => Task.CompletedTask;
                public Task SaveAsync() => Task.CompletedTask;
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new RequiredNamingAnalyzer(), Source);
        Assert.AreEqual("RKCS013:3,RKCS013:5,RKCS013:7,RKCS013:12", AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task TopLevelStatementsEntryPointIsNotReportedAsync()
    {
        const string Source = """
            await System.Threading.Tasks.Task.Delay(1);
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(
            new RequiredNamingAnalyzer(),
            Source,
            outputKind: Microsoft.CodeAnalysis.OutputKind.ConsoleApplication);
        Assert.AreEqual(string.Empty, AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task FieldPrefixMatchesStorageKindAsync()
    {
        const string Source = """
            public sealed class Counter
            {
                private System.Int32 count;
                private System.Int32 _total;
                private static System.Int32 shared;
                private static System.Int32 s_all;
                [System.ThreadStatic] private static System.Int32 s_local;
                [System.ThreadStatic] private static System.Int32 t_local;
                internal System.Int32 _Bad;
                private const System.Int32 Limit = 1;

                public System.Int32 Sum => count + _total + shared + s_all + s_local + t_local + _Bad + Limit;
            }
            """;
        var diagnostics = await AnalyzerRunner.RunAsync(new FieldPrefixAnalyzer(), Source);
        Assert.AreEqual("RKCS014:3,RKCS014:5,RKCS014:7,RKCS014:9", AnalyzerRunner.Describe(diagnostics));
    }
}

using RuleKeeper.CSharp.Analyzers.Rules;

namespace RuleKeeper.CSharp.Analyzers.Tests;

// RKCS003 쓰임 판단의 경계: 한정 참조, 값을 그대로 넘기는 식, 컬렉션 멤버 이름, 쿼리 구문.
[TestClass]
public sealed class CollectionUsageEdgeTests
{
    private static Task<IReadOnlyList<Microsoft.CodeAnalysis.Diagnostic>> RunAsync(string source)
    {
        return AnalyzerRunner.RunAsync(new CollectionNameAnalyzer(), source);
    }

    // this가 아닌 한정 참조(다른 인스턴스, 타입 이름)도 같은 private 멤버의 쓰임이다.
    [TestMethod]
    public async Task QualifiedMemberReferencesAreUsesAsync()
    {
        const string Source = """
            using System.Collections.Generic;

            public sealed class Registry
            {
                private static readonly Dictionary<string, System.Int32> s_entry = new();
                private readonly Dictionary<string, System.Int32> _map = new();
                private readonly Dictionary<string, System.Int32> _other = new();

                public System.Int32 Read(Registry other, string key)
                {
                    var total = s_entry[key] + Registry.s_entry.Count + _map[key];
                    foreach (var pair in other._map)
                    {
                        total += pair.Value;
                    }

                    return total + other._other[key];
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS003:5,RKCS003:6", AnalyzerRunner.Describe(diagnostics));
    }

    // 캐스트, ??, 조건 식은 값을 그대로 넘기므로 그 바깥 쓰임으로 판단한다.
    [TestMethod]
    public async Task CastAndCoalesceKeepTheUseAsync()
    {
        const string Source = """
            using System.Collections.Generic;

            public static class Reader
            {
                public static System.Int32 Read(
                    Dictionary<string, System.Int32> cast,
                    Dictionary<string, System.Int32>? coalesced,
                    Dictionary<string, System.Int32> picked,
                    bool isFirst)
                {
                    var total = cast["a"] + coalesced!["a"] + picked["a"];
                    foreach (var pair in (IEnumerable<KeyValuePair<string, System.Int32>>)cast)
                    {
                        total += pair.Value;
                    }

                    total += (coalesced ?? new Dictionary<string, System.Int32>()).Count;
                    return total + (isFirst ? picked : cast).Count;
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS003:6,RKCS003:7,RKCS003:8", AnalyzerRunner.Describe(diagnostics));
    }

    // 괄호로 감싼 컬렉션 초기화도 여러 개를 넣는다.
    [TestMethod]
    public async Task ParenthesizedCollectionInitializerNeedsPluralAsync()
    {
        const string Source = """
            using System.Collections.Generic;

            public static class Reader
            {
                public static System.Int32 Read()
                {
                    var entry = (new Dictionary<string, System.Int32> { { "a", 1 } });
                    return entry["a"];
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS003:7", AnalyzerRunner.Describe(diagnostics));
    }

    // 재정의한 object 멤버(ToString 등)는 단건 접근이 아니다.
    [TestMethod]
    public async Task OverriddenObjectMemberIsNeutralAsync()
    {
        const string Source = """
            using System.Text.Json.Nodes;

            public static class Printer
            {
                public static string Show(JsonObject request)
                {
                    return request.ToString();
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS003:5", AnalyzerRunner.Describe(diagnostics));
    }

    // 인터페이스를 명시적으로 구현한 타입의 공개 멤버(Dictionary.Keys·Values·Remove)와 TryAdd·ContainsValue도 여러 개로 다룬다.
    [TestMethod]
    public async Task DictionaryCollectionMembersNeedPluralAsync()
    {
        const string Source = """
            using System.Collections.Generic;

            public static class Reader
            {
                public static System.Int32 Read(
                    Dictionary<string, System.Int32> keyed,
                    SortedDictionary<string, System.Int32> sorted,
                    Dictionary<string, System.Int32> removed,
                    Dictionary<string, System.Int32> searched,
                    Dictionary<string, System.Int32> added)
                {
                    var total = keyed["a"] + sorted["a"] + removed["a"] + searched["a"] + added["a"];
                    total += keyed.Keys.Count + sorted.Values.Count;
                    total += removed.Remove("a", out var value) ? value : 0;
                    total += searched.ContainsValue(1) ? 1 : 0;
                    return total + (added.TryAdd("b", 2) ? 1 : 0);
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual(
            "RKCS003:6,RKCS003:7,RKCS003:8,RKCS003:9,RKCS003:10",
            AnalyzerRunner.Describe(diagnostics));
    }

    // LINQ 쿼리 구문(from, join)도 메서드 구문과 같이 여러 개로 다룬다.
    [TestMethod]
    public async Task QueryExpressionNeedsPluralAsync()
    {
        const string Source = """
            using System.Collections.Generic;
            using System.Linq;

            public static class Reader
            {
                public static System.Int32 Read(
                    Dictionary<string, System.Int32> source,
                    Dictionary<string, System.Int32> joined)
                {
                    var values = from pair in source
                                 join other in joined on pair.Key equals other.Key
                                 select pair.Value + other.Value;
                    return values.Sum() + source["a"] + joined["a"];
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS003:7,RKCS003:8", AnalyzerRunner.Describe(diagnostics));
    }

    // 컬렉션 인터페이스에 없어도 여러 항목을 다루는 ConcurrentDictionary 멤버(ToArray, IsEmpty)는 여러 개로 다룬다.
    // 인덱서만 쓰면 단수 이름 그대로 통과한다.
    [TestMethod]
    public async Task ConcurrentDictionaryMultiItemMembersNeedPluralAsync()
    {
        const string Source = """
            using System.Collections.Concurrent;

            public static class Reader
            {
                public static System.Int32 Read()
                {
                    var copied = new ConcurrentDictionary<string, System.Int32>();
                    copied["a"] = 1;
                    var cache = new ConcurrentDictionary<string, System.Int32>();
                    cache["a"] = 1;
                    if (cache.IsEmpty)
                    {
                        return 0;
                    }

                    var entry = new ConcurrentDictionary<string, System.Int32>();
                    entry["a"] = 1;
                    return copied.ToArray().Length + entry["a"] + cache["a"];
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS003:7,RKCS003:9", AnalyzerRunner.Describe(diagnostics));
    }

    // SortedList의 RemoveAt·IndexOfValue도 컬렉션 인터페이스에 없지만 여러 개로 다룬다.
    [TestMethod]
    public async Task SortedListMultiItemMembersNeedPluralAsync()
    {
        const string Source = """
            using System.Collections.Generic;

            public static class Reader
            {
                public static System.Int32 Read()
                {
                    var trimmed = new SortedList<string, System.Int32>();
                    trimmed["a"] = 1;
                    trimmed.RemoveAt(0);
                    var located = new SortedList<string, System.Int32>();
                    located["a"] = 1;
                    var entry = new SortedList<string, System.Int32>();
                    entry["a"] = 1;
                    return located.IndexOfValue(1) + entry["a"];
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS003:7,RKCS003:10", AnalyzerRunner.Describe(diagnostics));
    }

    // 사전형이어도 정수 위치로 읽고 쓰는 멤버(SortedList의 GetKeyAtIndex·GetValueAtIndex·SetValueAtIndex,
    // OrderedDictionary의 GetAt·SetAt)는 여러 개로 다룬다.
    [TestMethod]
    public async Task DictionaryPositionMembersNeedPluralAsync()
    {
        const string Source = """
            using System.Collections.Generic;

            public static class Reader
            {
                public static System.Int32 Read()
                {
                    SortedList<string, System.Int32> first = new() { ["a"] = 1 };
                    SortedList<string, System.Int32> top = new() { ["a"] = 1 };
                    top.SetValueAtIndex(0, 2);
                    SortedList<string, System.Int32> head = new() { ["a"] = 1 };
                    OrderedDictionary<string, System.Int32> ordered = new() { ["a"] = 1 };
                    ordered.SetAt(0, 2);
                    OrderedDictionary<string, System.Int32> front = new() { ["a"] = 1 };
                    SortedList<string, System.Int32> entry = new() { ["a"] = 1 };
                    return first.GetValueAtIndex(0) + head.GetKeyAtIndex(0).Length + front.GetAt(0).Value + entry["a"];
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS003:7,RKCS003:8,RKCS003:10,RKCS003:11,RKCS003:13", AnalyzerRunner.Describe(diagnostics));
    }
}

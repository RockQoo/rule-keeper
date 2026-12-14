using RuleKeeper.CSharp.Analyzers.Rules;

namespace RuleKeeper.CSharp.Analyzers.Tests;

// RKCS003: 컬렉션 타입이어도 변수를 키·인덱스로 하나씩만 꺼내 쓰면 단수 이름을 허용한다(2026-12-15 사용자 결정).
[TestClass]
public sealed class CollectionUsageTests
{
    private const string ManyUsesSource = """
        using System.Collections.Generic;
        using System.Linq;
        using System.Text.Json.Nodes;

        public static class Reader
        {
            public static System.Int32 Read(JsonObject looped, JsonObject queried, JsonObject counted)
            {
                var total = 0;
                foreach (var pair in looped)
                {
                    total += pair.Key.Length;
                }

                total += queried.Select(pair => pair.Key).Count();
                total += counted.Count + counted["a"]!.GetValue<System.Int32>();
                return total;
            }

            public static System.Int32 Pass(JsonObject passed, JsonObject spread)
            {
                List<KeyValuePair<string, JsonNode?>> copies = [.. spread];
                return Sum(passed) + copies.Count;
            }

            private static System.Int32 Sum(IEnumerable<KeyValuePair<string, JsonNode?>> pairs)
            {
                return pairs.Count();
            }
        }
        """;

    private const string NeutralUsesSource = """
        using System.Text.Json.Nodes;

        public sealed class Relay
        {
            private JsonObject? _last;

            public JsonObject Forward(JsonObject message, JsonObject untouched)
            {
                Log(message);
                Keep(untouched);
                _last = message;
                message["seen"] = true;
                return message;
            }

            private static void Log(object value)
            {
                System.Console.WriteLine(value);
            }

            private void Keep(JsonObject entry)
            {
                _last = entry;
            }
        }
        """;

    private const string ScopedVariablesSource = """
        using System.Collections.Generic;
        using System.Linq;
        using System.Text.Json.Nodes;

        public static class Calls
        {
            public static System.Int32 Count(JsonArray calls, Dictionary<string, JsonObject> byKey, JsonNode node)
            {
                var total = calls.OfType<JsonObject>().Count(call => call["to"] is not null);
                total += calls.OfType<JsonObject>().Count(_ => true);
                if (byKey.TryGetValue("a", out var found) && found["x"] is not null)
                {
                    total++;
                }

                if (node is JsonObject target && target["y"] is not null)
                {
                    total++;
                }

                return total;
            }
        }
        """;

    private static Task<IReadOnlyList<Microsoft.CodeAnalysis.Diagnostic>> RunAsync(string source)
    {
        return AnalyzerRunner.RunAsync(new CollectionNameAnalyzer(), source);
    }

    [TestMethod]
    public async Task JsonObjectReadByKeyIsSingleAsync()
    {
        const string Source = """
            using System.Text.Json.Nodes;

            public static class Reader
            {
                public static string Read(JsonNode reply)
                {
                    JsonObject item = reply["result"]![0]!.AsObject();
                    var request = new JsonObject { ["id"] = 1, ["method"] = "a" };
                    request["params"] = item["name"]!.DeepClone();
                    return item["name"]!.GetValue<string>() + request.ToJsonString();
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual(string.Empty, AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task JsonObjectTreatedAsManyNeedsPluralAsync()
    {
        var diagnostics = await RunAsync(ManyUsesSource);
        Assert.AreEqual(
            "RKCS003:7,RKCS003:7,RKCS003:7,RKCS003:20,RKCS003:20",
            AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task ListNamedSingularWithAddOrForeachStillNeedsPluralAsync()
    {
        const string Source = """
            using System.Collections.Generic;

            public static class Names
            {
                public static System.Int32 Build()
                {
                    var name = new List<string>();
                    name.Add("a");
                    var list = new List<string> { "b" };
                    var total = 0;
                    foreach (var entry in list)
                    {
                        total += entry.Length;
                    }

                    return total + name[0].Length;
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS003:7,RKCS003:9", AnalyzerRunner.Describe(diagnostics));
    }

    // 정수 인덱스로 읽는 List·배열은 단건 접근만 해도 복수형을 요구한다(완화는 키로 꺼내는 사전형 타입만).
    [TestMethod]
    public async Task PositionalContainersReadByIndexStillNeedPluralAsync()
    {
        const string Source = """
            using System.Collections.Generic;

            public static class Header
            {
                public static System.Int32 Read(List<System.Int32> first, System.Byte[] header)
                {
                    header[0] = 1;
                    return first[0] + header[0];
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS003:5,RKCS003:5", AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task DictionaryReadByKeyIsSingleAsync()
    {
        const string Source = """
            using System.Collections.Generic;

            public sealed class Scores
            {
                private readonly Dictionary<string, System.Int32> _lookup = new();

                public System.Int32 Read(string key)
                {
                    _lookup[key] = 1;
                    return _lookup.TryGetValue(key, out var value) && _lookup.ContainsKey(key) ? value : 0;
                }
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual(string.Empty, AnalyzerRunner.Describe(diagnostics));
    }

    // 같은 타입·object 매개변수로 넘김, 반환, 대입은 어느 쪽으로도 세지 않는다. 단건 접근이 하나도 없으면 복수형을 요구한다.
    [TestMethod]
    public async Task NeutralUsesNeedOneSingleAccessAsync()
    {
        var diagnostics = await RunAsync(NeutralUsesSource);
        Assert.AreEqual("RKCS003:5,RKCS003:7,RKCS003:21", AnalyzerRunner.Describe(diagnostics));
    }

    // 바깥에서 쓰는 선언(공개 필드·속성, 위치 record 매개변수, 본문 없는 매개변수)은 쓰임을 알 수 없어 복수형을 요구한다.
    [TestMethod]
    public async Task DeclarationsUsedOutsideNeedPluralAsync()
    {
        const string Source = """
            using System.Text.Json.Nodes;

            public sealed record Tool(string Name, JsonObject Schema);

            public abstract class Handler
            {
                public JsonObject Payload { get; } = new();

                public abstract void Handle(JsonObject request);

                public string Name => Payload["name"]!.GetValue<string>();
            }
            """;
        var diagnostics = await RunAsync(Source);
        Assert.AreEqual("RKCS003:3,RKCS003:7,RKCS003:9", AnalyzerRunner.Describe(diagnostics));
    }

    [TestMethod]
    public async Task LambdaPatternAndOutVariablesUseTheirScopeAsync()
    {
        var diagnostics = await RunAsync(ScopedVariablesSource);
        Assert.AreEqual(string.Empty, AnalyzerRunner.Describe(diagnostics));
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

                    foreach (var pair in coalesced ?? new Dictionary<string, System.Int32>())
                    {
                        total += pair.Value;
                    }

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
}

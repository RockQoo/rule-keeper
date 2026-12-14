using System.Text.Json;
using RuleKeeper.Core.Configuration;
using RuleKeeper.CSharp;

namespace RuleKeeper.Tests;

[TestClass]
public sealed class ConfigTests
{
    private static readonly string[] s_knownLanguages = ["csharp", "cpp"];

    [TestMethod]
    public void SectionsTurnLanguagesOn()
    {
        var config = Parse("""
            { "csharp": { "targets": ["A.slnx"] }, "exclude": ["**/Gen/**"], "timeoutSeconds": 30 }
            """);
        CollectionAssert.AreEqual(new[] { "csharp" }, config.Languages.ToArray());
        CollectionAssert.AreEqual(new[] { "**/Gen/**" }, config.Excludes.ToArray());
        Assert.AreEqual(TimeSpan.FromSeconds(30), config.Timeout);
        Assert.AreEqual(JsonValueKind.Object, config.GetSection("csharp").ValueKind);
    }

    [TestMethod]
    public void UnknownKeyAndBadValuesFail()
    {
        Assert.ThrowsExactly<ConfigException>(() => Parse("""{ "python": {} }"""));
        Assert.ThrowsExactly<ConfigException>(() => Parse("""{ "languages": ["go"] }"""));
        Assert.ThrowsExactly<ConfigException>(() => Parse("""{ "timeoutSeconds": 0 }"""));
        Assert.ThrowsExactly<ConfigException>(() => Parse("""[]"""));
    }

    [TestMethod]
    public void DefaultTimeoutIsUsed()
    {
        var config = Parse("""{ "languages": ["cpp"] }""");
        CollectionAssert.AreEqual(new[] { "cpp" }, config.Languages.ToArray());
        Assert.AreEqual(TimeSpan.FromSeconds(RuleKeeperConfig.DefaultTimeoutSeconds), config.Timeout);
    }

    [TestMethod]
    [DataRow("**/Gen/**", "Src/Net/Gen/Packet.cs", true)]
    [DataRow("**/Gen/**", "Gen/Packet.cs", true)]
    [DataRow("**/Gen/**", "Src/General/Packet.cs", false)]
    [DataRow("*.g.cs", "Src/Net/Packet.g.cs", true)]
    [DataRow("samples/**", "samples/SampleApp/Program.cs", true)]
    [DataRow("samples/**", "src/samples.cs", false)]
    [DataRow("src/?.cs", "src/A.cs", true)]
    public void GlobMatches(string pattern, string path, bool isExpected)
    {
        Assert.AreEqual(isExpected, new GlobPattern(pattern).IsMatch(path));
    }

    [TestMethod]
    public void CSharpSectionDefaultsAndChecks()
    {
        var defaults = ParseCSharp("{}");
        Assert.IsTrue(defaults.IsFormatCheckEnabled);
        Assert.IsTrue(ParseCSharp("""{ "targets": ["A.csproj"] }""").IsFormatCheckEnabled);
        Assert.AreEqual("Debug", defaults.Configuration);
        Assert.IsFalse(ParseCSharp("""{ "formatCheck": false }""").IsFormatCheckEnabled);
        Assert.ThrowsExactly<ConfigException>(() => ParseCSharp("""{ "configuration": "Release;x" }"""));
        Assert.ThrowsExactly<ConfigException>(() => ParseCSharp("""{ "unknown": 1 }"""));
    }

    [TestMethod]
    public void TimeoutWithWrongTypeIsConfigError()
    {
        Assert.ThrowsExactly<ConfigException>(() => Parse("""{ "timeoutSeconds": "600" }"""));
        Assert.ThrowsExactly<ConfigException>(() => Parse("""{ "timeoutSeconds": null }"""));
        Assert.ThrowsExactly<ConfigException>(() => Parse("""{ "timeoutSeconds": 1.5 }"""));
    }

    private static CSharpOptions ParseCSharp(string json)
    {
        using var document = JsonDocument.Parse(json);
        return CSharpOptions.Parse(document.RootElement.Clone());
    }

    private static RuleKeeperConfig Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        return RuleKeeperConfig.Parse(document.RootElement.Clone(), s_knownLanguages);
    }
}

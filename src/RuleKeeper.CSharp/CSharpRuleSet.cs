using System.Text.RegularExpressions;

namespace RuleKeeper.CSharp;

// rule-keeper가 보고하는 C# 규칙 ID: 자작 규칙 RKCS001~016과 규칙 묶음(csharp.globalconfig)이 켠 .NET 내장 검사.
internal static partial class CSharpRuleSet
{
    public const string InvalidOptionRuleId = "RKCS900";
    public const string SuppressionRecordRuleId = "RKCS901";
    public const string WhitespaceRuleId = "WHITESPACE";
    private const Int32 FirstRuleNumber = 1;
    private const Int32 LastRuleNumber = 16;

    public static IReadOnlyList<string> OwnRuleIds { get; } =
    [
        .. Enumerable.Range(FirstRuleNumber, LastRuleNumber).Select(number => $"RKCS{number:000}"),
        InvalidOptionRuleId,
    ];

    public static bool IsOwnRule(string ruleId)
    {
        return ruleId.StartsWith("RKCS", StringComparison.Ordinal);
    }

    // 규칙 묶음에서 severity를 none이 아닌 값으로 켠 내장 검사 ID.
    public static IReadOnlyList<string> ReadBuiltInRuleIds(string globalConfigPath)
    {
        return [.. File.ReadLines(globalConfigPath)
            .Select(line => SeverityLineRegex().Match(line))
            .Where(match => match.Success && match.Groups["severity"].Value != "none")
            .Select(match => match.Groups["id"].Value)
            .Distinct(StringComparer.Ordinal)];
    }

    [GeneratedRegex(@"^\s*dotnet_diagnostic\.(?<id>[A-Za-z]+\d+)\.severity\s*=\s*(?<severity>\w+)")]
    private static partial Regex SeverityLineRegex();
}

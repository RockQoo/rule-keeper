using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace RuleKeeper.CSharp.Analyzers.Infrastructure;

internal static class AnalyzerOptionsReader
{
    public static bool IsEnabled(AnalyzerOptions options, SyntaxTree tree, string name, bool isEnabledByDefault)
    {
        var value = GetValue(options, tree, name);
        return bool.TryParse(value, out var isEnabled) ? isEnabled : isEnabledByDefault;
    }

    public static Int32 GetInt(AnalyzerOptions options, SyntaxTree tree, string name, Int32 defaultValue)
    {
        return TryParseInt(GetValue(options, tree, name)) ?? defaultValue;
    }

    public static LineLimits GetLimits(AnalyzerOptions options, SyntaxTree tree, LimitOption limit)
    {
        return ReadLimits(options, tree, limit).Effective;
    }

    // 읽을 수 없는 값은 그 값의 기본값으로 바꾼다. 그래도 0 < warning < error가 아니면 둘 다 기본값을 쓴다.
    public static LimitReading ReadLimits(AnalyzerOptions options, SyntaxTree tree, LimitOption limit)
    {
        var warningText = GetValue(options, tree, limit.WarningName);
        var errorText = GetValue(options, tree, limit.ErrorName);
        var warning = TryParseInt(warningText);
        var error = TryParseInt(errorText);
        var requested = new LineLimits(warning ?? limit.Defaults.Warning, error ?? limit.Defaults.Error);
        var isValidPair = requested.Warning > 0 && requested.Error > requested.Warning;
        var effective = isValidPair ? requested : limit.Defaults;
        return new LimitReading(warningText, errorText, warning, error, effective);
    }

    public static Int32? TryParseInt(string? value)
    {
        return Int32.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result)
            ? result
            : null;
    }

    public static ImmutableHashSet<string> GetSet(
        AnalyzerOptions options,
        SyntaxTree tree,
        string name,
        IEnumerable<string>? defaultValues = null)
    {
        var value = GetValue(options, tree, name);
        var values = value is null
            ? defaultValues ?? Array.Empty<string>()
            : value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        return ImmutableHashSet.CreateRange(
            StringComparer.Ordinal,
            values.Select(item => item.Trim()).Where(item => item.Length > 0));
    }

    public static string? GetValue(AnalyzerOptions options, SyntaxTree tree, string name)
    {
        var key = RuleOptions.Prefix + name;
        var provider = options.AnalyzerConfigOptionsProvider;
        if (provider.GetOptions(tree).TryGetValue(key, out var treeValue))
        {
            return treeValue;
        }

        return provider.GlobalOptions.TryGetValue(key, out var globalValue) ? globalValue : null;
    }
}

internal sealed class LimitReading
{
    public LimitReading(string? warningText, string? errorText, Int32? warning, Int32? error, LineLimits effective)
    {
        WarningText = warningText;
        ErrorText = errorText;
        Warning = warning;
        Error = error;
        Effective = effective;
    }

    public string? WarningText { get; }

    public string? ErrorText { get; }

    public Int32? Warning { get; }

    public Int32? Error { get; }

    public LineLimits Effective { get; }
}

using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace RuleKeeper.CSharp.Analyzers.Infrastructure;

// rule-keeper가 붙인 빌드에서 error 진단이 컴파일을 실패시키면 MSBuild가 그 프로젝트를 참조하는 프로젝트를
// 모두 건너뛰어 결과가 빠진다. 그래서 error 진단은 원래 심각도를 속성에 담은 warning으로 보고하고,
// rule-keeper가 결과를 읽을 때 원래 심각도로 되돌린다. 사용자가 직접 정한 심각도는 건드리지 않는다.
internal static class RuleSeverityPolicy
{
    public const string PolicySeverityProperty = "policySeverity";
    private const string StandaloneProperty = "build_property.RuleKeeperStandalone";
    private const string AllAnalyzersSeverityKey = "dotnet_analyzer_diagnostic.severity";
    private const string CategorySeverityKeyFormat = "dotnet_analyzer_diagnostic.category-{0}.severity";
    private const string ErrorPolicyValue = "error";

    private static readonly ImmutableDictionary<string, string?> s_errorPolicyProperties =
        ImmutableDictionary<string, string?>.Empty.Add(PolicySeverityProperty, ErrorPolicyValue);

    public static Diagnostic Create(
        DiagnosticDescriptor descriptor,
        Location location,
        AnalyzerOptions options,
        CompilationOptions compilationOptions,
        CancellationToken cancellationToken,
        params object?[] messageArgs)
    {
        var tree = location.SourceTree;
        if (descriptor.DefaultSeverity != DiagnosticSeverity.Error ||
            !IsStandalone(options) ||
            IsCompilerSeverityConfigured(descriptor.Id, tree, compilationOptions, cancellationToken) ||
            IsBulkSeverityConfigured(descriptor.Category, tree, options))
        {
            return Diagnostic.Create(descriptor, location, messageArgs);
        }

        return Diagnostic.Create(
            descriptor,
            location,
            DiagnosticSeverity.Warning,
            additionalLocations: null,
            s_errorPolicyProperties,
            messageArgs);
    }

    public static Diagnostic Create(
        DiagnosticDescriptor descriptor,
        Location location,
        SymbolAnalysisContext context,
        params object?[] messageArgs)
    {
        var compilationOptions = context.Compilation.Options;
        var token = context.CancellationToken;
        return Create(descriptor, location, context.Options, compilationOptions, token, messageArgs);
    }

    public static Diagnostic Create(
        DiagnosticDescriptor descriptor,
        Location location,
        SyntaxNodeAnalysisContext context,
        params object?[] messageArgs)
    {
        var compilationOptions = context.Compilation.Options;
        var token = context.CancellationToken;
        return Create(descriptor, location, context.Options, compilationOptions, token, messageArgs);
    }

    private static bool IsStandalone(AnalyzerOptions options)
    {
        var globalOptions = options.AnalyzerConfigOptionsProvider.GlobalOptions;
        return globalOptions.TryGetValue(StandaloneProperty, out var value) &&
            bool.TryParse(value, out var isStandalone) &&
            isStandalone;
    }

    // dotnet_diagnostic.<id>.severity, 전역 설정, ruleset, /warnaserror+:<id>.
    private static bool IsCompilerSeverityConfigured(
        string id,
        SyntaxTree? tree,
        CompilationOptions compilationOptions,
        CancellationToken cancellationToken)
    {
        var isFound = compilationOptions.SpecificDiagnosticOptions.TryGetValue(id, out var value);
        if (IsConfigured(isFound, value))
        {
            return true;
        }

        var treeOptions = compilationOptions.SyntaxTreeOptionsProvider;
        if (treeOptions is null)
        {
            return false;
        }

        var isTreeConfigured = tree is not null &&
            IsConfigured(treeOptions.TryGetDiagnosticValue(tree, id, cancellationToken, out value), value);
        return isTreeConfigured ||
            IsConfigured(treeOptions.TryGetGlobalDiagnosticValue(id, cancellationToken, out value), value);
    }

    // dotnet_analyzer_diagnostic.severity와 dotnet_analyzer_diagnostic.category-<category>.severity.
    private static bool IsBulkSeverityConfigured(string category, SyntaxTree? tree, AnalyzerOptions options)
    {
        var provider = options.AnalyzerConfigOptionsProvider;
        var treeOptions = tree is null ? provider.GlobalOptions : provider.GetOptions(tree);
        var categoryKey = string.Format(CultureInfo.InvariantCulture, CategorySeverityKeyFormat, category);
        foreach (var key in new[] { categoryKey, AllAnalyzersSeverityKey })
        {
            if (treeOptions.TryGetValue(key, out _) || provider.GlobalOptions.TryGetValue(key, out _))
            {
                return true;
            }
        }

        return false;
    }

    // rule-keeper가 넣은 WarningsNotAsErrors는 "default" 항목을 만든다. 사용자의 선택이 아니다.
    private static bool IsConfigured(bool isFound, ReportDiagnostic value)
    {
        return isFound && value != ReportDiagnostic.Default;
    }
}

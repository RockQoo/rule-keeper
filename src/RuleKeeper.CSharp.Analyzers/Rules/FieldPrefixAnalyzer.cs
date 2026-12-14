using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS014: private·internal 필드 접두사. 인스턴스 _camel, static s_camel, [ThreadStatic] t_camel. const는 대상이 아니다.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FieldPrefixAnalyzer : DiagnosticAnalyzer
{
    private const string ThreadStaticAttribute = "System.ThreadStaticAttribute";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_fieldPrefix);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeField, SymbolKind.Field);
    }

    private static void AnalyzeField(SymbolAnalysisContext context)
    {
        var field = (IFieldSymbol)context.Symbol;
        if (field.IsImplicitlyDeclared ||
            field.IsConst ||
            (field.DeclaredAccessibility != Accessibility.Private &&
                field.DeclaredAccessibility != Accessibility.Internal))
        {
            return;
        }

        var requiredPrefix = HasThreadStaticAttribute(field) ? "t_" : field.IsStatic ? "s_" : "_";
        if (HasValidName(field.Name, requiredPrefix))
        {
            return;
        }

        context.ReportDiagnostic(RuleSeverityPolicy.Create(
            RuleDefinitions.s_fieldPrefix,
            field.Locations[0],
            context,
            field.Name,
            requiredPrefix));
    }

    private static bool HasThreadStaticAttribute(IFieldSymbol field)
    {
        return field.GetAttributes()
            .Any(attribute => attribute.AttributeClass?.ToDisplayString() == ThreadStaticAttribute);
    }

    private static bool HasValidName(string name, string prefix)
    {
        if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Length == prefix.Length)
        {
            return false;
        }

        return char.IsLower(name[prefix.Length]);
    }
}

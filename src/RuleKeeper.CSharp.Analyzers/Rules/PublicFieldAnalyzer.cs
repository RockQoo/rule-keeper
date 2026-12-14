using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS001: public 인스턴스 필드 금지. struct(패킷, 데이터 행)와 static·const 필드는 대상이 아니다.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PublicFieldAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_publicField);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeField, SymbolKind.Field);
    }

    private static void AnalyzeField(SymbolAnalysisContext context)
    {
        var field = (IFieldSymbol)context.Symbol;
        if (field.DeclaredAccessibility != Accessibility.Public ||
            field.IsConst ||
            field.IsStatic ||
            field.IsImplicitlyDeclared ||
            field.ContainingType.TypeKind != TypeKind.Class)
        {
            return;
        }

        if (!IsAllowedByAttribute(field, context.Options))
        {
            context.ReportDiagnostic(RuleSeverityPolicy.Create(
                RuleDefinitions.s_publicField,
                field.Locations[0],
                context,
                field.Name));
        }
    }

    private static bool IsAllowedByAttribute(IFieldSymbol field, AnalyzerOptions options)
    {
        var tree = field.Locations.Length > 0 ? field.Locations[0].SourceTree : null;
        if (tree is null)
        {
            return true;
        }

        var allowedAttributes = AnalyzerOptionsReader.GetSet(options, tree, RuleOptions.PublicFieldAllowedAttributes);
        return SymbolFacts.HasAttribute(field, allowedAttributes) ||
            SymbolFacts.HasAttribute(field.ContainingType, allowedAttributes);
    }
}

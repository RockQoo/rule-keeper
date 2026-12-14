using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS003: 컬렉션 이름은 복수형.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class CollectionNameAnalyzer : DiagnosticAnalyzer
{
    private static readonly string[] s_irregularPluralSuffixes =
    {
        "Children",
        "Criteria",
        "Data",
        "Indices",
        "Matrices",
        "Men",
        "People",
        "Women",
    };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_collectionName);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeVariable, VariableDeclarations.Kinds);
        context.RegisterSyntaxNodeAction(AnalyzeParameter, SyntaxKind.Parameter);
        context.RegisterSyntaxNodeAction(AnalyzeProperty, SyntaxKind.PropertyDeclaration);
    }

    private static void AnalyzeVariable(SyntaxNodeAnalysisContext context)
    {
        var variable = VariableDeclarations.Read(context);
        if (variable is not { } declared || !SymbolFacts.IsCollection(declared.Type))
        {
            return;
        }

        var symbol = declared.Symbol;

        var candidateName = symbol is IFieldSymbol ? SymbolFacts.StripFieldPrefix(symbol.Name) : symbol.Name;
        var kind = symbol.Kind.ToString().ToLowerInvariant();
        ReportIfSingular(context, declared.Identifier.GetLocation(), candidateName, symbol.Name, kind);
    }

    private static void AnalyzeParameter(SyntaxNodeAnalysisContext context)
    {
        var declaration = (ParameterSyntax)context.Node;
        var parameter = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
        if (parameter is null ||
            !SymbolFacts.IsCollection(parameter.Type) ||
            SymbolFacts.IsExternalContract(parameter.ContainingSymbol))
        {
            return;
        }

        var location = declaration.Identifier.GetLocation();
        ReportIfSingular(context, location, parameter.Name, parameter.Name, "parameter");
    }

    private static void AnalyzeProperty(SyntaxNodeAnalysisContext context)
    {
        var declaration = (PropertyDeclarationSyntax)context.Node;
        var property = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
        if (property is null ||
            !SymbolFacts.IsCollection(property.Type) ||
            SymbolFacts.IsExternalContract(property))
        {
            return;
        }

        var location = declaration.Identifier.GetLocation();
        ReportIfSingular(context, location, property.Name, property.Name, "property");
    }

    private static void ReportIfSingular(
        SyntaxNodeAnalysisContext context,
        Location location,
        string candidateName,
        string reportedName,
        string symbolKind)
    {
        if (candidateName.EndsWith("s", StringComparison.OrdinalIgnoreCase) ||
            s_irregularPluralSuffixes.Any(suffix => candidateName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            RuleDefinitions.s_collectionName,
            location,
            symbolKind,
            reportedName));
    }
}

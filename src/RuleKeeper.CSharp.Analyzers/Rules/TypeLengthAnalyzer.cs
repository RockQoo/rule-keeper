using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS007: 타입 길이. 기본 300줄 초과 warning, 500줄 초과 error.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypeLengthAnalyzer : DiagnosticAnalyzer
{
    private const string MigrationType = "Microsoft.EntityFrameworkCore.Migrations.Migration";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_typeLengthWarning, RuleDefinitions.s_typeLengthError);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            AnalyzeType,
            SyntaxKind.ClassDeclaration,
            SyntaxKind.StructDeclaration,
            SyntaxKind.InterfaceDeclaration,
            SyntaxKind.RecordDeclaration,
            SyntaxKind.RecordStructDeclaration);
    }

    private static void AnalyzeType(SyntaxNodeAnalysisContext context)
    {
        var declaration = (TypeDeclarationSyntax)context.Node;
        var type = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
        if (type is null || IsExcluded(context, declaration, type))
        {
            return;
        }

        var lineCount = SyntaxFactsEx.CountPhysicalLines(declaration);
        var limits = AnalyzerOptionsReader.GetLimits(context.Options, declaration.SyntaxTree, RuleOptions.s_typeLines);
        var descriptor = SyntaxFactsEx.SelectLengthDescriptor(
            lineCount,
            limits,
            RuleDefinitions.s_typeLengthWarning,
            RuleDefinitions.s_typeLengthError);
        if (descriptor is null)
        {
            return;
        }

        context.ReportDiagnostic(RuleSeverityPolicy.Create(
            descriptor,
            declaration.Identifier.GetLocation(),
            context,
            type.Name,
            lineCount,
            SyntaxFactsEx.GetExceededLimit(descriptor, limits)));
    }

    private static bool IsExcluded(
        SyntaxNodeAnalysisContext context,
        TypeDeclarationSyntax declaration,
        INamedTypeSymbol type)
    {
        var excludedSuffixes = AnalyzerOptionsReader.GetSet(
            context.Options,
            declaration.SyntaxTree,
            RuleOptions.TypeLengthExcludedSuffixes);
        if (excludedSuffixes.Any(suffix => type.Name.EndsWith(suffix, StringComparison.Ordinal)))
        {
            return true;
        }

        for (var baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            if (baseType.ToDisplayString() == MigrationType)
            {
                return true;
            }
        }

        return false;
    }
}

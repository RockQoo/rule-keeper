using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS006: 메서드 길이. 기본 30줄 초과 warning, 100줄 초과 error.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MethodLengthAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_methodLengthWarning, RuleDefinitions.s_methodLengthError);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(
            AnalyzeDeclaration,
            SyntaxKind.MethodDeclaration,
            SyntaxKind.ConstructorDeclaration,
            SyntaxKind.DestructorDeclaration,
            SyntaxKind.OperatorDeclaration,
            SyntaxKind.ConversionOperatorDeclaration,
            SyntaxKind.GetAccessorDeclaration,
            SyntaxKind.SetAccessorDeclaration,
            SyntaxKind.InitAccessorDeclaration,
            SyntaxKind.AddAccessorDeclaration,
            SyntaxKind.RemoveAccessorDeclaration,
            SyntaxKind.LocalFunctionStatement);
    }

    private static void AnalyzeDeclaration(SyntaxNodeAnalysisContext context)
    {
        var declaration = context.Node;
        var lineCount = SyntaxFactsEx.CountPhysicalLines(declaration);
        var limits = AnalyzerOptionsReader.GetLimits(
            context.Options,
            declaration.SyntaxTree,
            RuleOptions.s_methodLines);
        var descriptor = SyntaxFactsEx.SelectLengthDescriptor(
            lineCount,
            limits,
            RuleDefinitions.s_methodLengthWarning,
            RuleDefinitions.s_methodLengthError);
        if (descriptor is null)
        {
            return;
        }

        context.ReportDiagnostic(RuleSeverityPolicy.Create(
            descriptor,
            SyntaxFactsEx.GetIdentifierLocation(declaration),
            context,
            SyntaxFactsEx.GetDeclarationName(declaration),
            lineCount,
            SyntaxFactsEx.GetExceededLimit(descriptor, limits)));
    }
}

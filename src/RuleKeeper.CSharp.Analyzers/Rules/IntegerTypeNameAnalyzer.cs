using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS011: 크기가 드러나는 정수 타입 이름을 쓴다. float, double, bool, string, char, decimal, object는 그대로 둔다.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class IntegerTypeNameAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_integerTypeName);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzePredefinedType, SyntaxKind.PredefinedType);
    }

    private static void AnalyzePredefinedType(SyntaxNodeAnalysisContext context)
    {
        var predefinedType = (PredefinedTypeSyntax)context.Node;
        var replacement = GetReplacement(predefinedType.Keyword.Kind());
        if (replacement is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            RuleDefinitions.s_integerTypeName,
            predefinedType.GetLocation(),
            replacement,
            predefinedType.Keyword.ValueText));
    }

    private static string? GetReplacement(SyntaxKind keyword)
    {
        return keyword switch
        {
            SyntaxKind.IntKeyword => "Int32",
            SyntaxKind.LongKeyword => "Int64",
            SyntaxKind.ShortKeyword => "Int16",
            SyntaxKind.SByteKeyword => "SByte",
            SyntaxKind.UIntKeyword => "UInt32",
            SyntaxKind.ULongKeyword => "UInt64",
            SyntaxKind.UShortKeyword => "UInt16",
            SyntaxKind.ByteKeyword => "Byte",
            _ => null,
        };
    }
}

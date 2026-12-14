using System;
using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS005: 매직 넘버 금지. 테스트 프로젝트는 기본으로 보지 않는다.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MagicNumberAnalyzer : DiagnosticAnalyzer
{
    private static readonly string[] s_defaultAllowedValues = { "-1", "0", "1", "2" };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_magicNumber);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(startContext =>
        {
            var isTestAssembly = SymbolFacts.IsTestProject(startContext.Compilation, startContext.Options);
            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeLiteral(nodeContext, isTestAssembly),
                SyntaxKind.NumericLiteralExpression);
        });
    }

    private static void AnalyzeLiteral(SyntaxNodeAnalysisContext context, bool isTestAssembly)
    {
        var literal = (LiteralExpressionSyntax)context.Node;
        var shouldAnalyzeTests = AnalyzerOptionsReader.IsEnabled(
            context.Options,
            literal.SyntaxTree,
            RuleOptions.AnalyzeTestProjects,
            isEnabledByDefault: false);
        if (isTestAssembly && !shouldAnalyzeTests)
        {
            return;
        }

        var (value, diagnosticNode) = GetLiteralValue(literal);
        if (IsExcludedContext(literal) || IsNamedDeclarationValue(diagnosticNode) || IsAllowedValue(context, value))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(RuleDefinitions.s_magicNumber, diagnosticNode.GetLocation(), value));
    }

    private static bool IsAllowedValue(SyntaxNodeAnalysisContext context, string value)
    {
        var allowedValues = AnalyzerOptionsReader.GetSet(
            context.Options,
            context.Node.SyntaxTree,
            RuleOptions.AllowMagicNumbers,
            s_defaultAllowedValues);
        return allowedValues.Contains(value);
    }

    private static bool IsExcludedContext(LiteralExpressionSyntax literal)
    {
        if (literal.FirstAncestorOrSelf<AttributeArgumentSyntax>() is not null ||
            literal.FirstAncestorOrSelf<EnumMemberDeclarationSyntax>() is not null ||
            IsConstantInitializer(literal))
        {
            return true;
        }

        if (literal.Parent is BinaryExpressionSyntax binary && binary.IsKind(SyntaxKind.LeftShiftExpression))
        {
            return true;
        }

        return literal.Parent?.Parent is BinaryExpressionSyntax parentBinary &&
            parentBinary.IsKind(SyntaxKind.LeftShiftExpression);
    }

    // 선언한 이름이 값을 설명한다: "var maxRetries = 3;", "s_timeout = TimeSpan.FromSeconds(30);".
    // "count * 37"처럼 초기값의 일부인 숫자는 따로 이름이 필요하다.
    private static bool IsNamedDeclarationValue(SyntaxNode value)
    {
        var parent = value.Parent;
        if (parent is ArgumentSyntax { Parent: ArgumentListSyntax { Parent: { } call } } &&
            call is InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax)
        {
            parent = call.Parent;
        }

        return parent is EqualsValueClauseSyntax
        {
            Parent: VariableDeclaratorSyntax or PropertyDeclarationSyntax,
        };
    }

    private static bool IsConstantInitializer(LiteralExpressionSyntax literal)
    {
        if (literal.FirstAncestorOrSelf<VariableDeclarationSyntax>() is not { } declaration)
        {
            return false;
        }

        var owner = declaration.Parent;
        return (owner is LocalDeclarationStatementSyntax local && local.Modifiers.Any(SyntaxKind.ConstKeyword)) ||
            (owner is FieldDeclarationSyntax field && field.Modifiers.Any(SyntaxKind.ConstKeyword));
    }

    private static (string Value, SyntaxNode DiagnosticNode) GetLiteralValue(LiteralExpressionSyntax literal)
    {
        var value = Convert.ToString(literal.Token.Value, CultureInfo.InvariantCulture) ?? literal.Token.ValueText;
        if (literal.Parent is PrefixUnaryExpressionSyntax unary && unary.IsKind(SyntaxKind.UnaryMinusExpression))
        {
            return ("-" + value, unary);
        }

        return (value, literal);
    }
}

using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS004: 매개변수·멤버 이름을 문자열로 쓰는 곳에 nameof를 쓴다.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class NameofAnalyzer : DiagnosticAnalyzer
{
    private const string ParamName = "paramName";
    private const string PropertyName = "propertyName";
    private const string PropertyChangedEventArgs = "System.ComponentModel.PropertyChangedEventArgs";
    private const string SystemType = "System.Type";

    private static readonly ImmutableHashSet<string> s_argumentExceptionTypes = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "System.ArgumentException",
        "System.ArgumentNullException",
        "System.ArgumentOutOfRangeException",
        "System.DuplicateWaitObjectException");

    private static readonly ImmutableHashSet<string> s_reflectionMethods = ImmutableHashSet.Create(
        StringComparer.Ordinal,
        "GetEvent",
        "GetField",
        "GetMember",
        "GetMethod",
        "GetNestedType",
        "GetProperty");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_nameof);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeArgument, SyntaxKind.Argument);
    }

    private static void AnalyzeArgument(SyntaxNodeAnalysisContext context)
    {
        var argument = (ArgumentSyntax)context.Node;
        if (argument.Expression is not LiteralExpressionSyntax literal ||
            !literal.IsKind(SyntaxKind.StringLiteralExpression))
        {
            return;
        }

        var identifier = literal.Token.ValueText;
        if (!SyntaxFacts.IsValidIdentifier(identifier) && SyntaxFacts.GetKeywordKind(identifier) == SyntaxKind.None)
        {
            return;
        }

        var identifierKind = GetArgumentKind(context, argument, identifier) ??
            GetPropertyChangedKind(context, argument, identifier) ??
            GetReflectionKind(context, argument, identifier);
        if (identifierKind is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                RuleDefinitions.s_nameof,
                literal.GetLocation(),
                identifier,
                identifierKind));
        }
    }

    private static string? GetArgumentKind(
        SyntaxNodeAnalysisContext context,
        ArgumentSyntax argument,
        string identifier)
    {
        if (argument.Parent?.Parent is not BaseObjectCreationExpressionSyntax creation)
        {
            return null;
        }

        var constructor = GetMethodSymbol(context, creation);
        if (constructor is null ||
            !s_argumentExceptionTypes.Contains(constructor.ContainingType.ToDisplayString()) ||
            GetParameterName(context, argument) != ParamName ||
            !HasMatchingParameter(context, argument, identifier))
        {
            return null;
        }

        return "parameter";
    }

    private static string? GetPropertyChangedKind(
        SyntaxNodeAnalysisContext context,
        ArgumentSyntax argument,
        string identifier)
    {
        if (argument.Parent?.Parent is not BaseObjectCreationExpressionSyntax creation)
        {
            return null;
        }

        var constructor = GetMethodSymbol(context, creation);
        if (constructor?.ContainingType.ToDisplayString() != PropertyChangedEventArgs ||
            GetParameterName(context, argument) != PropertyName ||
            !HasMatchingMember(context, argument, identifier))
        {
            return null;
        }

        return "member";
    }

    private static string? GetReflectionKind(
        SyntaxNodeAnalysisContext context,
        ArgumentSyntax argument,
        string identifier)
    {
        if (argument.Parent?.Parent is not InvocationExpressionSyntax invocation)
        {
            return null;
        }

        var method = GetMethodSymbol(context, invocation);
        if (method?.ContainingType.ToDisplayString() != SystemType ||
            !s_reflectionMethods.Contains(method.Name) ||
            !IsTypeOfContainingMember(context, invocation, identifier))
        {
            return null;
        }

        return "member";
    }

    private static bool IsTypeOfContainingMember(
        SyntaxNodeAnalysisContext context,
        InvocationExpressionSyntax invocation,
        string identifier)
    {
        if (invocation.Expression is not MemberAccessExpressionSyntax memberAccess ||
            memberAccess.Expression is not TypeOfExpressionSyntax typeOfExpression)
        {
            return false;
        }

        var reflectedType = context.SemanticModel.GetTypeInfo(typeOfExpression.Type, context.CancellationToken).Type;
        var containingType = context.SemanticModel
            .GetEnclosingSymbol(invocation.SpanStart, context.CancellationToken)?.ContainingType;
        return SymbolEqualityComparer.Default.Equals(reflectedType, containingType) &&
            containingType?.GetMembers(identifier).Length != 0;
    }

    private static IMethodSymbol? GetMethodSymbol(SyntaxNodeAnalysisContext context, SyntaxNode node)
    {
        return context.SemanticModel.GetSymbolInfo(node, context.CancellationToken).Symbol as IMethodSymbol;
    }

    private static string? GetParameterName(SyntaxNodeAnalysisContext context, ArgumentSyntax argument)
    {
        var operation = context.SemanticModel.GetOperation(argument, context.CancellationToken) as IArgumentOperation;
        return operation?.Parameter?.Name;
    }

    private static bool HasMatchingParameter(SyntaxNodeAnalysisContext context, SyntaxNode node, string identifier)
    {
        var symbol = context.SemanticModel.GetEnclosingSymbol(node.SpanStart, context.CancellationToken);
        var method = symbol as IMethodSymbol;
        return method?.Parameters.Any(parameter => parameter.Name == identifier) == true;
    }

    private static bool HasMatchingMember(SyntaxNodeAnalysisContext context, SyntaxNode node, string identifier)
    {
        var containingType = context.SemanticModel
            .GetEnclosingSymbol(node.SpanStart, context.CancellationToken)?.ContainingType;
        return containingType?.GetMembers(identifier).Length > 0;
    }
}

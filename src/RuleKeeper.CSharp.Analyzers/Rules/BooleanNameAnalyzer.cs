using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS002: bool 이름은 is, has, can, should, needs로 시작한다.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BooleanNameAnalyzer : DiagnosticAnalyzer
{
    private const string TryPrefix = "Try";

    private static readonly string[] s_statePrefixes = { "is", "has", "can", "should", "needs" };
    private static readonly string[] s_memberPrefixes = { "Is", "Has", "Can", "Should", "Needs" };
    private static readonly string[] s_methodPrefixes = { "Is", "Has", "Can", "Should", "Needs", "Exists", "Contains" };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_booleanName);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeVariable, SyntaxKind.VariableDeclarator);
        context.RegisterSyntaxNodeAction(AnalyzeParameter, SyntaxKind.Parameter);
        context.RegisterSyntaxNodeAction(AnalyzeProperty, SyntaxKind.PropertyDeclaration);
        context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
    }

    private static void AnalyzeVariable(SyntaxNodeAnalysisContext context)
    {
        var declaration = (VariableDeclaratorSyntax)context.Node;
        var symbol = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
        var type = symbol switch
        {
            IFieldSymbol field => field.Type,
            ILocalSymbol local => local.Type,
            _ => null,
        };
        if (symbol is null || !SymbolFacts.IsBoolean(type))
        {
            return;
        }

        var declaredField = symbol as IFieldSymbol;
        var candidateName = declaredField is null ? symbol.Name : SymbolFacts.StripFieldPrefix(symbol.Name);
        var prefixes = declaredField is not null && IsPascalCaseField(declaredField)
            ? s_memberPrefixes
            : s_statePrefixes;
        var kind = symbol.Kind.ToString().ToLowerInvariant();
        ReportIfInvalid(context, declaration.Identifier.GetLocation(), candidateName, symbol.Name, kind, prefixes);
    }

    // RKCS014와 같다: private·internal의 const가 아닌 필드만 _/s_/t_ camelCase이고 나머지는 PascalCase다.
    private static bool IsPascalCaseField(IFieldSymbol field)
    {
        return field.IsConst ||
            (field.DeclaredAccessibility != Accessibility.Private &&
                field.DeclaredAccessibility != Accessibility.Internal);
    }

    private static void AnalyzeParameter(SyntaxNodeAnalysisContext context)
    {
        var declaration = (ParameterSyntax)context.Node;
        var parameter = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
        if (parameter is null || !SymbolFacts.IsBoolean(parameter.Type) || IsExemptParameter(parameter))
        {
            return;
        }

        // 위치 record의 매개변수는 public 속성 이름이기도 하다.
        var isPositionalProperty = declaration.Parent?.Parent is RecordDeclarationSyntax;
        ReportIfInvalid(
            context,
            declaration.Identifier.GetLocation(),
            parameter.Name,
            parameter.Name,
            isPositionalProperty ? "record parameter" : "parameter",
            isPositionalProperty ? s_memberPrefixes : s_statePrefixes);
    }

    private static bool IsExemptParameter(IParameterSymbol parameter)
    {
        if (SymbolFacts.IsExternalContract(parameter.ContainingSymbol))
        {
            return true;
        }

        return parameter.RefKind == RefKind.Out &&
            parameter.ContainingSymbol is IMethodSymbol containingMethod &&
            containingMethod.Name.StartsWith(TryPrefix, StringComparison.Ordinal);
    }

    private static void AnalyzeProperty(SyntaxNodeAnalysisContext context)
    {
        var declaration = (PropertyDeclarationSyntax)context.Node;
        var property = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
        if (property is null || !SymbolFacts.IsBoolean(property.Type) || SymbolFacts.IsExternalContract(property))
        {
            return;
        }

        var location = declaration.Identifier.GetLocation();
        ReportIfInvalid(context, location, property.Name, property.Name, "property", s_memberPrefixes);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
    {
        var declaration = (MethodDeclarationSyntax)context.Node;
        var method = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
        if (method is null ||
            !SymbolFacts.IsBoolean(method.ReturnType) ||
            SymbolFacts.IsExternalContract(method) ||
            IsTryPatternMethod(method))
        {
            return;
        }

        var location = declaration.Identifier.GetLocation();
        ReportIfInvalid(context, location, method.Name, method.Name, "method", s_methodPrefixes);
    }

    private static void ReportIfInvalid(
        SyntaxNodeAnalysisContext context,
        Location location,
        string candidateName,
        string reportedName,
        string symbolKind,
        string[] prefixes)
    {
        if (prefixes.Any(prefix => HasWordPrefix(candidateName, prefix)))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            RuleDefinitions.s_booleanName,
            location,
            symbolKind,
            reportedName,
            string.Join(", ", prefixes)));
    }

    private static bool IsTryPatternMethod(IMethodSymbol method)
    {
        return HasWordPrefix(method.Name, TryPrefix) &&
            method.Parameters.Any(parameter => parameter.RefKind == RefKind.Out);
    }

    private static bool HasWordPrefix(string name, string prefix)
    {
        if (!name.StartsWith(prefix, StringComparison.Ordinal))
        {
            return false;
        }

        return name.Length == prefix.Length || char.IsUpper(name[prefix.Length]);
    }
}

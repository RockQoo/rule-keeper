using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS002: bool 이름은 is, has, can, should, needs로 시작한다. bool 메서드는 Exists, Contains, Try도 쓸 수 있다.
// 값을 bool로 바꾸거나 bool을 쓰고 읽는 변환 메서드(ReadBool, WriteBool, ToBoolean, OptBool)와 그 매개변수는 보지 않는다.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class BooleanNameAnalyzer : DiagnosticAnalyzer
{
    private const string TryPrefix = "Try";

    private static readonly string[] s_statePrefixes = { "is", "has", "can", "should", "needs" };
    private static readonly string[] s_memberPrefixes = { "Is", "Has", "Can", "Should", "Needs" };
    // Try는 out 매개변수가 없어도 된다(ConcurrentDictionary.TryAdd, Monitor.TryEnter처럼).
    private static readonly string[] s_methodPrefixes =
    {
        "Is",
        "Has",
        "Can",
        "Should",
        "Needs",
        "Exists",
        "Contains",
        TryPrefix,
    };

    // 변환 메서드: 이 앞말로 시작하고 Bool·Boolean으로 끝난다(2026-12-16 사용자 결정, C++ RKCPP002와 같다).
    private static readonly string[] s_conversionPrefixes = { "To", "Read", "Write", "Parse", "Opt" };
    private static readonly string[] s_conversionSuffixes = { "Bool", "Boolean" };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_booleanName);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeVariable, VariableDeclarations.Kinds);
        context.RegisterSyntaxNodeAction(AnalyzeParameter, SyntaxKind.Parameter);
        context.RegisterSyntaxNodeAction(AnalyzeProperty, SyntaxKind.PropertyDeclaration);
        context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
    }

    private static void AnalyzeVariable(SyntaxNodeAnalysisContext context)
    {
        var variable = VariableDeclarations.Read(context);
        if (variable is not { } declared || !SymbolFacts.IsBoolean(declared.Type))
        {
            return;
        }

        var symbol = declared.Symbol;

        var declaredField = symbol as IFieldSymbol;
        var candidateName = declaredField is null ? symbol.Name : SymbolFacts.StripFieldPrefix(symbol.Name);
        var prefixes = declaredField is not null && IsPascalCaseField(declaredField)
            ? s_memberPrefixes
            : s_statePrefixes;
        var kind = symbol.Kind.ToString().ToLowerInvariant();
        ReportIfInvalid(context, declared.Identifier.GetLocation(), candidateName, symbol.Name, kind, prefixes);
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
        var owner = parameter.ContainingSymbol;
        if (SymbolFacts.IsExternalContract(owner) || IsConversionMethod(owner))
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
            IsConversionMethod(method))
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

    // ReadBool은 읽은 값이 bool이라는 뜻이지 "읽었는가"를 묻는 이름이 아니다.
    private static bool IsConversionMethod(ISymbol symbol)
    {
        return symbol is IMethodSymbol method &&
            s_conversionPrefixes.Any(prefix => HasWordPrefix(method.Name, prefix)) &&
            s_conversionSuffixes.Any(suffix => method.Name.EndsWith(suffix, StringComparison.Ordinal));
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

using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS003: 컬렉션 이름은 복수형. 단, 키로 하나씩만 꺼내 쓰는 변수는 단수 이름을 허용한다(CollectionUsage).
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
        var declaration = new Declaration(
            symbol,
            declared.Type,
            declared.Identifier.GetLocation(),
            (context.Node as VariableDeclaratorSyntax)?.Initializer?.Value);
        ReportIfSingular(context, declaration, candidateName, kind, () => VariableScope(context, symbol));
    }

    private static SyntaxNode? VariableScope(SyntaxNodeAnalysisContext context, ISymbol symbol)
    {
        if (symbol is IFieldSymbol)
        {
            return PrivateMemberScope(context, symbol);
        }

        var member = context.Node.Ancestors().FirstOrDefault(node => node is MemberDeclarationSyntax);
        return member is GlobalStatementSyntax ? member.Parent : member;
    }

    // private 멤버는 그 타입 안에서만 쓰인다. partial로 나뉜 타입은 다른 파일을 볼 수 없어 쓰임을 모르는 것으로 둔다.
    private static SyntaxNode? PrivateMemberScope(SyntaxNodeAnalysisContext context, ISymbol symbol)
    {
        var references = symbol.ContainingType?.DeclaringSyntaxReferences ?? ImmutableArray<SyntaxReference>.Empty;
        if (symbol.DeclaredAccessibility != Accessibility.Private || references.Length != 1)
        {
            return null;
        }

        var typeDeclaration = references[0].GetSyntax(context.CancellationToken);
        return typeDeclaration.SyntaxTree == context.Node.SyntaxTree ? typeDeclaration : null;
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

        var declared = new Declaration(parameter, parameter.Type, declaration.Identifier.GetLocation(), null);
        ReportIfSingular(context, declared, parameter.Name, "parameter", () => ParameterScope(declaration));
    }

    // 본문이 있는 메서드·생성자·지역 함수·람다와 record가 아닌 타입의 기본 생성자만 쓰임을 안다.
    // 위치 record의 매개변수는 public 속성이고, 본문 없는 선언(abstract, 인터페이스, delegate)은 쓰는 곳이 바깥이다.
    private static SyntaxNode? ParameterScope(ParameterSyntax declaration)
    {
        var owner = declaration.Parent is BaseParameterListSyntax list ? list.Parent : declaration.Parent;
        return owner switch
        {
            AnonymousFunctionExpressionSyntax lambda => lambda,
            BaseMethodDeclarationSyntax method when HasBody(method.Body, method.ExpressionBody) => method,
            LocalFunctionStatementSyntax function when HasBody(function.Body, function.ExpressionBody) => function,
            ClassDeclarationSyntax or StructDeclarationSyntax => owner,
            _ => null,
        };
    }

    private static bool HasBody(BlockSyntax? body, ArrowExpressionClauseSyntax? expressionBody)
    {
        return body is not null || expressionBody is not null;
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

        var declared = new Declaration(
            property,
            property.Type,
            declaration.Identifier.GetLocation(),
            declaration.Initializer?.Value);
        ReportIfSingular(context, declared, property.Name, "property", () => PrivateMemberScope(context, property));
    }

    // 이름이 복수형이 아니면 쓰임을 본다. scope가 null이면 쓰임을 모르는 선언이라 복수형을 요구한다.
    private static void ReportIfSingular(
        SyntaxNodeAnalysisContext context,
        Declaration declaration,
        string candidateName,
        string symbolKind,
        Func<SyntaxNode?> findScope)
    {
        if (IsPlural(candidateName) ||
            CollectionUsage.IsDiscardName(candidateName) ||
            IsUsedAsSingleItem(context, declaration, findScope))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            RuleDefinitions.s_collectionName,
            declaration.Location,
            symbolKind,
            declaration.Symbol.Name));
    }

    private static bool IsPlural(string name)
    {
        return name.EndsWith("s", StringComparison.OrdinalIgnoreCase) ||
            s_irregularPluralSuffixes.Any(suffix => name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsUsedAsSingleItem(
        SyntaxNodeAnalysisContext context,
        Declaration declaration,
        Func<SyntaxNode?> findScope)
    {
        if (!CollectionUsage.CanRelax(declaration.Type) || findScope() is not { } scope)
        {
            return false;
        }

        return CollectionUsage.IsUsedAsSingleItem(
            context.SemanticModel,
            declaration.Symbol,
            declaration.Type,
            scope,
            declaration.Initializer,
            context.CancellationToken);
    }

    private sealed class Declaration
    {
        public Declaration(ISymbol symbol, ITypeSymbol type, Location location, ExpressionSyntax? initializer)
        {
            Symbol = symbol;
            Type = type;
            Location = location;
            Initializer = initializer;
        }

        public ISymbol Symbol { get; }

        public ITypeSymbol Type { get; }

        public Location Location { get; }

        public ExpressionSyntax? Initializer { get; }
    }
}

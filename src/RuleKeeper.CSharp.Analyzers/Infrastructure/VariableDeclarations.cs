using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace RuleKeeper.CSharp.Analyzers.Infrastructure;

// 이름을 짓는 변수 선언: 필드·지역 변수(int a = 0), foreach 변수, 패턴·out var·분해로 만든 변수(is bool a, out var a).
internal static class VariableDeclarations
{
    public static readonly ImmutableArray<SyntaxKind> Kinds = ImmutableArray.Create(
        SyntaxKind.VariableDeclarator,
        SyntaxKind.ForEachStatement,
        SyntaxKind.SingleVariableDesignation);

    // 선언한 필드나 지역 변수와 그 이름 토큰. 다른 선언이면 null.
    public static (ISymbol Symbol, ITypeSymbol Type, SyntaxToken Identifier)? Read(SyntaxNodeAnalysisContext context)
    {
        var model = context.SemanticModel;
        var token = context.CancellationToken;
        var (symbol, identifier) = context.Node switch
        {
            VariableDeclaratorSyntax declarator => (model.GetDeclaredSymbol(declarator, token), declarator.Identifier),
            ForEachStatementSyntax loop => (model.GetDeclaredSymbol(loop, token), loop.Identifier),
            SingleVariableDesignationSyntax designation =>
                (model.GetDeclaredSymbol(designation, token), designation.Identifier),
            _ => (null, default(SyntaxToken)),
        };
        var type = symbol switch
        {
            IFieldSymbol field => field.Type,
            ILocalSymbol local => local.Type,
            _ => null,
        };
        return symbol is null || type is null ? null : (symbol, type, identifier);
    }
}

using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS008: 접근 한정자를 항상 쓴다. 기본값이어도 private(멤버, 중첩 타입)와 internal(최상위 타입)을 쓴다.
// 한정자를 쓸 수 없거나 쓰면 뜻이 바뀌는 곳(인터페이스 멤버, 명시적 인터페이스 구현, static 생성자,
// partial 메서드, 소멸자, 연산자)은 대상이 아니다. partial 타입은 한 부분에만 있어도 된다.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ExplicitAccessibilityAnalyzer : DiagnosticAnalyzer
{
    private const string DeclarationSuffix = "Declaration";

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_explicitAccessibility);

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
            SyntaxKind.RecordStructDeclaration,
            SyntaxKind.EnumDeclaration,
            SyntaxKind.DelegateDeclaration);
        context.RegisterSyntaxNodeAction(
            AnalyzeMember,
            SyntaxKind.FieldDeclaration,
            SyntaxKind.EventFieldDeclaration,
            SyntaxKind.PropertyDeclaration,
            SyntaxKind.IndexerDeclaration,
            SyntaxKind.EventDeclaration,
            SyntaxKind.MethodDeclaration,
            SyntaxKind.ConstructorDeclaration);
    }

    private static void AnalyzeType(SyntaxNodeAnalysisContext context)
    {
        var declaration = (MemberDeclarationSyntax)context.Node;
        if (HasAccessibility(declaration.Modifiers) ||
            declaration.Parent is InterfaceDeclarationSyntax ||
            IsOtherPartDeclared(context, declaration))
        {
            return;
        }

        var isTopLevel = declaration.Parent is BaseNamespaceDeclarationSyntax or CompilationUnitSyntax;
        Report(context, declaration, isTopLevel ? "internal" : "private");
    }

    private static void AnalyzeMember(SyntaxNodeAnalysisContext context)
    {
        var declaration = (MemberDeclarationSyntax)context.Node;
        if (HasAccessibility(declaration.Modifiers) || !IsClassOrStructMember(declaration) || IsExempt(declaration))
        {
            return;
        }

        Report(context, declaration, "private");
    }

    private static bool IsClassOrStructMember(MemberDeclarationSyntax declaration)
    {
        return declaration.Parent?.Kind() is SyntaxKind.ClassDeclaration
            or SyntaxKind.StructDeclaration
            or SyntaxKind.RecordDeclaration
            or SyntaxKind.RecordStructDeclaration;
    }

    private static bool IsExempt(MemberDeclarationSyntax declaration)
    {
        return declaration switch
        {
            ConstructorDeclarationSyntax constructor => constructor.Modifiers.Any(SyntaxKind.StaticKeyword),
            MethodDeclarationSyntax method => method.ExplicitInterfaceSpecifier is not null ||
                method.Modifiers.Any(SyntaxKind.PartialKeyword),
            BasePropertyDeclarationSyntax property => property.ExplicitInterfaceSpecifier is not null,
            _ => false,
        };
    }

    private static bool HasAccessibility(SyntaxTokenList modifiers)
    {
        return modifiers.Any(modifier => modifier.Kind() is SyntaxKind.PublicKeyword
            or SyntaxKind.PrivateKeyword
            or SyntaxKind.ProtectedKeyword
            or SyntaxKind.InternalKeyword
            or SyntaxKind.FileKeyword);
    }

    private static bool IsOtherPartDeclared(SyntaxNodeAnalysisContext context, MemberDeclarationSyntax declaration)
    {
        if (!declaration.Modifiers.Any(SyntaxKind.PartialKeyword))
        {
            return false;
        }

        var symbol = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
        if (symbol is null)
        {
            return false;
        }

        return symbol.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(context.CancellationToken))
            .OfType<MemberDeclarationSyntax>()
            .Any(part => HasAccessibility(part.Modifiers));
    }

    private static void Report(SyntaxNodeAnalysisContext context, MemberDeclarationSyntax declaration, string expected)
    {
        var kindName = declaration.Kind().ToString();
        if (kindName.EndsWith(DeclarationSuffix, StringComparison.Ordinal))
        {
            kindName = kindName.Substring(0, kindName.Length - DeclarationSuffix.Length);
        }

        context.ReportDiagnostic(Diagnostic.Create(
            RuleDefinitions.s_explicitAccessibility,
            SyntaxFactsEx.GetIdentifierLocation(declaration),
            kindName,
            SyntaxFactsEx.GetDeclarationName(declaration),
            expected));
    }
}

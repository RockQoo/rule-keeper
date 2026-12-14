using System;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace RuleKeeper.CSharp.Analyzers.Infrastructure;

internal static class SyntaxFactsEx
{
    // SourceText는 마지막 줄바꿈 뒤에 빈 줄 하나를 더 센다. 사람과 wc -l은 세지 않는다.
    public static Int32 CountFileLines(SourceText text)
    {
        var lineCount = text.Lines.Count;
        return IsAfterFinalLineBreak(text, text.Lines[lineCount - 1]) ? lineCount - 1 : lineCount;
    }

    public static bool IsAfterFinalLineBreak(SourceText text, TextLine line)
    {
        return line.Span.IsEmpty && line.Start == text.Length;
    }

    public static Int32 CountPhysicalLines(SyntaxNode declaration)
    {
        var firstToken = declaration.GetFirstToken(includeZeroWidth: true);
        var lastToken = declaration.GetLastToken(includeZeroWidth: true);
        var span = declaration.SyntaxTree.GetLineSpan(TextSpan.FromBounds(firstToken.SpanStart, lastToken.Span.End));
        return span.EndLinePosition.Line - span.StartLinePosition.Line + 1;
    }

    public static DiagnosticDescriptor? SelectLengthDescriptor(
        Int32 lineCount,
        LineLimits limits,
        DiagnosticDescriptor warningDescriptor,
        DiagnosticDescriptor errorDescriptor)
    {
        if (lineCount > limits.Error)
        {
            return errorDescriptor;
        }

        return lineCount > limits.Warning ? warningDescriptor : null;
    }

    public static Int32 GetExceededLimit(DiagnosticDescriptor descriptor, LineLimits limits)
    {
        return descriptor.DefaultSeverity == DiagnosticSeverity.Error ? limits.Error : limits.Warning;
    }

    public static Location GetIdentifierLocation(SyntaxNode declaration)
    {
        return declaration switch
        {
            BaseTypeDeclarationSyntax type => type.Identifier.GetLocation(),
            DelegateDeclarationSyntax declaredDelegate => declaredDelegate.Identifier.GetLocation(),
            ConstructorDeclarationSyntax constructor => constructor.Identifier.GetLocation(),
            DestructorDeclarationSyntax destructor => destructor.Identifier.GetLocation(),
            MethodDeclarationSyntax method => method.Identifier.GetLocation(),
            OperatorDeclarationSyntax declaredOperator => declaredOperator.OperatorToken.GetLocation(),
            ConversionOperatorDeclarationSyntax conversion => conversion.Type.GetLocation(),
            PropertyDeclarationSyntax property => property.Identifier.GetLocation(),
            EventDeclarationSyntax declaredEvent => declaredEvent.Identifier.GetLocation(),
            BaseFieldDeclarationSyntax field => field.Declaration.Variables.First().Identifier.GetLocation(),
            IndexerDeclarationSyntax indexer => indexer.ThisKeyword.GetLocation(),
            LocalFunctionStatementSyntax localFunction => localFunction.Identifier.GetLocation(),
            AccessorDeclarationSyntax accessor => accessor.Keyword.GetLocation(),
            _ => declaration.GetLocation(),
        };
    }

    public static string GetDeclarationName(SyntaxNode declaration)
    {
        return declaration switch
        {
            MethodDeclarationSyntax method => method.Identifier.ValueText,
            ConstructorDeclarationSyntax constructor => constructor.Identifier.ValueText,
            DestructorDeclarationSyntax destructor => destructor.Identifier.ValueText,
            OperatorDeclarationSyntax declaredOperator => $"operator {declaredOperator.OperatorToken.ValueText}",
            ConversionOperatorDeclarationSyntax conversion => $"operator {conversion.Type}",
            AccessorDeclarationSyntax accessor => accessor.Keyword.ValueText,
            LocalFunctionStatementSyntax localFunction => localFunction.Identifier.ValueText,
            BaseTypeDeclarationSyntax type => type.Identifier.ValueText,
            DelegateDeclarationSyntax declaredDelegate => declaredDelegate.Identifier.ValueText,
            PropertyDeclarationSyntax property => property.Identifier.ValueText,
            EventDeclarationSyntax declaredEvent => declaredEvent.Identifier.ValueText,
            BaseFieldDeclarationSyntax field => field.Declaration.Variables.First().Identifier.ValueText,
            IndexerDeclarationSyntax => "this[]",
            _ => declaration.Kind().ToString(),
        };
    }
}

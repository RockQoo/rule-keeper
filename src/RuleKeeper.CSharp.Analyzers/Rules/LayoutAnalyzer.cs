using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS009 줄 끝 주석, RKCS010 연속 빈 줄, RKCS012 줄 길이.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class LayoutAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(
            RuleDefinitions.s_trailingComment,
            RuleDefinitions.s_consecutiveBlankLines,
            RuleDefinitions.s_lineLength);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxTreeAction(AnalyzeTree);
    }

    private static void AnalyzeTree(SyntaxTreeAnalysisContext context)
    {
        var text = context.Tree.GetText(context.CancellationToken);
        AnalyzeTrailingComments(context, text);
        AnalyzeBlankLines(context, text);
        AnalyzeLineLengths(context, text);
    }

    private static void AnalyzeTrailingComments(SyntaxTreeAnalysisContext context, SourceText text)
    {
        var root = context.Tree.GetRoot(context.CancellationToken);
        foreach (var trivia in root.DescendantTrivia(descendIntoTrivia: true))
        {
            if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) || IsDirectiveComment(trivia))
            {
                continue;
            }

            var line = text.Lines.GetLineFromPosition(trivia.SpanStart);
            var prefixSpan = TextSpan.FromBounds(line.Start, trivia.SpanStart);
            if (string.IsNullOrWhiteSpace(text.ToString(prefixSpan)))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                RuleDefinitions.s_trailingComment,
                Location.Create(context.Tree, trivia.Span)));
        }
    }

    // "#endif // DEBUG", "#pragma warning disable RKCS005 // 이유": 지시문 줄의 주석은 위로 옮기면 뜻을 잃는다.
    private static bool IsDirectiveComment(SyntaxTrivia trivia)
    {
        return trivia.Token.Parent?.FirstAncestorOrSelf<DirectiveTriviaSyntax>(ascendOutOfTrivia: false) is not null;
    }

    private static void AnalyzeBlankLines(SyntaxTreeAnalysisContext context, SourceText text)
    {
        var literalSpans = GetMultiLineLiteralSpans(context);
        var isPreviousLineBlank = false;
        foreach (var line in text.Lines)
        {
            if (SyntaxFactsEx.IsAfterFinalLineBreak(text, line))
            {
                break;
            }

            var isBlank = string.IsNullOrWhiteSpace(line.ToString()) && !IsInsideAny(literalSpans, line.Span);
            if (isBlank && isPreviousLineBlank)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    RuleDefinitions.s_consecutiveBlankLines,
                    Location.Create(context.Tree, line.Span)));
            }

            isPreviousLineBlank = isBlank;
        }
    }

    // 여러 줄 문자열 안의 빈 줄은 내용이지 배치가 아니다.
    private static ImmutableArray<TextSpan> GetMultiLineLiteralSpans(SyntaxTreeAnalysisContext context)
    {
        var root = context.Tree.GetRoot(context.CancellationToken);
        return root.DescendantTokens()
            .Where(token => token.Kind() is SyntaxKind.StringLiteralToken
                or SyntaxKind.MultiLineRawStringLiteralToken
                or SyntaxKind.InterpolatedStringTextToken)
            .Select(token => token.Span)
            .ToImmutableArray();
    }

    private static bool IsInsideAny(ImmutableArray<TextSpan> spans, TextSpan lineSpan)
    {
        return spans.Any(span => span.Start <= lineSpan.Start && lineSpan.End <= span.End);
    }

    private static void AnalyzeLineLengths(SyntaxTreeAnalysisContext context, SourceText text)
    {
        var maximumLength = AnalyzerOptionsReader.GetInt(
            context.Options,
            context.Tree,
            RuleOptions.MaxLineLength,
            RuleOptions.DefaultMaxLineLength);
        if (maximumLength < 1)
        {
            maximumLength = RuleOptions.DefaultMaxLineLength;
        }

        foreach (var line in text.Lines)
        {
            if (line.Span.Length <= maximumLength)
            {
                continue;
            }

            var excessSpan = TextSpan.FromBounds(line.Start + maximumLength, line.End);
            context.ReportDiagnostic(Diagnostic.Create(
                RuleDefinitions.s_lineLength,
                Location.Create(context.Tree, excessSpan),
                line.Span.Length,
                maximumLength));
        }
    }
}

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS015: 소스 파일 길이. 기본 500줄 초과 warning, 1000줄 초과 error.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class FileLengthAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_fileLengthWarning, RuleDefinitions.s_fileLengthError);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(startContext =>
        {
            var compilationOptions = startContext.Compilation.Options;
            startContext.RegisterSyntaxTreeAction(treeContext => AnalyzeTree(treeContext, compilationOptions));
        });
    }

    private static void AnalyzeTree(SyntaxTreeAnalysisContext context, CompilationOptions compilationOptions)
    {
        var text = context.Tree.GetText(context.CancellationToken);
        var lineCount = SyntaxFactsEx.CountFileLines(text);
        var limits = AnalyzerOptionsReader.GetLimits(context.Options, context.Tree, RuleOptions.s_fileLines);
        var descriptor = SyntaxFactsEx.SelectLengthDescriptor(
            lineCount,
            limits,
            RuleDefinitions.s_fileLengthWarning,
            RuleDefinitions.s_fileLengthError);
        if (descriptor is null)
        {
            return;
        }

        var location = Location.Create(context.Tree, text.Lines[0].Span);
        context.ReportDiagnostic(RuleSeverityPolicy.Create(
            descriptor,
            location,
            context.Options,
            compilationOptions,
            context.CancellationToken,
            lineCount,
            SyntaxFactsEx.GetExceededLimit(descriptor, limits)));
    }
}

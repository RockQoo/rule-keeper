using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using RuleKeeper.CSharp.Analyzers.Infrastructure;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS900: 설정 값이 잘못됐다. 설정은 .editorconfig 구역마다 다를 수 있으므로 같은 문제는 컴파일 하나에 한 번,
// 그 값이 적용되는 첫 소스 파일(경로 순)에 보고한다.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class OptionValidationAnalyzer : DiagnosticAnalyzer
{
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_invalidOption);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(StartCompilation);
    }

    private static void StartCompilation(CompilationStartAnalysisContext context)
    {
        var problems = new ConcurrentDictionary<string, FoundProblem>(StringComparer.Ordinal);
        context.RegisterSyntaxTreeAction(treeContext => CollectProblems(treeContext, problems));
        context.RegisterCompilationEndAction(endContext => ReportProblems(endContext, problems));
    }

    private static void CollectProblems(
        SyntaxTreeAnalysisContext context,
        ConcurrentDictionary<string, FoundProblem> problems)
    {
        foreach (var problem in OptionValidator.FindProblems(context.Options, context.Tree))
        {
            var found = new FoundProblem(problem, context.Tree);
            problems.AddOrUpdate(
                problem.Key,
                found,
                (key, existing) => IsEarlier(found.Tree, existing.Tree) ? found : existing);
        }
    }

    private static bool IsEarlier(SyntaxTree candidate, SyntaxTree existing)
    {
        return string.CompareOrdinal(candidate.FilePath, existing.FilePath) < 0;
    }

    private static void ReportProblems(
        CompilationAnalysisContext context,
        ConcurrentDictionary<string, FoundProblem> problems)
    {
        foreach (var found in problems.Values.OrderBy(item => item.Problem.Key, StringComparer.Ordinal))
        {
            var firstLine = found.Tree.GetText(context.CancellationToken).Lines[0].Span;
            context.ReportDiagnostic(Diagnostic.Create(
                RuleDefinitions.s_invalidOption,
                Location.Create(found.Tree, firstLine),
                RuleOptions.Prefix + found.Problem.Name,
                found.Problem.Value,
                found.Problem.Requirement,
                found.Problem.Effective));
        }
    }

    private sealed class FoundProblem
    {
        public FoundProblem(OptionProblem problem, SyntaxTree tree)
        {
            Problem = problem;
            Tree = tree;
        }

        public OptionProblem Problem { get; }

        public SyntaxTree Tree { get; }
    }
}

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace RuleKeeper.CSharp.Analyzers.Rules;

// RKCS016: 코드 안에서 rule-keeper가 보는 규칙을 끌 때는 이유를 적는다.
// - #pragma warning disable <ID>: 바로 위 줄의 // 주석이 이유다(줄 끝 주석은 RKCS009가 막으므로 이유로 보지 않는다).
// - [SuppressMessage(..., "<ID>...", Justification = "이유")], [assembly: SuppressMessage(...)]: Justification이 이유다.
//   [UnconditionalSuppressMessage]와 별칭(using SM = ...SuppressMessageAttribute)도 같은 끄기라 특성 형식으로 알아본다.
// 비활성 조건부 구역(#if) 안의 #pragma는 아무것도 끄지 않으므로 보지 않는다.
// 이유가 있으면 RKCS901(info)로 기록해 rule-keeper가 사람에게 알리는 목록으로 옮긴다.
// 대상 규칙은 RKCS로 시작하는 규칙과 rule-keeper가 빌드 속성 RuleKeeperRuleIds로 알려 준 규칙이다.
// 관계없는 컴파일러 경고(CS0618 등)를 끈 곳은 보지 않는다.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SuppressionAnalyzer : DiagnosticAnalyzer
{
    public const string RuleIdsProperty = "ruleIds";
    public const string ReasonProperty = "reason";
    public const string FormProperty = "form";
    public const string PragmaForm = "#pragma warning disable";
    public const string AttributeForm = "[SuppressMessage]";
    public const string AssemblyAttributeForm = "[assembly: SuppressMessage]";
    public const string UnconditionalAttributeForm = "[UnconditionalSuppressMessage]";
    public const string UnconditionalAssemblyAttributeForm = "[assembly: UnconditionalSuppressMessage]";
    public const string AllRules = "*";

    private const string RuleIdsBuildProperty = "build_property.RuleKeeperRuleIds";
    private const string OwnRulePrefix = "RKCS";
    private const string AttributeTypeName = "System.Diagnostics.CodeAnalysis.SuppressMessageAttribute";
    private const string UnconditionalAttributeTypeName =
        "System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessageAttribute";
    private const string JustificationName = "Justification";
    private const string CheckIdName = "checkId";
    private const string PendingJustification = "<Pending>";
    private const Int32 CheckIdPosition = 1;

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(RuleDefinitions.s_suppressionWithoutReason, RuleDefinitions.s_suppressionRecord);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(startContext =>
        {
            var ruleIds = ReadRuleIds(startContext.Options);
            startContext.RegisterSyntaxTreeAction(treeContext => AnalyzePragmas(treeContext, ruleIds));
            startContext.RegisterSyntaxNodeAction(
                nodeContext => AnalyzeAttribute(nodeContext, ruleIds),
                SyntaxKind.Attribute);
        });
    }

    private static ImmutableHashSet<string> ReadRuleIds(AnalyzerOptions options)
    {
        var globalOptions = options.AnalyzerConfigOptionsProvider.GlobalOptions;
        if (!globalOptions.TryGetValue(RuleIdsBuildProperty, out var value))
        {
            return ImmutableHashSet<string>.Empty;
        }

        return ImmutableHashSet.CreateRange(
            StringComparer.OrdinalIgnoreCase,
            value.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(item => item.Trim()));
    }

    private static bool IsChecked(string ruleId, ImmutableHashSet<string> ruleIds)
    {
        return ruleId == AllRules ||
            ruleId.StartsWith(OwnRulePrefix, StringComparison.OrdinalIgnoreCase) ||
            ruleIds.Contains(ruleId);
    }

    private static void AnalyzePragmas(SyntaxTreeAnalysisContext context, ImmutableHashSet<string> ruleIds)
    {
        var root = context.Tree.GetRoot(context.CancellationToken);
        var text = context.Tree.GetText(context.CancellationToken);
        var pragmas = root.DescendantTrivia(descendIntoTrivia: true)
            .Where(trivia => trivia.IsKind(SyntaxKind.PragmaWarningDirectiveTrivia))
            .Select(trivia => (PragmaWarningDirectiveTriviaSyntax)trivia.GetStructure()!)
            .Where(pragma => pragma.IsActive && pragma.DisableOrRestoreKeyword.IsKind(SyntaxKind.DisableKeyword));
        foreach (var pragma in pragmas)
        {
            var checkedIds = GetPragmaIds(pragma).Where(id => IsChecked(id, ruleIds)).ToList();
            if (checkedIds.Count == 0)
            {
                continue;
            }

            var reason = ReadCommentAbove(root, text, pragma.SpanStart);
            Report(context.ReportDiagnostic, pragma.GetLocation(), PragmaForm, checkedIds, reason);
        }
    }

    // 번호가 없으면(#pragma warning disable) 모든 경고를 끈다.
    private static IEnumerable<string> GetPragmaIds(PragmaWarningDirectiveTriviaSyntax pragma)
    {
        if (pragma.ErrorCodes.Count == 0)
        {
            return new[] { AllRules };
        }

        return pragma.ErrorCodes.Select(code => code.ToString().Trim());
    }

    // 지시문 바로 위 줄이 // 주석 한 줄이면 그 내용. 아니면 null이다.
    private static string? ReadCommentAbove(SyntaxNode root, SourceText text, Int32 position)
    {
        var lineNumber = text.Lines.GetLineFromPosition(position).LineNumber;
        if (lineNumber == 0)
        {
            return null;
        }

        var line = text.Lines[lineNumber - 1];
        var lineText = line.ToString();
        var indent = lineText.Length - lineText.TrimStart().Length;
        if (indent == lineText.Length)
        {
            return null;
        }

        var trivia = root.FindTrivia(line.Start + indent, findInsideTrivia: true);
        if (!trivia.IsKind(SyntaxKind.SingleLineCommentTrivia))
        {
            return null;
        }

        var comment = trivia.ToString().Substring("//".Length).Trim();
        return comment.Length == 0 ? null : comment;
    }

    private static void AnalyzeAttribute(SyntaxNodeAnalysisContext context, ImmutableHashSet<string> ruleIds)
    {
        var attribute = (AttributeSyntax)context.Node;
        var typeName = GetSuppressionTypeName(attribute, context);
        if (typeName is null)
        {
            return;
        }

        var checkId = FindArgument(attribute, CheckIdName, CheckIdPosition);
        var checkIdText = checkId is null ? null : ReadString(context.SemanticModel, checkId.Expression, context);
        var ruleId = checkIdText?.Split(':')[0].Trim();
        if (ruleId is null || ruleId.Length == 0 || !IsChecked(ruleId, ruleIds))
        {
            return;
        }

        var justification = FindArgument(attribute, JustificationName, position: null);
        var reason = justification is null
            ? null
            : ReadString(context.SemanticModel, justification.Expression, context)?.Trim();
        var isPlaceholder = reason is null || reason.Length == 0 || reason == PendingJustification;
        var form = GetAttributeForm(attribute, typeName);
        var location = attribute.GetLocation();
        Report(context.ReportDiagnostic, location, form, new[] { ruleId }, isPlaceholder ? null : reason);
    }

    private static string GetAttributeForm(AttributeSyntax attribute, string typeName)
    {
        var isAssembly = attribute.Parent is AttributeListSyntax { Target: { } target } &&
            target.Identifier.IsKind(SyntaxKind.AssemblyKeyword);
        var isUnconditional = typeName == UnconditionalAttributeTypeName;
        return (isAssembly, isUnconditional) switch
        {
            (true, true) => UnconditionalAssemblyAttributeForm,
            (true, false) => AssemblyAttributeForm,
            (false, true) => UnconditionalAttributeForm,
            (false, false) => AttributeForm,
        };
    }

    // 규칙을 끄는 특성이면 그 형식 이름, 아니면 null. 별칭으로 써도 이름이 아니라 형식으로 알아본다.
    private static string? GetSuppressionTypeName(AttributeSyntax attribute, SyntaxNodeAnalysisContext context)
    {
        var symbol = context.SemanticModel.GetSymbolInfo(attribute, context.CancellationToken).Symbol;
        var typeName = symbol?.ContainingType?.ToDisplayString();
        return typeName is AttributeTypeName or UnconditionalAttributeTypeName ? typeName : null;
    }

    // 이름 붙은 인수(checkId:, Justification =)나 position번째 생성자 인수.
    // 생성자 인수는 앞 인수에 이름(category:)을 붙여도 자리가 그대로라 자리 번호로 센다.
    private static AttributeArgumentSyntax? FindArgument(AttributeSyntax attribute, string name, Int32? position)
    {
        var arguments = attribute.ArgumentList?.Arguments ?? default;
        var named = arguments.FirstOrDefault(argument =>
            argument.NameEquals?.Name.Identifier.ValueText == name ||
            argument.NameColon?.Name.Identifier.ValueText == name);
        if (named is not null || position is null)
        {
            return named;
        }

        var constructorArguments = arguments.Where(argument => argument.NameEquals is null).ToList();
        if (constructorArguments.Count <= position.Value)
        {
            return null;
        }

        var argument = constructorArguments[position.Value];
        return argument.NameColon is null ? argument : null;
    }

    private static string? ReadString(
        SemanticModel model,
        ExpressionSyntax expression,
        SyntaxNodeAnalysisContext context)
    {
        var value = model.GetConstantValue(expression, context.CancellationToken);
        return value.HasValue ? value.Value as string : null;
    }

    private static void Report(
        Action<Diagnostic> report,
        Location location,
        string form,
        IReadOnlyList<string> ruleIds,
        string? reason)
    {
        var ruleText = string.Join(", ", ruleIds);
        if (reason is null)
        {
            var how = form == PragmaForm ? "바로 위 줄에 // 이유 주석" : "Justification = \"이유\"";
            report(Diagnostic.Create(RuleDefinitions.s_suppressionWithoutReason, location, form, ruleText, how));
            return;
        }

        var properties = ImmutableDictionary<string, string?>.Empty
            .Add(RuleIdsProperty, string.Join(",", ruleIds))
            .Add(ReasonProperty, reason)
            .Add(FormProperty, form);
        report(Diagnostic.Create(
            RuleDefinitions.s_suppressionRecord,
            location,
            properties,
            form,
            ruleText,
            reason));
    }
}

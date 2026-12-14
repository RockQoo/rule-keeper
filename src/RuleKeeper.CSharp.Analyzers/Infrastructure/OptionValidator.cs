using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace RuleKeeper.CSharp.Analyzers.Infrastructure;

// 분석기가 기본값으로 바꿔 쓰는 설정 값을 찾는다. 바꾸는 일은 AnalyzerOptionsReader가 하고 여기서는 설명만 한다.
// 빈 값은 "설정하지 않음"으로 본다.
internal static class OptionValidator
{
    private const string PositiveInteger = "양의 정수여야 한다";

    public static List<OptionProblem> FindProblems(AnalyzerOptions options, SyntaxTree tree)
    {
        var problems = new List<OptionProblem>();
        foreach (var limit in RuleOptions.s_limitOptions)
        {
            AddLimitProblems(problems, AnalyzerOptionsReader.ReadLimits(options, tree, limit), limit);
        }

        var lineLength = AnalyzerOptionsReader.GetValue(options, tree, RuleOptions.MaxLineLength);
        if (IsSet(lineLength) && !(AnalyzerOptionsReader.TryParseInt(lineLength) > 0))
        {
            var effective = Invariant($"{RuleOptions.MaxLineLength} = {RuleOptions.DefaultMaxLineLength}");
            problems.Add(new OptionProblem(RuleOptions.MaxLineLength, lineLength!, PositiveInteger, effective));
        }

        var analyzeTests = AnalyzerOptionsReader.GetValue(options, tree, RuleOptions.AnalyzeTestProjects);
        if (IsSet(analyzeTests) && !bool.TryParse(analyzeTests, out _))
        {
            var effective = $"{RuleOptions.AnalyzeTestProjects} = false";
            problems.Add(new OptionProblem(RuleOptions.AnalyzeTestProjects, analyzeTests!, "true나 false", effective));
        }

        return problems;
    }

    private static void AddLimitProblems(List<OptionProblem> problems, LimitReading reading, LimitOption limit)
    {
        var effective = Invariant(
            $"{limit.WarningName} = {reading.Effective.Warning}, {limit.ErrorName} = {reading.Effective.Error}");
        var problemCount = problems.Count;
        AddIfNotPositive(problems, limit.WarningName, reading.WarningText, reading.Warning, effective);
        AddIfNotPositive(problems, limit.ErrorName, reading.ErrorText, reading.Error, effective);
        var warning = reading.Warning ?? limit.Defaults.Warning;
        var error = reading.Error ?? limit.Defaults.Error;
        if (problems.Count > problemCount || error > warning)
        {
            return;
        }

        // 둘 다 양수지만 순서가 틀렸다. 직접 설정한 값을 짚는다.
        var problem = reading.Warning is not null
            ? new OptionProblem(
                limit.WarningName,
                reading.WarningText!,
                Invariant($"{limit.ErrorName}({error})보다 작아야 한다"),
                effective)
            : new OptionProblem(
                limit.ErrorName,
                reading.ErrorText!,
                Invariant($"{limit.WarningName}({warning})보다 커야 한다"),
                effective);
        problems.Add(problem);
    }

    private static void AddIfNotPositive(
        List<OptionProblem> problems,
        string name,
        string? text,
        Int32? value,
        string effective)
    {
        if (IsSet(text) && !(value > 0))
        {
            problems.Add(new OptionProblem(name, text!, PositiveInteger, effective));
        }
    }

    private static bool IsSet(string? value)
    {
        return !string.IsNullOrWhiteSpace(value);
    }

    private static string Invariant(FormattableString value)
    {
        return FormattableString.Invariant(value);
    }
}

internal sealed class OptionProblem
{
    public OptionProblem(string name, string value, string requirement, string effective)
    {
        Name = name;
        Value = value;
        Requirement = requirement;
        Effective = effective;
    }

    public string Name { get; }

    public string Value { get; }

    public string Requirement { get; }

    public string Effective { get; }

    // 여러 파일에서 찾은 같은 문제는 진단 하나다.
    public string Key => string.Join("\n", Name, Value, Requirement, Effective);
}

using RuleKeeper.Core.SourceText;
using RuleKeeper.Cpp.Compilation;

namespace RuleKeeper.Cpp.Text;

// 컴파일 없이 소스 글자만 보는 규칙: RKCPP009 줄 끝 주석, RKCPP010 연속 빈 줄, RKCPP012 줄 길이, RKCPP015 파일 길이,
// 헤더의 RKCPP017 #pragma once, RKCPP018 using namespace, RKCPP019 이유 없는 NOLINT.
internal static class TextRules
{
    public static void Check(
        FindingFactory factory,
        FindingCollector collector,
        SuppressionScanner suppressionScanner,
        string fullPath,
        string path)
    {
        if (!File.Exists(fullPath))
        {
            return;
        }

        var text = File.ReadAllText(fullPath);
        var tokens = CFamilyLexer.Tokenize(text);
        var settings = factory.Settings;
        var options = new LayoutOptions(settings.MaxLineLength, settings.CommentMarkers);
        foreach (var issue in LayoutScanner.Scan(text, tokens, options))
        {
            collector.Add(ToViolation(factory, issue, path, settings.MaxLineLength));
        }

        suppressionScanner.Scan(factory, collector, text, tokens, path);
        var lineCount = LayoutScanner.CountLines(text);
        var fileLocation = new Location(path, 1, 1);
        collector.Add(factory.CreateLength(CppRuleIds.FileLength, settings.FileLines, lineCount, fileLocation, "파일"));
        if (CheckPlanner.IsHeader(fullPath))
        {
            CheckHeader(factory, collector, text, tokens, path);
        }
    }

    private static Core.Checking.Violation? ToViolation(
        FindingFactory factory,
        LayoutIssue issue,
        string path,
        Int32 maxLength)
    {
        var (ruleId, message) = issue.Kind switch
        {
            LayoutIssueKind.TrailingComment => (CppRuleIds.TrailingComment, "코드 줄 끝에 주석을 달지 않는다"),
            LayoutIssueKind.ConsecutiveBlankLine => (CppRuleIds.ConsecutiveBlankLines, "빈 줄이 두 줄 이상 이어진다"),
            _ => (CppRuleIds.LineLength, $"줄이 {issue.Length}자다({maxLength}자 초과)"),
        };
        return factory.Create(ruleId, path, issue.Line, issue.Column, message);
    }

    private static void CheckHeader(
        FindingFactory factory,
        FindingCollector collector,
        string text,
        IReadOnlyList<SourceToken> tokens,
        string path)
    {
        var codeTokens = tokens.Where(token => !token.IsComment).ToList();
        var hasPragmaOnce = false;
        for (var index = 0; index + 2 < codeTokens.Count; index++)
        {
            var words = (
                codeTokens[index].GetText(text),
                codeTokens[index + 1].GetText(text),
                codeTokens[index + 2].GetText(text));
            hasPragmaOnce |= codeTokens[index].IsInDirective && words is ("#", "pragma", "once");
            if (!codeTokens[index].IsInDirective && words.Item1 == "using" && words.Item2 == "namespace")
            {
                var name = ReadName(text, codeTokens, index + 2);
                ReportUsingNamespace(factory, collector, path, codeTokens[index], name);
            }
        }

        if (!hasPragmaOnce)
        {
            collector.Add(factory.Create(CppRuleIds.PragmaOnce, path, 1, 1, "헤더에 #pragma once가 없다"));
        }
    }

    // "using namespace A::B;"의 A::B. 세미콜론 앞까지 이어 붙인다.
    private static string ReadName(string text, IReadOnlyList<SourceToken> codeTokens, Int32 start)
    {
        var words = codeTokens.Skip(start).Select(token => token.GetText(text));
        return string.Concat(words.TakeWhile(word => word != ";"));
    }

    private static void ReportUsingNamespace(
        FindingFactory factory,
        FindingCollector collector,
        string path,
        SourceToken token,
        string name)
    {
        var message = $"헤더에서 using namespace {name}를 쓰지 않는다(include한 모든 파일로 퍼진다)";
        collector.Add(factory.Create(CppRuleIds.UsingNamespaceInHeader, path, token.Line, token.Column, message));
    }
}

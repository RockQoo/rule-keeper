namespace RuleKeeper.Core.SourceText;

public enum LayoutIssueKind
{
    TrailingComment,
    ConsecutiveBlankLine,
    LongLine,
}

public sealed record LayoutIssue(LayoutIssueKind Kind, Int32 Line, Int32 Column, Int32 Length);

// CommentMarkers: 줄 끝에 있어도 되는 도구 표시 주석('//' 뒤 공백을 뺀 앞부분, 예: "NOLINT").
public sealed record LayoutOptions(Int32 MaxLineLength, IReadOnlyList<string> CommentMarkers);

// 언어와 상관없는 배치 규칙: 줄 끝 주석, 연속된 빈 줄, 줄 길이. 토큰은 CFamilyLexer가 만든 것을 받는다.
public static class LayoutScanner
{
    public static IReadOnlyList<LayoutIssue> Scan(string text, IReadOnlyList<SourceToken> tokens, LayoutOptions options)
    {
        var issues = new List<LayoutIssue>();
        issues.AddRange(FindTrailingComments(text, tokens, options.CommentMarkers));
        issues.AddRange(FindBlankLines(text, tokens));
        issues.AddRange(FindLongLines(text, options.MaxLineLength));
        return issues;
    }

    // 마지막 줄바꿈 뒤의 빈 줄은 세지 않는다.
    public static Int32 CountLines(string text)
    {
        var lineCount = SplitLines(text).Count;
        return text.EndsWith('\n') ? lineCount - 1 : lineCount;
    }

    public static IReadOnlyList<string> SplitLines(string text)
    {
        return [.. text.Split('\n').Select(line => line.TrimEnd('\r'))];
    }

    // 지시문 줄의 주석("#endif // X")은 위로 옮기면 뜻을 잃으므로 대상이 아니다.
    private static IEnumerable<LayoutIssue> FindTrailingComments(
        string text,
        IReadOnlyList<SourceToken> tokens,
        IReadOnlyList<string> markers)
    {
        var firstCodeEnds = tokens
            .Where(token => !token.IsComment)
            .GroupBy(token => token.EndLine)
            .ToDictionary(lineTokens => lineTokens.Key, lineTokens => lineTokens.Min(token => token.End));
        foreach (var token in tokens)
        {
            var isCandidate = token.Kind == SourceTokenKind.LineComment && !token.IsInDirective;
            if (!isCandidate || !HasCodeBefore(token, firstCodeEnds) || IsMarker(text, token, markers))
            {
                continue;
            }

            yield return new LayoutIssue(
                LayoutIssueKind.TrailingComment, token.Line, token.Column, token.End - token.Start);
        }
    }

    // 같은 줄에서 주석 앞에 끝나는 코드 토큰이 있으면 줄 끝 주석이다.
    private static bool HasCodeBefore(SourceToken comment, Dictionary<Int32, Int32> firstCodeEnds)
    {
        return firstCodeEnds.TryGetValue(comment.Line, out var firstEnd) && firstEnd <= comment.Start;
    }

    private static bool IsMarker(string text, SourceToken comment, IReadOnlyList<string> markers)
    {
        var body = text[(comment.Start + "//".Length)..comment.End].TrimStart('/', ' ', '\t');
        return markers.Any(marker => body.StartsWith(marker, StringComparison.Ordinal));
    }

    // 여러 줄 문자열·주석 안의 빈 줄은 내용이지 배치가 아니다.
    private static IEnumerable<LayoutIssue> FindBlankLines(string text, IReadOnlyList<SourceToken> tokens)
    {
        var insideLines = tokens
            .Where(token => token.EndLine > token.Line)
            .SelectMany(token => Enumerable.Range(token.Line + 1, token.EndLine - token.Line))
            .ToHashSet();
        var lines = SplitLines(text);
        var lineCount = CountLines(text);
        var isPreviousBlank = false;
        for (var index = 0; index < lineCount; index++)
        {
            var lineNumber = index + 1;
            var isBlank = string.IsNullOrWhiteSpace(lines[index]) && !insideLines.Contains(lineNumber);
            if (isBlank && isPreviousBlank)
            {
                yield return new LayoutIssue(LayoutIssueKind.ConsecutiveBlankLine, lineNumber, 1, 0);
            }

            isPreviousBlank = isBlank;
        }
    }

    private static IEnumerable<LayoutIssue> FindLongLines(string text, Int32 maxLineLength)
    {
        var lines = SplitLines(text);
        for (var index = 0; index < lines.Count; index++)
        {
            if (lines[index].Length > maxLineLength)
            {
                yield return new LayoutIssue(
                    LayoutIssueKind.LongLine, index + 1, maxLineLength + 1, lines[index].Length);
            }
        }
    }
}

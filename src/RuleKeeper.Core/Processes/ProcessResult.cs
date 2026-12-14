namespace RuleKeeper.Core.Processes;

public sealed record ProcessResult(Int32 ExitCode, string Output, string Error, bool IsTimedOut, bool IsStarted)
{
    // 실패를 사람이 읽을 한 줄로 줄인다. 스택 추적 줄은 뺀다.
    public string Summarize(Int32 maxLines)
    {
        var lines = (Error + "\n" + Output)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !line.StartsWith("at ", StringComparison.Ordinal))
            .ToList();
        var errorLines = lines.Where(line => line.Contains("error", StringComparison.OrdinalIgnoreCase)).ToList();
        var chosenLines = errorLines.Count > 0 ? errorLines : lines.TakeLast(maxLines).ToList();
        return string.Join(" | ", chosenLines.Take(maxLines));
    }
}

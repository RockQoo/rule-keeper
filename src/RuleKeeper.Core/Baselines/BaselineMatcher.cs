using RuleKeeper.Core.Checking;

namespace RuleKeeper.Core.Baselines;

public static class BaselineMatcher
{
    // 위반마다 baseline에 없는 새 위반인지 돌려준다. 같은 지문 안에서는 앞 줄부터 기존 위반으로 센다.
    public static IReadOnlyList<bool> FindNew(
        IReadOnlyList<Violation> violations,
        BaselineFile? baseline,
        SourceLineReader reader)
    {
        var newMarks = new bool[violations.Count];
        Array.Fill(newMarks, true);
        if (baseline is null)
        {
            return newMarks;
        }

        var remainingCounts = baseline.Entries
            .GroupBy(entry => entry.Fingerprint, StringComparer.Ordinal)
            .ToDictionary(
                entries => entries.Key,
                entries => entries.Sum(entry => entry.Count),
                StringComparer.Ordinal);
        foreach (var index in OrderByLocation(violations))
        {
            var fingerprint = Compute(violations[index], reader);
            if (remainingCounts.TryGetValue(fingerprint, out var count) && count > 0)
            {
                remainingCounts[fingerprint] = count - 1;
                newMarks[index] = false;
            }
        }

        return newMarks;
    }

    private static IEnumerable<Int32> OrderByLocation(IReadOnlyList<Violation> violations)
    {
        return Enumerable.Range(0, violations.Count)
            .OrderBy(index => violations[index].Path, StringComparer.Ordinal)
            .ThenBy(index => violations[index].Line)
            .ThenBy(index => violations[index].Column);
    }

    public static BaselineFile Create(IReadOnlyList<Violation> violations, SourceLineReader reader)
    {
        var entries = violations
            .Select(violation => (Violation: violation, Text: Text(violation, reader)))
            .GroupBy(item => Fingerprint.Compute(item.Violation.RuleId, item.Violation.Path, item.Text))
            .Select(items => new BaselineEntry(
                items.Key,
                items.First().Violation.RuleId,
                items.First().Violation.Path,
                items.First().Text,
                items.Count()))
            .OrderBy(entry => entry.Path, StringComparer.Ordinal)
            .ThenBy(entry => entry.RuleId, StringComparer.Ordinal)
            .ThenBy(entry => entry.Fingerprint, StringComparer.Ordinal)
            .ToList();
        return new BaselineFile { Entries = entries };
    }

    public static string Compute(Violation violation, SourceLineReader reader)
    {
        return Fingerprint.Compute(violation.RuleId, violation.Path, Text(violation, reader));
    }

    private static string Text(Violation violation, SourceLineReader reader)
    {
        return Fingerprint.NormalizeLine(reader.GetLine(violation.Path, violation.Line));
    }
}

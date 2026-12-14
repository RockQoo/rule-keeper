using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Hooks;

// 이유를 적고 새로 끈 곳 가운데 사람에게 아직 알리지 않은 것을 고른다. 이미 알린 것은 훅 상태의 열쇠로 기억한다.
// 열쇠(파일·모양·규칙·이유)마다 이미 알린 개수를 세어, 지금 그보다 많으면 늘어난 만큼만 알린다.
// 줄만 밀린 끈 곳은 다시 알리지 않고, 같은 규칙·같은 이유로 하나 더 끈 곳은 알린다.
// 어느 것이 늘어난 것인지는 앞뒤 줄이 같은 것부터 이미 알린 것으로 짝지어 고르고, 남은 것은 앞쪽부터 짝짓는다.
internal static class SuppressionNotices
{
    // 앞뒤 줄 지문을 만들 때 쓰는 이름. 위반 지문과 섞이지 않게 따로 둔다.
    private const string NeighborsRuleId = "SUPPRESSION-NEIGHBORS";

    // 알리지 않은 끈 곳과, 훅 상태에 새로 남길 열쇠 목록을 돌려준다.
    public static (List<ReportedSuppression> Unnotified, List<string> Keys) FindUnnotified(
        IEnumerable<ReportedSuppression> suppressions,
        string repoRoot,
        IReadOnlyList<string> notifiedKeys)
    {
        var reader = new SourceLineReader(repoRoot);
        var entries = suppressions
            .Select(suppression => new NoticeEntry(suppression, GetNoticeKey(suppression, reader)))
            .ToList();
        var remainingCounts = CountBy(notifiedKeys, SuppressionKeyOf);
        var notifiedMarks = MatchSameNeighbors(entries, notifiedKeys, remainingCounts);
        var unnotifiedSuppressions = new List<ReportedSuppression>();
        for (var index = 0; index < entries.Count; index++)
        {
            var entry = entries[index];
            if (!notifiedMarks[index] && !TryTakeOne(remainingCounts, SuppressionKeyOf(entry.Key)))
            {
                unnotifiedSuppressions.Add(entry.Suppression);
            }
        }

        return (unnotifiedSuppressions, [.. entries.Select(entry => entry.Key)]);
    }

    // 앞뒤 줄까지 같은 것을 먼저 이미 알린 것으로 짝짓는다.
    private static bool[] MatchSameNeighbors(
        IReadOnlyList<NoticeEntry> entries,
        IReadOnlyList<string> notifiedKeys,
        Dictionary<string, Int32> remainingCounts)
    {
        var remainingExactCounts = CountBy(notifiedKeys, key => key);
        var notifiedMarks = new bool[entries.Count];
        for (var index = 0; index < entries.Count; index++)
        {
            var key = entries[index].Key;
            notifiedMarks[index] = TryTakeOne(remainingExactCounts, key) &&
                TryTakeOne(remainingCounts, SuppressionKeyOf(key));
        }

        return notifiedMarks;
    }

    private static Dictionary<string, Int32> CountBy(IEnumerable<string> keys, Func<string, string> select)
    {
        return keys
            .GroupBy(select, StringComparer.Ordinal)
            .ToDictionary(keys => keys.Key, keys => keys.Count(), StringComparer.Ordinal);
    }

    private static bool TryTakeOne(Dictionary<string, Int32> remainingCounts, string key)
    {
        if (!remainingCounts.TryGetValue(key, out var count) || count <= 0)
        {
            return false;
        }

        remainingCounts[key] = count - 1;
        return true;
    }

    // 훅 상태에 남기는 열쇠: 파일, 모양, 규칙, 이유(줄 번호는 넣지 않는다), 마지막 줄에 앞뒤 줄 지문.
    private static string GetNoticeKey(ReportedSuppression suppression, SourceLineReader reader)
    {
        var ruleIds = string.Join(',', suppression.RuleIds);
        var neighbors = string.Join(
            '\n',
            Fingerprint.NormalizeLine(reader.GetLine(suppression.Path, suppression.Line - 1)),
            Fingerprint.NormalizeLine(reader.GetLine(suppression.Path, suppression.Line + 1)));
        var context = Fingerprint.Compute(NeighborsRuleId, suppression.Path, neighbors);
        return string.Join('\n', suppression.Path, suppression.Form, ruleIds, suppression.Reason, context);
    }

    private static string SuppressionKeyOf(string noticeKey)
    {
        var lastBreak = noticeKey.LastIndexOf('\n');
        return lastBreak < 0 ? noticeKey : noticeKey[..lastBreak];
    }

    private sealed record NoticeEntry(ReportedSuppression Suppression, string Key);
}

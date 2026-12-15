using System.Text.RegularExpressions;
using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Hooks;

// 이유를 적고 새로 끈 곳 가운데 사람에게 아직 알리지 않은 것을 고른다. 이미 알린 것은 훅 상태의 열쇠로 기억한다.
// 열쇠(파일·모양·규칙·이유)가 같은 것끼리 이미 알린 것과 하나씩 짝짓고, 짝이 없는 것만 알린다.
// 줄만 밀린 끈 곳은 다시 알리지 않고, 같은 규칙·같은 이유로 하나 더 끈 곳은 알린다.
// 어느 것이 늘어난 것인지는 지문이 많이 같은 것부터 짝지어 고른다: 끈 줄과 앞뒤 줄 → 앞뒤 줄 → 끈 줄 → 열쇠만(앞쪽부터).
// 앞뒤 줄 지문은 끈 줄이 같은 모양(#pragma 등)이거나 끈 줄의 코드만 바뀐 경우를, 끈 줄 지문은 바로 위 줄에 붙여 끈 경우를 가른다.
internal static partial class SuppressionNotices
{
    // 지문을 만들 때 쓰는 이름. 위반 지문과 섞이지 않게 따로 둔다.
    private const string LineRuleId = "SUPPRESSION-LINE";
    private const string NeighborsRuleId = "SUPPRESSION-NEIGHBORS";

    // 짝짓는 차례. 앞 단계에서 짝지은 것은 뒤 단계에서 다시 쓰지 않는다.
    private static readonly Func<NoticeKey, string?>[] s_matchStages =
    [
        key => key.Line is null || key.Neighbors is null ? null : $"{key.Line} {key.Neighbors}",
        key => key.Neighbors,
        key => key.Line,
        key => string.Empty,
    ];

    // 알리지 않은 끈 곳과, 훅 상태에 새로 남길 열쇠 목록을 돌려준다.
    public static (List<ReportedSuppression> Unnotified, List<string> Keys) FindUnnotified(
        IEnumerable<ReportedSuppression> suppressions,
        string repoRoot,
        IReadOnlyList<string> notifiedKeys)
    {
        var reader = new SourceLineReader(repoRoot);
        var entries = suppressions
            .Select(suppression => (Suppression: suppression, Key: GetNoticeKey(suppression, reader)))
            .ToList();
        var notifiedMarks = MatchNotified(
            [.. entries.Select(entry => entry.Key)],
            [.. notifiedKeys.Select(NoticeKey.Parse)]);
        var unnotifiedSuppressions = entries
            .Where((entry, index) => !notifiedMarks[index])
            .Select(entry => entry.Suppression)
            .ToList();
        return (unnotifiedSuppressions, [.. entries.Select(entry => entry.Key.ToString())]);
    }

    // 지금 끈 곳마다 이미 알린 열쇠와 짝지어졌는지 돌려준다.
    private static bool[] MatchNotified(IReadOnlyList<NoticeKey> currentKeys, IReadOnlyList<NoticeKey> notifiedKeys)
    {
        var currentMarks = new bool[currentKeys.Count];
        var notifiedMarks = new bool[notifiedKeys.Count];
        foreach (var selectToken in s_matchStages)
        {
            var unmatchedIndexes = GroupUnmatched(notifiedKeys, notifiedMarks, selectToken);
            for (var current = 0; current < currentKeys.Count; current++)
            {
                var currentKey = currentKeys[current];
                if (currentMarks[current] ||
                    selectToken(currentKey) is not { } token ||
                    !unmatchedIndexes.TryGetValue((currentKey.Suppression, token), out var indexes) ||
                    !indexes.TryDequeue(out var notified))
                {
                    continue;
                }

                currentMarks[current] = true;
                notifiedMarks[notified] = true;
            }
        }

        return currentMarks;
    }

    // 아직 짝짓지 않은 열쇠의 자리를 열쇠와 이 단계의 지문으로 묶어 앞쪽부터 모은다. 지문이 없는 열쇠는 이 단계에서 짝짓지 않는다.
    private static Dictionary<(string Suppression, string Token), Queue<Int32>> GroupUnmatched(
        IReadOnlyList<NoticeKey> notifiedKeys,
        bool[] notifiedMarks,
        Func<NoticeKey, string?> selectToken)
    {
        var groups = new Dictionary<(string Suppression, string Token), Queue<Int32>>();
        for (var index = 0; index < notifiedKeys.Count; index++)
        {
            var key = notifiedKeys[index];
            if (notifiedMarks[index] || selectToken(key) is not { } token)
            {
                continue;
            }

            if (!groups.TryGetValue((key.Suppression, token), out var indexes))
            {
                indexes = new Queue<Int32>();
                groups.Add((key.Suppression, token), indexes);
            }

            indexes.Enqueue(index);
        }

        return groups;
    }

    private static NoticeKey GetNoticeKey(ReportedSuppression suppression, SourceLineReader reader)
    {
        var ruleIds = string.Join(',', suppression.RuleIds);
        var neighbors = string.Join(
            '\n',
            Fingerprint.NormalizeLine(reader.GetLine(suppression.Path, suppression.Line - 1)),
            Fingerprint.NormalizeLine(reader.GetLine(suppression.Path, suppression.Line + 1)));
        var line = Fingerprint.NormalizeLine(reader.GetLine(suppression.Path, suppression.Line));
        return new NoticeKey(
            string.Join('\n', suppression.Path, suppression.Form, ruleIds, suppression.Reason),
            Fingerprint.Compute(LineRuleId, suppression.Path, line),
            Fingerprint.Compute(NeighborsRuleId, suppression.Path, neighbors));
    }

    [GeneratedRegex("^(?:(?<line>[0-9a-f]{32}) )?(?<neighbors>[0-9a-f]{32})$")]
    private static partial Regex FingerprintsRegex();

    // 훅 상태에 남기는 열쇠: 파일, 모양, 규칙, 이유(줄 번호는 넣지 않는다), 마지막 줄에 "끈 줄 지문 앞뒤 줄 지문".
    // 이전 버전의 열쇠도 읽는다: 마지막 줄이 앞뒤 줄 지문뿐인 것, 지문 없이 네 부분뿐인 것.
    private sealed record NoticeKey(string Suppression, string? Line, string? Neighbors)
    {
        public static NoticeKey Parse(string text)
        {
            var lastBreak = text.LastIndexOf('\n');
            var match = lastBreak < 0 ? Match.Empty : FingerprintsRegex().Match(text[(lastBreak + 1)..]);
            if (!match.Success)
            {
                return new NoticeKey(text, null, null);
            }

            var line = match.Groups["line"];
            return new NoticeKey(text[..lastBreak], line.Success ? line.Value : null, match.Groups["neighbors"].Value);
        }

        public override string ToString()
        {
            return $"{Suppression}\n{Line} {Neighbors}";
        }
    }
}

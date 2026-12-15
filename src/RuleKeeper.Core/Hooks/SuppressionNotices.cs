using System.Text.RegularExpressions;
using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Hooks;

// 이유를 적고 새로 끈 곳 가운데 사람에게 아직 알리지 않은 것을 고른다. 이미 알린 것은 훅 상태의 열쇠로 기억한다.
// 열쇠(파일·모양·규칙·이유)가 같은 것끼리 이미 알린 것과 하나씩 짝짓고, 짝이 없는 것만 알린다.
// 줄만 밀린 끈 곳은 다시 알리지 않고, 같은 규칙·같은 이유로 하나 더 끈 곳은 알린다.
// 어느 것이 늘어난 것인지는 지문 세 개(끈 줄, 위 줄, 아래 줄) 가운데 같은 것이 많은 것부터 짝지어 고른다.
// 같은 수면 끈 줄 → 위 줄 → 아래 줄이 든 것부터 본다: 셋 → 끈 줄과 위 줄 → 끈 줄과 아래 줄 → 위 줄과 아래 줄
// → 끈 줄 → 위 줄 → 아래 줄 → 열쇠만(같은 단계에서는 앞쪽부터).
// 끈 줄만 바뀐 것은 앞뒤 줄 둘로, 앞뒤 줄 하나만 바뀐 것은 끈 줄과 남은 하나로 짝지어진다.
internal static partial class SuppressionNotices
{
    // 지문을 만들 때 쓰는 이름. 위반 지문과 섞이지 않게 따로 둔다.
    private const string LineRuleId = "SUPPRESSION-LINE";
    private const string AboveRuleId = "SUPPRESSION-ABOVE";
    private const string BelowRuleId = "SUPPRESSION-BELOW";

    // 짝짓는 차례. 앞 단계에서 짝지은 것은 뒤 단계에서 다시 쓰지 않는다.
    private static readonly Func<NoticeKey, string?>[] s_matchStages =
    [
        key => JoinTokens(key.Line, key.Above, key.Below),
        key => JoinTokens(key.Line, key.Above),
        key => JoinTokens(key.Line, key.Below),
        key => JoinTokens(key.Above, key.Below),
        key => key.Line,
        key => key.Above,
        key => key.Below,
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

    // 지문을 모두 가진 열쇠만 이 단계에서 짝짓는다.
    private static string? JoinTokens(params string?[] tokens)
    {
        return tokens.Any(token => token is null) ? null : string.Join(' ', tokens);
    }

    private static NoticeKey GetNoticeKey(ReportedSuppression suppression, SourceLineReader reader)
    {
        var ruleIds = string.Join(',', suppression.RuleIds);
        string ComputeLine(string ruleId, Int32 line)
        {
            return Fingerprint.Compute(
                ruleId,
                suppression.Path,
                Fingerprint.NormalizeLine(reader.GetLine(suppression.Path, line)));
        }

        return new NoticeKey(
            string.Join('\n', suppression.Path, suppression.Form, ruleIds, suppression.Reason),
            ComputeLine(LineRuleId, suppression.Line),
            ComputeLine(AboveRuleId, suppression.Line - 1),
            ComputeLine(BelowRuleId, suppression.Line + 1));
    }

    [GeneratedRegex("^(?<first>[0-9a-f]{32})(?: (?<second>[0-9a-f]{32}))?(?: (?<third>[0-9a-f]{32}))?$")]
    private static partial Regex FingerprintsRegex();

    // 훅 상태에 남기는 열쇠: 파일, 모양, 규칙, 이유(줄 번호는 넣지 않는다), 마지막 줄에 "끈 줄 지문 위 줄 지문 아래 줄 지문".
    // 이전 버전의 열쇠도 읽는다: 마지막 줄이 "끈 줄 지문 앞뒤 줄 지문"인 것(끈 줄 지문만 쓴다),
    // 앞뒤 줄 지문뿐인 것, 지문 없이 네 부분뿐인 것(지문을 쓰지 않는다).
    private sealed record NoticeKey(string Suppression, string? Line, string? Above, string? Below)
    {
        public static NoticeKey Parse(string text)
        {
            var lastBreak = text.LastIndexOf('\n');
            var match = lastBreak < 0 ? Match.Empty : FingerprintsRegex().Match(text[(lastBreak + 1)..]);
            if (!match.Success)
            {
                return new NoticeKey(text, null, null, null);
            }

            var suppression = text[..lastBreak];
            if (match.Groups["third"].Success)
            {
                return new NoticeKey(
                    suppression,
                    match.Groups["first"].Value,
                    match.Groups["second"].Value,
                    match.Groups["third"].Value);
            }

            var line = match.Groups["second"].Success ? match.Groups["first"].Value : null;
            return new NoticeKey(suppression, line, null, null);
        }

        public override string ToString()
        {
            return $"{Suppression}\n{Line} {Above} {Below}";
        }
    }
}

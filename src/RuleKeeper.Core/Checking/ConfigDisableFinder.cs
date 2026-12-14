using System.Text.Json;
using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Git;

namespace RuleKeeper.Core.Checking;

// 이번 작업에서 설정 파일로 규칙을 끄거나 낮춘 변경을 찾는다. 막지 않고 사람에게만 알린다.
// core는 rule-keeper.json의 공통 키(exclude, languages)와 baseline에 더한 기존 위반을 보고,
// 언어별 설정(.editorconfig, 언어 구역)은 검사기가 본다.
public static class ConfigDisableFinder
{
    private const string LanguagesKey = "languages";
    private const string ExcludeKey = "exclude";
    private const string EntriesKey = "entries";
    private const string FingerprintKey = "fingerprint";
    private const string CountKey = "count";
    private const string RuleIdKey = "ruleId";

    // 바뀐 파일 중 설정 파일(rule-keeper.json과 검사기가 읽는 설정 파일)의 작업 전·후 내용.
    public static async Task<IReadOnlyList<ConfigFileChange>> ReadChangesAsync(
        string repoRoot,
        string toolRoot,
        ChangeSet changes,
        IReadOnlyList<ILanguageChecker> checkers,
        CancellationToken token)
    {
        var patterns = checkers
            .SelectMany(checker => checker.InputFilePatterns)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var configChanges = new List<ConfigFileChange>();
        var oldCommit = changes.BaseCommit ?? changes.Head;
        foreach (var file in changes.OtherFiles.Where(file => IsConfigFile(file, patterns)))
        {
            var (isRead, oldText) = await ReadOldTextAsync(repoRoot, oldCommit, changes.GitPrefix + file, token);
            if (!isRead)
            {
                continue;
            }

            var newText = await File.ReadAllTextAsync(Path.Combine(repoRoot, file), token);
            if (oldText != newText)
            {
                configChanges.Add(new ConfigFileChange(file, oldText, newText, toolRoot));
            }
        }

        return configChanges;
    }

    // 작업 전 내용(새 파일이면 null). 읽지 못하면 비교할 수 없으므로 IsRead가 false다.
    // 원래 있던 줄을 새로 끈 것으로 알리지 않게 그 파일은 건너뛴다.
    private static async Task<(bool IsRead, string? Text)> ReadOldTextAsync(
        string repoRoot,
        string? oldCommit,
        string gitPath,
        CancellationToken token)
    {
        try
        {
            var text = oldCommit is null ? null : await GitClient.ShowFileAsync(repoRoot, oldCommit, gitPath, token);
            return (true, text);
        }
        catch (InvalidOperationException)
        {
            return (false, null);
        }
    }

    // git pathspec 모양("*.editorconfig", "*global.json")을 파일 이름 끝으로 맞춰 본다.
    private static bool IsConfigFile(string file, IReadOnlyList<string> patterns)
    {
        if (file is RuleKeeperConfig.FileName or BaselineFile.FileName)
        {
            return true;
        }

        var name = Path.GetFileName(file);
        return patterns.Any(pattern => name.EndsWith(pattern.TrimStart('*'), StringComparison.OrdinalIgnoreCase));
    }

    public static IReadOnlyList<string> Find(
        IReadOnlyList<ILanguageChecker> checkers,
        IReadOnlyList<ConfigFileChange> changes)
    {
        var disables = new List<string>();
        foreach (var change in changes)
        {
            if (change.Path == RuleKeeperConfig.FileName)
            {
                disables.AddRange(FindInConfig(checkers, change));
            }

            if (change.Path == BaselineFile.FileName)
            {
                disables.AddRange(FindInBaseline(change));
            }

            disables.AddRange(checkers.SelectMany(checker => checker.FindConfigDisables(change)));
        }

        return [.. disables.Distinct(StringComparer.Ordinal)];
    }

    private static IEnumerable<string> FindInConfig(IReadOnlyList<ILanguageChecker> checkers, ConfigFileChange change)
    {
        var oldRoot = ConfigFileChange.ReadJson(change.OldText);
        var newRoot = ConfigFileChange.ReadJson(change.NewText);
        var oldExcludes = ConfigFileChange.ReadStrings(oldRoot, ExcludeKey).ToHashSet(StringComparer.Ordinal);
        var addedExcludes = ConfigFileChange.ReadStrings(newRoot, ExcludeKey)
            .Where(item => !oldExcludes.Contains(item));
        foreach (var exclude in addedExcludes)
        {
            yield return $"{change.Path}: exclude에 '{exclude}'를 더했다(그 경로는 검사하지 않는다)";
        }

        var languages = checkers.Select(checker => checker.Language).ToList();
        var newLanguages = GetEnabledLanguages(newRoot, languages);
        foreach (var language in GetEnabledLanguages(oldRoot, languages).Where(item => !newLanguages.Contains(item)))
        {
            yield return $"{change.Path}: {language} 검사를 껐다";
        }
    }

    // baseline에 기존 위반(또는 끈 곳)을 더하면 그 위반은 막지 않고 끈 곳은 알리지 않는다.
    // 위반과 끈 곳은 나눠 센다. 끈 곳 지문 형식이 바뀌어 다시 만든 baseline을 위반이 늘어난 것처럼 알리지 않게 한다.
    private static IEnumerable<string> FindInBaseline(ConfigFileChange change)
    {
        var oldCounts = ReadBaselineCounts(change.OldText);
        var additions = ReadBaselineCounts(change.NewText)
            .Select(pair => (pair.Key.IsSuppression, Count: pair.Value - oldCounts.GetValueOrDefault(pair.Key)))
            .Where(item => item.Count > 0)
            .ToList();
        var violationCount = additions.Where(item => !item.IsSuppression).Sum(item => item.Count);
        var suppressionCount = additions.Where(item => item.IsSuppression).Sum(item => item.Count);
        var parts = new List<string>();
        if (violationCount > 0)
        {
            parts.Add($"기존 위반 {violationCount}건(그 위반은 막지 않는다)");
        }

        if (suppressionCount > 0)
        {
            parts.Add($"끈 곳 {suppressionCount}곳(그 끈 곳은 알리지 않는다)");
        }

        if (parts.Count > 0)
        {
            yield return $"{change.Path}: {string.Join(", ", parts)}을 더했다";
        }
    }

    // (지문, 끈 곳인지) → 개수.
    private static Dictionary<(string Fingerprint, bool IsSuppression), Int32> ReadBaselineCounts(string? text)
    {
        var counts = new Dictionary<(string Fingerprint, bool IsSuppression), Int32>();
        if (ConfigFileChange.ReadJsonProperty(text, EntriesKey) is not { ValueKind: JsonValueKind.Array } entries)
        {
            return counts;
        }

        foreach (var entry in entries.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object))
        {
            if (entry.TryGetProperty(FingerprintKey, out var fingerprint) &&
                fingerprint.ValueKind == JsonValueKind.String)
            {
                var hasCount = entry.TryGetProperty(CountKey, out var count) && count.TryGetInt32(out _);
                var key = (fingerprint.GetString()!, IsSuppressionEntry(entry));
                counts[key] = counts.GetValueOrDefault(key) + (hasCount ? count.GetInt32() : 1);
            }
        }

        return counts;
    }

    private static bool IsSuppressionEntry(JsonElement entry)
    {
        return entry.TryGetProperty(RuleIdKey, out var ruleId) && ruleId.ValueKind == JsonValueKind.String &&
            ruleId.GetString()!.StartsWith(Suppression.FingerprintRuleId, StringComparison.Ordinal);
    }

    // RuleKeeperConfig와 같은 뜻: languages가 있으면 그 목록, 없으면 구역이 있는 언어.
    private static HashSet<string> GetEnabledLanguages(JsonElement? root, IReadOnlyList<string> languages)
    {
        if (root is not { ValueKind: JsonValueKind.Object } value)
        {
            return [];
        }

        if (value.TryGetProperty(LanguagesKey, out _))
        {
            return [.. ConfigFileChange.ReadStrings(value, LanguagesKey)];
        }

        return [.. languages.Where(language => value.TryGetProperty(language, out _))];
    }
}

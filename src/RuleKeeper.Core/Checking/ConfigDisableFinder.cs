using System.Text.Json;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Git;

namespace RuleKeeper.Core.Checking;

// 이번 작업에서 설정 파일로 규칙을 끄거나 낮춘 변경을 찾는다. 막지 않고 사람에게만 알린다.
// core는 rule-keeper.json의 공통 키(exclude, languages)를 보고, 언어별 설정(.editorconfig, 언어 구역)은 검사기가 본다.
public static class ConfigDisableFinder
{
    private const string LanguagesKey = "languages";
    private const string ExcludeKey = "exclude";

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
            var oldText = oldCommit is null
                ? null
                : await GitClient.ShowFileAsync(repoRoot, oldCommit, changes.GitPrefix + file, token);
            var newText = await File.ReadAllTextAsync(Path.Combine(repoRoot, file), token);
            if (oldText != newText)
            {
                configChanges.Add(new ConfigFileChange(file, oldText, newText, toolRoot));
            }
        }

        return configChanges;
    }

    // git pathspec 모양("*.editorconfig", "*global.json")을 파일 이름 끝으로 맞춰 본다.
    private static bool IsConfigFile(string file, IReadOnlyList<string> patterns)
    {
        if (file == RuleKeeperConfig.FileName)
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

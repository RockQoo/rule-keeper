using System.Text.Json;
using RuleKeeper.Core.Checking;

namespace RuleKeeper.CSharp;

// dotnet format whitespace --verify-no-changes로 공백 서식이 .editorconfig와 다른 곳을 찾는다.
internal static class FormatChecker
{
    // dotnet format은 --verify-no-changes에서 고칠 곳을 찾으면 2로 끝난다. 그 밖의 0이 아닌 값은 도구 실패다.
    private const Int32 DifferencesExitCode = 2;
    private const Int32 SummaryLines = 3;

    public static async Task<(IReadOnlyList<Violation> Violations, string? Failure)> CheckAsync(
        string target,
        string repoRoot,
        IReadOnlyCollection<string>? changedFiles,
        DateTimeOffset deadline,
        CancellationToken token)
    {
        var reportFolder = Path.Combine(Path.GetTempPath(), "rule-keeper-format-" + Guid.NewGuid().ToString("N"));
        try
        {
            var arguments = BuildArguments(target, repoRoot, reportFolder, changedFiles);
            var result = await DotNet.RunAsync(arguments, Path.GetDirectoryName(target)!, deadline, token);
            if (result.IsTimedOut)
            {
                return ([], "dotnet format이 시간 상한을 넘겨 멈췄다");
            }

            if (result.ExitCode != 0 && result.ExitCode != DifferencesExitCode)
            {
                return ([], $"dotnet format이 실패했다(종료 코드 {result.ExitCode}): {result.Summarize(SummaryLines)}");
            }

            return (ReadReport(Path.Combine(reportFolder, "format-report.json"), repoRoot), null);
        }
        finally
        {
            TryDelete(reportFolder);
        }
    }

    private static List<string> BuildArguments(
        string target,
        string repoRoot,
        string reportFolder,
        IReadOnlyCollection<string>? changedFiles)
    {
        var arguments = new List<string>
        {
            "format", "whitespace", target, "--verify-no-changes", "--report", reportFolder, "--verbosity", "quiet",
        };
        if (changedFiles is not null)
        {
            arguments.Add("--include");
            arguments.AddRange(changedFiles.Select(file => Path.GetFullPath(Path.Combine(repoRoot, file))));
        }

        return arguments;
    }

    private static List<Violation> ReadReport(string reportPath, string repoRoot)
    {
        if (!File.Exists(reportPath))
        {
            return [];
        }

        using var document = JsonDocument.Parse(File.ReadAllText(reportPath));
        var violations = new List<Violation>();
        foreach (var file in document.RootElement.EnumerateArray())
        {
            var path = RepoPaths.ToRelative(repoRoot, file.GetProperty("FilePath").GetString());
            foreach (var change in file.GetProperty("FileChanges").EnumerateArray())
            {
                violations.Add(ToViolation(path, change));
            }
        }

        return violations;
    }

    private static Violation ToViolation(string path, JsonElement change)
    {
        var line = change.GetProperty("LineNumber").GetInt32();
        var column = change.GetProperty("CharNumber").GetInt32();
        var message = change.GetProperty("FormatDescription").GetString() ?? "공백 서식이 다르다";
        var ruleId = CSharpRuleSet.WhitespaceRuleId;
        return new Violation(ruleId, Severity.Warning, path, line, column, message, CSharpChecker.LanguageName)
        {
            FixHint = FixHints.Get(ruleId),
        };
    }

    private static void TryDelete(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (IOException)
        {
            // 임시 폴더는 남아도 된다.
        }
    }
}

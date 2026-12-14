using System.Text;
using RuleKeeper.Core.Checking;

namespace RuleKeeper.Core.Reporting;

// <대상>/.rule-keeper/report.json과 report.md를 쓴다. 폴더에는 git이 무시하도록 '*'만 든 .gitignore를 둔다.
public static class ReportWriter
{
    public const string JsonFileName = "report.json";
    public const string MarkdownFileName = "report.md";

    public static string GetFolder(string repoRoot)
    {
        return Path.Combine(repoRoot, ToolInfo.ReportFolder);
    }

    public static string EnsureFolder(string repoRoot)
    {
        var folder = GetFolder(repoRoot);
        Directory.CreateDirectory(folder);
        var ignoreFile = Path.Combine(folder, ".gitignore");
        if (!File.Exists(ignoreFile))
        {
            File.WriteAllText(ignoreFile, "*\n", new UTF8Encoding(false));
        }

        return folder;
    }

    public static string Write(CheckReport report)
    {
        var folder = EnsureFolder(report.RepoRoot);
        JsonFiles.Write(Path.Combine(folder, JsonFileName), report);
        var markdownPath = Path.Combine(folder, MarkdownFileName);
        File.WriteAllText(markdownPath, MarkdownReport.Render(report), new UTF8Encoding(false));
        return markdownPath;
    }
}

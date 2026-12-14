using System.Security.Cryptography;
using System.Text;
using RuleKeeper.Core.Baselines;
using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Git;

namespace RuleKeeper.Core.Hooks;

// 검사 결과를 바꿀 수 있는 것을 모두 묶은 지문: 도구 버전과 규칙 파일, HEAD, 설정, baseline, 바뀐 파일의 내용.
public static class StateFingerprint
{
    public static string Compute(string repoRoot, string toolRoot, ChangeSet changes)
    {
        var builder = new StringBuilder();
        builder.Append("tool=").AppendLine(ToolInfo.Version);
        builder.Append("head=").AppendLine(changes.Head ?? "none");
        AppendFile(builder, "config", Path.Combine(repoRoot, RuleKeeperConfig.FileName));
        AppendFile(builder, "baseline", BaselineFile.GetPath(repoRoot));
        var rulesFolder = Path.Combine(toolRoot, "rules");
        if (Directory.Exists(rulesFolder))
        {
            foreach (var file in Directory.EnumerateFiles(rulesFolder).Order(StringComparer.Ordinal))
            {
                AppendFile(builder, "rules", file);
            }
        }

        foreach (var file in changes.Files.Order(StringComparer.Ordinal))
        {
            AppendFile(builder, file, Path.Combine(repoRoot, file));
        }

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    private static void AppendFile(StringBuilder builder, string label, string path)
    {
        var hash = File.Exists(path) ? Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))) : "none";
        builder.Append(label).Append('|').Append(Path.GetFileName(path)).Append('|').AppendLine(hash);
    }
}

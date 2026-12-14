using System.Security;
using System.Text;

namespace RuleKeeper.CSharp;

// 검사 빌드에 CustomAfterMicrosoftCommonTargets로 넘길 파일을 만든다. 프로젝트가 원래 쓰던 값은 그 프로젝트에만
// 다시 가져오고, rule-keeper의 targets를 마지막에 가져온다. 대상 프로젝트 파일은 고치지 않는다.
internal static class CombinedTargets
{
    public static void Write(
        string path,
        IReadOnlyList<ProjectInfo> projects,
        IReadOnlyList<string> ruleIds,
        string ruleKeeperTargets)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<Project>");
        builder.Append("  <PropertyGroup><RuleKeeperRuleIds>")
            .Append(Escape(string.Join(';', ruleIds)))
            .AppendLine("</RuleKeeperRuleIds></PropertyGroup>");
        foreach (var project in projects)
        {
            AppendExistingImports(builder, project);
        }

        builder.Append("  <Import Project=\"").Append(Escape(ruleKeeperTargets)).AppendLine("\" />");
        builder.AppendLine("</Project>");
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
    }

    private static void AppendExistingImports(StringBuilder builder, ProjectInfo project)
    {
        foreach (var existing in project.ExistingAfterTargets)
        {
            var target = Escape(existing);
            var condition = $"'$(MSBuildProjectFullPath)' == '{Escape(project.Path)}' And Exists('{target}')";
            builder.Append("  <Import Project=\"").Append(target)
                .Append("\" Condition=\"").Append(condition).AppendLine("\" />");
        }
    }

    private static string Escape(string text)
    {
        return SecurityElement.Escape(text);
    }
}

using System.Security;
using System.Text;

namespace RuleKeeper.CSharp;

// 검사 빌드에 CustomAfterMicrosoftCommonTargets와 CustomBeforeMicrosoftCSharpTargets로 넘길 파일을 만든다.
// 프로젝트가 원래 쓰던 값은 그 프로젝트에만 다시 가져온다. 대상 프로젝트 파일은 고치지 않는다.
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
            .Append(Escape(string.Join(',', ruleIds)))
            .AppendLine("</RuleKeeperRuleIds></PropertyGroup>");
        foreach (var project in projects)
        {
            AppendExistingImports(builder, project, project.ExistingAfterTargets);
        }

        builder.Append("  <Import Project=\"").Append(Escape(ruleKeeperTargets)).AppendLine("\" />");
        builder.AppendLine("</Project>");
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
    }

    // 출력 폴더(OutDir, IntermediateOutputPath)를 쓰기 전에 읽히는 파일. 프로젝트가 출력 경로를 직접 정해도
    // (Godot SDK 등) 검사 빌드의 출력은 outputRoot 아래 bin·obj의 프로젝트·구성·TFM 폴더로 보낸다.
    // 그래야 대상의 출력 DLL과 중간 파일을 덮어쓰거나 지우지 않는다.
    public static void WriteBefore(string path, IReadOnlyList<ProjectInfo> projects, string outputRoot)
    {
        var builder = new StringBuilder();
        builder.AppendLine("<Project>");
        foreach (var project in projects)
        {
            AppendExistingImports(builder, project, project.ExistingBeforeTargets);
        }

        var output = GetUnitFolder(outputRoot, "bin");
        var intermediate = GetUnitFolder(outputRoot, "obj");
        builder.AppendLine("  <PropertyGroup>");
        builder.Append("    <OutputPath>").Append(output).AppendLine("</OutputPath>");
        builder.Append("    <OutDir>").Append(output).AppendLine("</OutDir>");
        builder.Append("    <IntermediateOutputPath>").Append(intermediate).AppendLine("</IntermediateOutputPath>");
        builder.AppendLine("  </PropertyGroup>");
        builder.AppendLine("</Project>");
        File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
    }

    private static string GetUnitFolder(string outputRoot, string kind)
    {
        var folder = Path.Combine(outputRoot, kind, "$(MSBuildProjectName)", "$(Configuration)", "$(TargetFramework)");
        return Escape(folder + Path.DirectorySeparatorChar);
    }

    private static void AppendExistingImports(
        StringBuilder builder,
        ProjectInfo project,
        IReadOnlyList<string> existingTargets)
    {
        foreach (var existing in existingTargets)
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

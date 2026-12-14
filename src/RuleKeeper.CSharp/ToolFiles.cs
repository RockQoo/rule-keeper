namespace RuleKeeper.CSharp;

// rule-keeper 실행 폴더 안의 C# 검사 파일.
internal sealed record ToolFiles(string AnalyzerPath, string GlobalConfigPath, string TargetsPath)
{
    public const string AnalyzerFileName = "RuleKeeper.CSharp.Analyzers.dll";

    public static ToolFiles From(string toolRoot)
    {
        return new ToolFiles(
            Path.Combine(toolRoot, "analyzers", AnalyzerFileName),
            Path.Combine(toolRoot, "rules", "csharp.globalconfig"),
            Path.Combine(toolRoot, "build", "RuleKeeper.CSharp.targets"));
    }

    public IEnumerable<string> FindMissing()
    {
        return new[] { AnalyzerPath, GlobalConfigPath, TargetsPath }.Where(path => !File.Exists(path));
    }
}

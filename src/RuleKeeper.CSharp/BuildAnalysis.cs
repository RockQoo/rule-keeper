using RuleKeeper.Core.Checking;

namespace RuleKeeper.CSharp;

// 검사 빌드 하나에서 모은 결과.
internal sealed class BuildAnalysis
{
    public List<Violation> Violations { get; } = [];

    public List<Suppression> Suppressions { get; } = [];

    public List<string> Failures { get; } = [];

    public List<string> Notices { get; } = [];

    public List<string> AnalyzedUnits { get; } = [];

    public List<string> MissingUnits { get; } = [];

    public Dictionary<string, string> CompileErrors { get; } = new(StringComparer.Ordinal);

    public bool IsCompleted => AnalyzedUnits.Count > 0 && MissingUnits.Count == 0 && Failures.Count == 0;
}

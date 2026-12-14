using System.Text.Json;

namespace RuleKeeper.Core.Checking;

public sealed record DoctorItem(string Name, bool IsOk, string Detail);

public sealed class DoctorRequest
{
    public required string ToolRoot { get; init; }

    public string? RepoRoot { get; init; }

    public JsonElement Section { get; init; }
}

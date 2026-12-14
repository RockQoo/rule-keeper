namespace RuleKeeper.Core.Checking;

public static class ChangeFilter
{
    public static bool HasExtension(string path, IReadOnlyCollection<string> extensions)
    {
        return extensions.Any(extension => path.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }
}

namespace RuleKeeper.Cli;

// 명령줄: rule-keeper <명령> [--repo <경로>] [--changed-only]
internal sealed record CommandLine(string Command, string? Repo, bool IsChangedOnly, string? Error)
{
    private const string RepoOption = "--repo";
    private const string ChangedOnlyOption = "--changed-only";

    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
        {
            return new CommandLine("help", null, false, null);
        }

        string? repo = null;
        var isChangedOnly = false;
        for (var index = 1; index < args.Count; index++)
        {
            if (args[index] == RepoOption && index + 1 < args.Count)
            {
                repo = args[++index];
            }
            else if (args[index] == ChangedOnlyOption)
            {
                isChangedOnly = true;
            }
            else
            {
                return new CommandLine(args[0], repo, isChangedOnly, $"모르는 인수: {args[index]}");
            }
        }

        return new CommandLine(args[0], repo, isChangedOnly, null);
    }
}

using RuleKeeper.Core.Processes;

namespace RuleKeeper.CSharp;

internal static class DotNet
{
    public const string Command = "dotnet";

    public static Task<ProcessResult> RunAsync(
        IEnumerable<string> arguments,
        string workingDirectory,
        DateTimeOffset deadline,
        CancellationToken token)
    {
        return ProcessRunner.RunAsync(Command, arguments, workingDirectory, deadline - DateTimeOffset.Now, token);
    }
}

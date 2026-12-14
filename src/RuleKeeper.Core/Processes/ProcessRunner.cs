using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace RuleKeeper.Core.Processes;

// 외부 명령(dotnet, git)을 돌린다. 시간을 넘기면 자식 프로세스까지 모두 끝낸다.
public static class ProcessRunner
{
    public static async Task<ProcessResult> RunAsync(
        string fileName,
        IEnumerable<string> arguments,
        string workingDirectory,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        if (timeout <= TimeSpan.Zero)
        {
            return new ProcessResult(-1, string.Empty, "시간 상한을 이미 넘겼다", IsTimedOut: true, IsStarted: false);
        }

        using var process = new Process { StartInfo = CreateStartInfo(fileName, arguments, workingDirectory) };
        try
        {
            process.Start();
        }
        catch (Win32Exception exception)
        {
            return new ProcessResult(-1, string.Empty, $"{fileName}을 실행하지 못했다: {exception.Message}", false, false);
        }

        return await WaitAsync(process, timeout, cancellationToken);
    }

    private static ProcessStartInfo CreateStartInfo(string fileName, IEnumerable<string> arguments, string directory)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment["DOTNET_NOLOGO"] = "1";
        startInfo.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        return startInfo;
    }

    private static async Task<ProcessResult> WaitAsync(Process process, TimeSpan timeout, CancellationToken token)
    {
        process.StandardInput.Close();
        var outputTask = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var errorTask = process.StandardError.ReadToEndAsync(CancellationToken.None);
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeoutSource.CancelAfter(timeout);
        var isTimedOut = false;
        try
        {
            await process.WaitForExitAsync(timeoutSource.Token);
        }
        catch (OperationCanceledException)
        {
            isTimedOut = true;
            Kill(process);
            await process.WaitForExitAsync(CancellationToken.None);
        }

        var output = await outputTask;
        var error = await errorTask;
        return new ProcessResult(isTimedOut ? -1 : process.ExitCode, output, error, isTimedOut, IsStarted: true);
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // 이미 끝난 프로세스다.
        }
    }
}

using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Git;
using RuleKeeper.Core.Hooks;
using RuleKeeper.Cpp;
using RuleKeeper.CSharp;

namespace RuleKeeper.Cli;

// rule-keeper 명령. 종료 코드: 0 통과, 1 위반, 2 실행하지 못함. hook은 언제나 0으로 끝나고 답을 JSON으로 쓴다.
public sealed class CliApplication
{
    private const string Usage = """
        rule-keeper - 코딩 컨벤션 검사기

        사용법:
          rule-keeper check [--repo <경로>] [--changed-only]   검사한다(0 통과, 1 위반, 2 실행하지 못함)
          rule-keeper baseline [--repo <경로>]                 지금 위반을 rule-keeper-baseline.json에 적는다
          rule-keeper hook                                     Claude Code Stop 훅(stdin JSON → stdout JSON)
          rule-keeper doctor [--repo <경로>]                   설치와 대상 설정을 확인한다
          rule-keeper version                                  버전
        """;

    // check·baseline이 같은 저장소의 다른 검사가 끝나기를 기다리는 시간.
    internal static readonly TimeSpan s_lockWait = TimeSpan.FromSeconds(RuleKeeperConfig.DefaultTimeoutSeconds);

    private readonly string _toolRoot;
    private readonly TextWriter _output;
    private readonly TextWriter _error;
    private readonly CheckEngine _engine;

    public CliApplication(string toolRoot, TextWriter output, TextWriter error)
        : this(toolRoot, output, error, CreateCheckers())
    {
    }

    public CliApplication(
        string toolRoot,
        TextWriter output,
        TextWriter error,
        IReadOnlyList<ILanguageChecker> checkers)
    {
        _toolRoot = toolRoot;
        _output = output;
        _error = error;
        _engine = new CheckEngine(checkers, toolRoot);
    }

    // 언어 검사기 목록. 새 언어는 여기에 하나를 더한다.
    public static IReadOnlyList<ILanguageChecker> CreateCheckers()
    {
        return [new CSharpChecker(), new CppChecker()];
    }

    public async Task<Int32> RunAsync(
        IReadOnlyList<string> args,
        TextReader input,
        Func<string, string?> getEnvironment,
        CancellationToken token)
    {
        var commandLine = CommandLine.Parse(args);
        if (commandLine.Error is not null)
        {
            await _error.WriteLineAsync(commandLine.Error + "\n\n" + Usage);
            return ExitCodes.Failed;
        }

        try
        {
            return await RunCommandAsync(commandLine, input, getEnvironment, token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await _error.WriteLineAsync($"rule-keeper: 실행하지 못했다: {exception.Message}");
            return ExitCodes.Failed;
        }
    }

    private async Task<Int32> RunCommandAsync(
        CommandLine commandLine,
        TextReader input,
        Func<string, string?> getEnvironment,
        CancellationToken token)
    {
        return commandLine.Command switch
        {
            "check" => await new CheckCommand(_engine, _output)
                .RunAsync(ResolveRepo(commandLine), commandLine.IsChangedOnly, token),
            "baseline" => await new BaselineCommand(_engine, _output).RunAsync(ResolveRepo(commandLine), token),
            "hook" => await RunHookAsync(input, getEnvironment, token),
            "doctor" => await new DoctorCommand(_engine, _toolRoot, _output).RunAsync(ResolveRepo(commandLine), token),
            "version" => await WriteAsync(ToolInfo.Version, ExitCodes.Passed),
            "help" or "--help" or "-h" => await WriteAsync(Usage, ExitCodes.Passed),
            _ => await WriteAsync($"모르는 명령: {commandLine.Command}\n\n{Usage}", ExitCodes.Failed),
        };
    }

    private static string ResolveRepo(CommandLine commandLine)
    {
        if (commandLine.Repo is not null)
        {
            return Path.GetFullPath(commandLine.Repo);
        }

        // 지금 폴더에서 위로 올라가며 rule-keeper.json이 있는 첫 폴더(저장소 최상위까지)를 쓴다.
        var current = Directory.GetCurrentDirectory();
        var repoRoot = GitClient.FindRepoRoot(current);
        for (var directory = new DirectoryInfo(current); directory is not null; directory = directory.Parent)
        {
            if (RuleKeeperConfig.Exists(directory.FullName))
            {
                return directory.FullName;
            }

            if (string.Equals(directory.FullName, repoRoot, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }
        }

        return repoRoot ?? current;
    }

    private async Task<Int32> RunHookAsync(
        TextReader input,
        Func<string, string?> getEnvironment,
        CancellationToken token)
    {
        HookResponse response;
        try
        {
            var text = await input.ReadToEndAsync(token);
            var runner = new HookRunner(_engine, _toolRoot, getEnvironment, Directory.GetCurrentDirectory());
            response = await runner.RunAsync(text, token);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            response = new HookResponse(null, $"rule-keeper: 훅 오류로 확인하지 못했다: {exception.Message}");
        }

        var json = response.ToJson();
        if (json.Length > 0)
        {
            await _output.WriteAsync(json);
            await _output.FlushAsync(token);
        }

        return ExitCodes.Passed;
    }

    private async Task<Int32> WriteAsync(string text, Int32 exitCode)
    {
        await (exitCode == ExitCodes.Passed ? _output : _error).WriteLineAsync(text);
        return exitCode;
    }
}

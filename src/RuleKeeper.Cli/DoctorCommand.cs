using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;
using RuleKeeper.Core.Processes;

namespace RuleKeeper.Cli;

// 설치와 대상 설정을 확인한다. 아무것도 빌드하거나 고치지 않는다.
internal sealed class DoctorCommand
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    private readonly CheckEngine _engine;
    private readonly string _toolRoot;
    private readonly TextWriter _output;

    public DoctorCommand(CheckEngine engine, string toolRoot, TextWriter output)
    {
        _engine = engine;
        _toolRoot = toolRoot;
        _output = output;
    }

    public async Task<Int32> RunAsync(string repoRoot, CancellationToken token)
    {
        var items = new List<DoctorItem> { new("rule-keeper", true, $"{ToolInfo.Version} ({_toolRoot})") };
        var git = await ProcessRunner.RunAsync("git", ["--version"], _toolRoot, s_timeout, token);
        items.Add(new DoctorItem("git", git.ExitCode == 0, git.ExitCode == 0 ? git.Output.Trim() : git.Summarize(2)));
        var config = LoadConfig(repoRoot, items);
        foreach (var checker in _engine.Checkers)
        {
            var request = new DoctorRequest
            {
                ToolRoot = _toolRoot,
                RepoRoot = config is null ? null : repoRoot,
                Section = config?.GetSection(checker.Language) ?? default,
            };
            items.AddRange(await checker.DiagnoseAsync(request, token));
        }

        foreach (var item in items)
        {
            await _output.WriteLineAsync($"[{(item.IsOk ? "ok" : "문제")}] {item.Name}: {item.Detail}");
        }

        return items.All(item => item.IsOk) ? ExitCodes.Passed : ExitCodes.Failed;
    }

    private RuleKeeperConfig? LoadConfig(string repoRoot, List<DoctorItem> items)
    {
        if (!RuleKeeperConfig.Exists(repoRoot))
        {
            items.Add(new DoctorItem(RuleKeeperConfig.FileName, true, $"없음(이 폴더는 검사하지 않는다): {repoRoot}"));
            return null;
        }

        try
        {
            var config = RuleKeeperConfig.Load(repoRoot, _engine.KnownLanguages);
            items.Add(new DoctorItem(RuleKeeperConfig.FileName, true, $"언어: {string.Join(", ", config.Languages)}"));
            return config;
        }
        catch (ConfigException exception)
        {
            items.Add(new DoctorItem(RuleKeeperConfig.FileName, false, exception.Message));
            return null;
        }
    }
}

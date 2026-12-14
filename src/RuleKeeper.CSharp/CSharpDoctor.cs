using RuleKeeper.Core.Checking;
using RuleKeeper.Core.Configuration;

namespace RuleKeeper.CSharp;

// doctor 명령의 C# 항목: 설치 파일, dotnet SDK, 대상 솔루션.
internal static class CSharpDoctor
{
    private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(30);

    public static async Task<IReadOnlyList<DoctorItem>> DiagnoseAsync(DoctorRequest request, CancellationToken token)
    {
        var items = new List<DoctorItem>();
        var files = ToolFiles.From(request.ToolRoot);
        var missingFiles = files.FindMissing().ToList();
        var isInstalled = missingFiles.Count == 0;
        var installDetail = isInstalled ? request.ToolRoot : string.Join(", ", missingFiles);
        items.Add(new DoctorItem("csharp 설치 파일", isInstalled, installDetail));
        var directory = request.RepoRoot ?? request.ToolRoot;
        var version = await DotNet.RunAsync(["--version"], directory, DateTimeOffset.Now + s_timeout, token);
        var hasSdk = version.ExitCode == 0;
        items.Add(new DoctorItem("dotnet SDK", hasSdk, hasSdk ? version.Output.Trim() : version.Summarize(2)));
        if (request.RepoRoot is not null)
        {
            items.Add(DiagnoseTargets(request));
        }

        return items;
    }

    private static DoctorItem DiagnoseTargets(DoctorRequest request)
    {
        try
        {
            var options = CSharpOptions.Parse(request.Section);
            var (targets, failure) = TargetResolver.Resolve(request.RepoRoot!, options);
            var relativeTargets = targets.Select(target => Path.GetRelativePath(request.RepoRoot!, target));
            var detail = failure ?? string.Join(", ", relativeTargets);
            return new DoctorItem("csharp 대상", failure is null, detail);
        }
        catch (ConfigException exception)
        {
            return new DoctorItem("csharp 대상", false, exception.Message);
        }
    }
}

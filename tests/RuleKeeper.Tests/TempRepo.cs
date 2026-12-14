using System.Diagnostics;

namespace RuleKeeper.Tests;

// 테스트마다 만드는 임시 git 저장소. 끝나면 폴더를 지운다.
internal sealed class TempRepo : IDisposable
{
    private TempRepo(string root)
    {
        Root = root;
    }

    public string Root { get; }

    public static TempRepo Create(bool isGitRepo = true)
    {
        var root = Path.Combine(Path.GetTempPath(), "rule-keeper-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var repo = new TempRepo(root);
        if (isGitRepo)
        {
            repo.Git("init", "-q", "-b", "main");
            repo.Git("config", "user.email", "tests@example.com");
            repo.Git("config", "user.name", "tests");
            repo.Git("config", "core.autocrlf", "false");
        }

        return repo;
    }

    public void Write(string relativePath, string content)
    {
        var path = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    public void Commit(string message = "commit")
    {
        Git("add", "-A");
        Git("commit", "-q", "-m", message);
    }

    public string Git(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("git")
        {
            WorkingDirectory = Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.AreEqual(0, process.ExitCode, $"git {string.Join(' ', arguments)}: {error}");
        return output;
    }

    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(Root, true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

using RuleKeeper.Core.Reporting;

namespace RuleKeeper.Core.Checking;

// 같은 저장소의 검사(훅, check, baseline)가 겹치지 않게 <대상>/.rule-keeper/check.lock을 혼자 연다.
// 겹치면 같은 작업 폴더(.rule-keeper/cpp, 검사 빌드 출력)와 훅 상태를 함께 써서 서로 깨뜨린다.
// 다른 프로세스가 죽어도 운영체제가 파일 핸들을 닫으므로 잠금이 남지 않는다.
public sealed class RepoLock : IDisposable
{
    public const string FileName = "check.lock";

    private static readonly TimeSpan s_retryDelay = TimeSpan.FromMilliseconds(200);

    private readonly FileStream _stream;

    private RepoLock(FileStream stream)
    {
        _stream = stream;
    }

    // wait 안에 잠금을 얻지 못하면 null.
    public static async Task<RepoLock?> AcquireAsync(string repoRoot, TimeSpan wait, CancellationToken token)
    {
        ReportWriter.EnsureFolder(repoRoot);
        var path = Path.Combine(ReportWriter.GetFolder(repoRoot), FileName);
        var deadline = DateTimeOffset.Now + wait;
        while (true)
        {
            var stream = TryOpen(path);
            if (stream is not null)
            {
                return new RepoLock(stream);
            }

            if (DateTimeOffset.Now >= deadline)
            {
                return null;
            }

            await Task.Delay(s_retryDelay, token);
        }
    }

    public static string BusyMessage(string repoRoot)
    {
        return $"{repoRoot}에서 다른 rule-keeper 검사가 끝나지 않아 검사하지 못했다";
    }

    public void Dispose()
    {
        _stream.Dispose();
    }

    private static FileStream? TryOpen(string path)
    {
        try
        {
            return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }
    }
}

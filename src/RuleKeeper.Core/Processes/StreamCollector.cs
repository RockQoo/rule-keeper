using System.Text;

namespace RuleKeeper.Core.Processes;

// 프로세스 출력 하나를 끝까지 읽어 모은다. 끝을 기다리다 포기해도 그때까지 읽은 글은 꺼낼 수 있다.
internal sealed class StreamCollector
{
    private const Int32 BufferSize = 4096;

    private readonly Lock _lock = new();
    private readonly StringBuilder _builder = new();
    private readonly Task _readTask;

    public StreamCollector(StreamReader reader)
    {
        _readTask = Task.Run(() => ReadAsync(reader));
    }

    // 끝(EOF)까지 기다리되 wait를 넘기면 그만 기다린다.
    public async Task WaitAsync(TimeSpan wait)
    {
        await Task.WhenAny(_readTask, Task.Delay(wait));
    }

    public string GetText()
    {
        lock (_lock)
        {
            return _builder.ToString();
        }
    }

    private async Task ReadAsync(StreamReader reader)
    {
        var characters = new char[BufferSize];
        try
        {
            while (true)
            {
                var count = await reader.ReadAsync(characters);
                if (count == 0)
                {
                    return;
                }

                lock (_lock)
                {
                    _builder.Append(characters, 0, count);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // 프로세스를 정리하며 파이프가 닫혔다. 그때까지 읽은 글을 쓴다.
        }
    }
}

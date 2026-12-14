using StrictApp.Core;

namespace StrictApp.App;

// 일부러 규칙을 어긴 코드. Core를 참조한다.
internal static class Program
{
    private static void Main()
    {
        Counter counter = new Counter();
        long total = counter.Next();
        Console.WriteLine(total);
    }
}

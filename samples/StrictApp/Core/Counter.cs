namespace StrictApp.Core;

// 일부러 규칙을 어긴 코드. 참조되는 프로젝트라 컴파일이 멈추면 App도 분석되지 못한다.
public sealed class Counter
{
    private int count;

    public int Next()
    {
        count = count + 1;
        return count;
    }
}

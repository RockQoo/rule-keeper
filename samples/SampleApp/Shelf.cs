namespace SampleApp;

// 규칙을 지키는 코드. 이 파일에서는 위반이 나오지 않아야 한다.
public sealed class Shelf
{
    private const Int32 MaxItems = 64;

    private static readonly string[] s_defaultNames = ["apple", "pear"];

    private readonly List<string> _names = [];

    public Int32 Count => _names.Count;

    public bool IsFull => _names.Count >= MaxItems;

    public void Put(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new ArgumentException("이름이 비었다", nameof(name));
        }

        _names.Add(name);
    }

    public static IReadOnlyList<string> GetDefaultNames()
    {
        return s_defaultNames;
    }
}

// struct는 public 필드를 둘 수 있다(패킷, 데이터 행).
public struct PacketHeader
{
    public UInt32 BodySize;
    public UInt16 Id;
}

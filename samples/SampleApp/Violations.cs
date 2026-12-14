namespace SampleApp;

// 일부러 규칙을 어긴 코드. rule-keeper가 무엇을 잡는지 보여 준다.
public class Inventory
{
    public int Count;
    private bool ready;
    private readonly List<string> item = new();
    static long s_total;

    public void Add(string name)
    {
        if (name == null)
        {
            throw new ArgumentNullException("name");
        }

        item.Add(name); // 줄 끝 주석
        Count  =  Count + 42;
    }


    public async Task Save()
    {
        await Task.Delay(1);
    }

    public Int64 Total()
    {
        Int32 local = 3;
        return local + s_total;
    }

    public string Describe() => "Inventory with a description that is deliberately written to be far longer than the limit";
}

public interface Store
{
}

internal class Helper
{
}

public struct Size
{
    public readonly Int32 Width;
    public readonly Int32 Height;
}

public abstract class Animal
{
    public abstract string Sound();
}

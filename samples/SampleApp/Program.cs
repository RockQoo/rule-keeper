namespace SampleApp;

public static class Program
{
    public static void Main()
    {
        var shelf = new Shelf();
        shelf.Put("apple");
        Console.WriteLine(shelf.Count);
    }
}

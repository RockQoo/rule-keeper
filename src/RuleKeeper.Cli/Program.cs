using System.Text;

namespace RuleKeeper.Cli;

public static class Program
{
    public static async Task<Int32> Main(string[] args)
    {
        var encoding = new UTF8Encoding(false);
        Console.OutputEncoding = encoding;
        var input = Console.IsInputRedirected
            ? new StreamReader(Console.OpenStandardInput(), encoding, detectEncodingFromByteOrderMarks: true)
            : TextReader.Null;
        var application = new CliApplication(AppContext.BaseDirectory, Console.Out, Console.Error);
        return await application.RunAsync(args, input, Environment.GetEnvironmentVariable, CancellationToken.None);
    }
}

using System.Text.Json;

namespace RuleKeeper.Cpp.Compilation;

// compile_commands.json 읽기·쓰기. 항목마다 "arguments"(배열)나 "command"(한 줄)를 받는다.
internal static class CompileDatabase
{
    public const string FileName = "compile_commands.json";

    private const string DirectoryKey = "directory";
    private const string FileKey = "file";
    private const string ArgumentsKey = "arguments";
    private const string CommandKey = "command";

    private static readonly JsonWriterOptions s_writerOptions = new() { Indented = true };

    public static IReadOnlyList<CompileCommand> Load(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        if (document.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException($"{path}의 최상위가 배열이 아니다");
        }

        return [.. document.RootElement.EnumerateArray().Select(entry => ReadEntry(entry, path))];
    }

    public static void Save(string path, IEnumerable<CompileCommand> commands)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, s_writerOptions))
        {
            writer.WriteStartArray();
            foreach (var command in commands)
            {
                WriteEntry(writer, command);
            }

            writer.WriteEndArray();
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, stream.ToArray());
    }

    private static CompileCommand ReadEntry(JsonElement entry, string path)
    {
        var directory = ReadText(entry, DirectoryKey, path);
        var file = Path.GetFullPath(Path.Combine(directory, ReadText(entry, FileKey, path)));
        IReadOnlyList<string> arguments;
        if (entry.TryGetProperty(ArgumentsKey, out var argumentArray) && argumentArray.ValueKind == JsonValueKind.Array)
        {
            arguments = [.. argumentArray.EnumerateArray().Select(item => item.GetString() ?? string.Empty)];
        }
        else
        {
            arguments = CommandLineSplitter.Split(ReadText(entry, CommandKey, path));
        }

        return new CompileCommand(directory, file, arguments);
    }

    private static string ReadText(JsonElement entry, string key, string path)
    {
        if (entry.ValueKind != JsonValueKind.Object ||
            !entry.TryGetProperty(key, out var value) ||
            value.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException($"{path}의 항목에 문자열 '{key}'가 없다");
        }

        return value.GetString()!;
    }

    private static void WriteEntry(Utf8JsonWriter writer, CompileCommand command)
    {
        writer.WriteStartObject();
        writer.WriteString(DirectoryKey, command.Directory);
        writer.WriteString(FileKey, command.File);
        writer.WriteStartArray(ArgumentsKey);
        foreach (var argument in command.Arguments)
        {
            writer.WriteStringValue(argument);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }
}

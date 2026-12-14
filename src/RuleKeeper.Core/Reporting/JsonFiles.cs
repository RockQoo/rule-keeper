using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RuleKeeper.Core.Reporting;

// rule-keeper가 쓰는 JSON 파일의 공통 설정. 필드 이름은 camelCase, 한글은 그대로 쓴다.
public static class JsonFiles
{
    private const Int32 MoveAttempts = 20;

    private static readonly TimeSpan s_moveRetryDelay = TimeSpan.FromMilliseconds(25);

    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(value, Options) + "\n", new UTF8Encoding(false));
        try
        {
            MoveWithRetry(temporaryPath, path);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }

    // 다른 프로세스가 같은 파일을 바꾸는 순간에는 Windows가 덮어쓰기를 잠깐 거부한다. 몇 번 다시 해 본다.
    private static void MoveWithRetry(string source, string destination)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(source, destination, overwrite: true);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException &&
                attempt < MoveAttempts)
            {
                Thread.Sleep(s_moveRetryDelay);
            }
        }
    }

    public static T? Read<T>(string path)
        where T : class
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

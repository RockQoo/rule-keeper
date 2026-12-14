using System.Text.Json;

namespace RuleKeeper.Core.Checking;

// 이번 작업에서 바뀐 설정 파일 하나. Path는 저장소 기준 상대 경로('/'), OldText는 작업 전 내용(새 파일이면 null),
// NewText는 지금 내용이다. 검사기는 이것을 보고 규칙을 끄거나 낮춘 변경을 찾는다(막지 않고 사람에게 알린다).
public sealed record ConfigFileChange(string Path, string? OldText, string NewText, string ToolRoot)
{
    private static readonly JsonDocumentOptions s_documentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    public string FileName => System.IO.Path.GetFileName(Path);

    // JSON 글에서 최상위 키 하나의 값. 글이 없거나 JSON이 아니거나 키가 없으면 null이다.
    public static JsonElement? ReadJsonProperty(string? text, string key)
    {
        var root = ReadJson(text);
        return root is { ValueKind: JsonValueKind.Object } value && value.TryGetProperty(key, out var property)
            ? property
            : null;
    }

    public static JsonElement? ReadJson(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(text, s_documentOptions);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // 객체 안의 문자열 배열. 모양이 다르면 빈 목록이다.
    public static IReadOnlyList<string> ReadStrings(JsonElement? element, string key)
    {
        if (element is not { ValueKind: JsonValueKind.Object } value ||
            !value.TryGetProperty(key, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return [.. array.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()!)];
    }
}

using System.Text.Json;

namespace RuleKeeper.Core.Hooks;

// Claude Code Stop 훅이 stdin으로 주는 JSON 중 rule-keeper가 쓰는 값.
// {"session_id":"...","transcript_path":"...","cwd":"...","hook_event_name":"Stop","stop_hook_active":false}
public sealed record HookPayload(string? SessionId, string? Cwd, string? EventName, bool IsStopHookActive)
{
    public static HookPayload Empty { get; } = new(null, null, null, false);

    // 비어 있으면 Empty, JSON이 아니면 null.
    public static HookPayload? Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(text.TrimStart('﻿'));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return new HookPayload(
                ReadString(root, "session_id"),
                ReadString(root, "cwd"),
                ReadString(root, "hook_event_name"),
                root.TryGetProperty("stop_hook_active", out var active) && active.ValueKind == JsonValueKind.True);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? ReadString(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }
}

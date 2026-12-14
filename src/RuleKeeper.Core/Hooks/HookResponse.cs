using System.Text.Encodings.Web;
using System.Text.Json;

namespace RuleKeeper.Core.Hooks;

// Stop 훅의 답. 막을 때는 {"decision":"block","reason":...}로 에이전트에게 돌려보내고,
// 사람에게만 알릴 것은 systemMessage에 담는다. 아무것도 없으면 출력 없이 끝낸다(통과). 종료 코드는 언제나 0이다.
public sealed record HookResponse(string? BlockReason, string? SystemMessage)
{
    private static readonly JsonSerializerOptions s_options = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static HookResponse Allow { get; } = new(null, null);

    public bool IsBlock => BlockReason is not null;

    public string ToJson()
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        if (BlockReason is not null)
        {
            fields["decision"] = "block";
            fields["reason"] = BlockReason;
        }

        if (SystemMessage is not null)
        {
            fields["systemMessage"] = SystemMessage;
        }

        return fields.Count == 0 ? string.Empty : JsonSerializer.Serialize(fields, s_options);
    }
}

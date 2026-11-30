using System.Text.Json;
using System.Text.Json.Serialization;

namespace kisatsingen.AIFunctions;

// A tool's refusal, with a message that tells the model how to correct its call.
// The JSON names and the reason's converter are pinned because refusals are
// stored: any serialiser must write what is already in storage. Reason is null
// only in refusals stored before it existed.
internal sealed record ToolRefusal(
    [property: JsonPropertyName(ToolRefusal.ReasonProperty), JsonConverter(typeof(ToolRefusalReasonJsonConverter))] ToolRefusalReason? Reason,
    [property: JsonPropertyName(ToolRefusal.MessageProperty)] string Message)
{
    private const string ReasonProperty = "reason";
    private const string MessageProperty = "error";

    public static bool IsRefusal(JsonElement result) =>
        result.ValueKind == JsonValueKind.Object
        && result.TryGetProperty(MessageProperty, out var message)
        && message.ValueKind == JsonValueKind.String;
}

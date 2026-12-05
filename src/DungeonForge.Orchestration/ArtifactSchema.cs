using System.Text.Json;

namespace DungeonForge.Orchestration;

internal static class ArtifactSchema
{
    internal static JsonElement Create(IReadOnlyDictionary<string, object> fields) => JsonSerializer.SerializeToElement(new
    {
        type = "object",
        properties = fields,
        required = fields.Keys.ToArray(),
        additionalProperties = false
    });

    internal static object Text { get; } = new { type = "string" };
    internal static object Choice(string[] values) => new { type = "string", @enum = values };
    internal static object Integer { get; } = new { type = "integer" };
    internal static object Flag { get; } = new { type = "boolean" };
    internal static object ArrayOf(object items, int? maximum = null) => maximum is { } count
        ? new { type = "array", items, maxItems = count }
        : new { type = "array", items };
    internal static object TextList { get; } = ArrayOf(Text);

    internal static void Validate(JsonElement schema, JsonElement value, string path = "$")
    {
        switch (schema.GetProperty("type").GetString())
        {
            case "object" when value.ValueKind == JsonValueKind.Object:
                var properties = schema.GetProperty("properties");
                var seen = new HashSet<string>();
                foreach (var field in value.EnumerateObject())
                {
                    if (!seen.Add(field.Name) || !properties.TryGetProperty(field.Name, out var child))
                        throw new JsonException($"{path} has an unexpected or duplicate field: {field.Name}.");
                    Validate(child, field.Value, $"{path}.{field.Name}");
                }
                foreach (var field in properties.EnumerateObject())
                    if (!seen.Contains(field.Name)) throw new JsonException($"{path}.{field.Name} is required.");
                return;
            case "array" when value.ValueKind == JsonValueKind.Array:
                if (schema.TryGetProperty("maxItems", out var maximum) && value.GetArrayLength() > maximum.GetInt32())
                    throw new JsonException($"{path} may have at most {maximum.GetInt32()} items.");
                int i = 0;
                foreach (var item in value.EnumerateArray())
                    Validate(schema.GetProperty("items"), item, $"{path}[{i++}]");
                return;
            case "string" when value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString()):
                if (schema.TryGetProperty("enum", out var choices) && !choices.EnumerateArray().Any(choice => choice.GetString() == value.GetString()))
                    throw new JsonException($"{path} is not an allowed value.");
                return;
            case "integer" when value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _): return;
            case "boolean" when value.ValueKind is JsonValueKind.True or JsonValueKind.False: return;
            default: throw new JsonException($"{path} has the wrong type or is blank.");
        }
    }
}

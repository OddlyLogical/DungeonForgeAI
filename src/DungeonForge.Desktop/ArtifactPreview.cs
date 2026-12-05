using System.Text;
using System.Text.Json;
using DungeonForge.Core;

namespace DungeonForge.Desktop;

internal static class ArtifactPreview
{
    internal static string Format(JsonElement artifact, IEnumerable<CreativeSeed> seeds)
    {
        var labels = seeds.ToDictionary(seed => seed.Id, seed => seed.Text);
        var text = new StringBuilder();
        Write(artifact, 0);
        return text.ToString().TrimEnd();

        void Write(JsonElement value, int level)
        {
            string indent = new(' ', level * 2);
            switch (value.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in value.EnumerateObject())
                    {
                        if (property.Value.ValueKind == JsonValueKind.Array && property.Value.GetArrayLength() == 0)
                            continue;
                        text.Append(indent).AppendLine(Label(property.Name));
                        Write(property.Value, level + 1);
                        if (level == 0) text.AppendLine();
                    }
                    break;
                case JsonValueKind.Array:
                    int index = 0;
                    foreach (var item in value.EnumerateArray())
                    {
                        index++;
                        if (item.ValueKind == JsonValueKind.Object)
                        {
                            text.Append(indent).AppendLine($"Item {index}");
                            Write(item, level + 1);
                        }
                        else
                        {
                            text.Append(indent).Append("• ").AppendLine(Display(item));
                        }
                    }
                    break;
                default:
                    text.Append(indent).AppendLine(Display(value));
                    break;
            }
        }

        string Display(JsonElement value)
        {
            if (value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                return value.GetBoolean() ? "Yes" : "No";
            string raw = value.ToString();
            return Guid.TryParse(raw, out var id) && labels.TryGetValue(id, out string? seed) ? seed : raw;
        }
    }

    private static string Label(string property)
    {
        var label = new StringBuilder().Append(char.ToUpperInvariant(property[0]));
        foreach (char letter in property.AsSpan(1))
        {
            if (char.IsUpper(letter)) label.Append(' ');
            label.Append(char.ToLowerInvariant(letter));
        }
        return label.ToString();
    }
}

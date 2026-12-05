using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using DungeonForge.Core;

namespace DungeonForge.Orchestration;

internal sealed class SeedReferences
{
    private readonly Dictionary<string, string> persistentToPrompt;
    private readonly Dictionary<string, string> promptToPersistent;

    internal SeedReferences(IReadOnlyList<CreativeSeed> seeds)
    {
        persistentToPrompt = seeds.Select((seed, index) => (seed.Id, Key: "S" + (index + 1).ToString(CultureInfo.InvariantCulture)))
            .ToDictionary(pair => pair.Id.ToString("D"), pair => pair.Key, StringComparer.OrdinalIgnoreCase);
        promptToPersistent = persistentToPrompt.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.OrdinalIgnoreCase);
    }

    internal string PromptKey(Guid id) => persistentToPrompt[id.ToString("D")];
    internal JsonElement ForPrompt(JsonElement artifact) => Translate(artifact, persistentToPrompt);
    internal JsonElement ForStorage(JsonElement artifact) => Translate(artifact, promptToPersistent);

    private static JsonElement Translate(JsonElement artifact, IReadOnlyDictionary<string, string> map)
    {
        string field = artifact.TryGetProperty("interpretations", out _) ? "interpretations" : "seedEvidence";
        if (!artifact.TryGetProperty(field, out _)) return artifact;

        var document = JsonNode.Parse(artifact.GetRawText())!;
        foreach (var entry in document[field]!.AsArray())
        {
            var key = entry!["seedId"]!.GetValue<string>();
            if (!map.TryGetValue(key, out var translated))
                throw new JsonException($"Unknown seed reference '{key}'. Use only the seed IDs supplied in the input.");
            entry["seedId"] = translated;
        }
        return JsonSerializer.SerializeToElement(document);
    }
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DungeonForge.Orchestration;

internal sealed record CanonFact(string Id, string EntityId, string Kind, string Entity,
    string Property, string Value, int EstablishedInChapter);

internal static class StoryBible
{
    internal static CanonFact[] Collect(IEnumerable<JsonElement> chapters)
    {
        var facts = new Dictionary<string, CanonFact>(StringComparer.Ordinal);
        int number = 0;
        foreach (var chapter in chapters)
        {
            number++;
            if (!chapter.TryGetProperty("canonFacts", out var entries)) continue;
            foreach (var entry in entries.EnumerateArray())
            {
                string kind = Read(entry, "kind");
                string entity = Read(entry, "entity");
                string property = Read(entry, "property");
                string value = Read(entry, "value");
                string entityId = Id($"{Normalize(kind)}\n{Normalize(entity)}");
                string factId = Id($"{entityId}\n{Normalize(property)}");
                if (facts.TryGetValue(factId, out var existing) && Normalize(existing.Value) != Normalize(value))
                    throw new JsonException($"{entity} / {property} is established as '{existing.Value}' in chapter " +
                        $"{existing.EstablishedInChapter}. Revise chapter {number} to respect that fact and correct its prose and canonFacts.");
                facts.TryAdd(factId, new(factId, entityId, kind, entity, property, value, number));
            }
        }
        return facts.Values.ToArray();
    }

    internal static void CheckReadAloud(JsonElement chapter, IEnumerable<CanonFact> facts)
    {
        const string suffix = " crossing time";
        const string times = "dawn|sunrise|noon|midday|dusk|sunset|midnight";
        var readAloud = chapter.GetProperty("readAloud").GetString()!;
        foreach (var fact in facts.Where(f => f.Property.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
        {
            if (!Regex.IsMatch(fact.Value, $@"\A(?:{times})\z", RegexOptions.IgnoreCase)) continue;
            var place = fact.Property[..^suffix.Length];
            string pattern = $@"\b{Regex.Escape(fact.Entity)}\s+crosses\s+(?:the\s+)?{Regex.Escape(place)}\s+at\s+(?<time>{times})\b";
            foreach (Match match in Regex.Matches(readAloud, pattern, RegexOptions.IgnoreCase))
            {
                string time = match.Groups["time"].Value;
                if (!SameTime(fact.Value, time))
                    throw new JsonException($"The read-aloud text says {fact.Entity} crosses {place} at {time}. " +
                        $"Chapter {fact.EstablishedInChapter} establishes {fact.Value}. Correct the read-aloud text.");
            }
        }
    }

    private static bool SameTime(string first, string second) => CanonicalTime(first) == CanonicalTime(second);

    private static string CanonicalTime(string value) => Normalize(value) switch
    {
        "SUNRISE" => "DAWN",
        "MIDDAY" => "NOON",
        "SUNSET" => "DUSK",
        var time => time
    };

    private static string Read(JsonElement entry, string key) =>
        entry.GetProperty(key).GetString()?.Trim() is { Length: > 0 } text
            ? text : throw new JsonException($"Canon facts require a nonempty {key}.");

    private static string Normalize(string text) =>
        Regex.Replace(text.Trim().Normalize(), @"\s+", " ").ToUpperInvariant();

    private static string Id(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DungeonForge.Orchestration;

internal static partial class ContinuityEdits
{
    internal static JsonElement Apply(JsonElement draft, JsonElement audit, JsonElement response)
    {
        var document = JsonNode.Parse(draft.GetRawText())!;
        var edits = response.GetProperty("edits");
        var changed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var edit in edits.EnumerateArray())
        {
            string path = edit.GetProperty("path").GetString()!;
            string replacement = edit.GetProperty("replacement").GetString()!;
            var match = NarrativePath().Match(path);
            if (!match.Success || !changed.Add(path))
                throw new JsonException("Use a unique supported narrative path per edit.");

            string field = match.Groups["field"].Value;
            var index = match.Groups["index"];
            if (!index.Success)
            {
                CheckReplacement(document[field], replacement, path);
                document[field] = replacement;
                continue;
            }

            var array = document[field]?.AsArray();
            if (!int.TryParse(index.Value, out int position) || array is null || position >= array.Count)
                throw new JsonException($"The draft has no text at {path}.");
            string nested = match.Groups["nested"].Value;
            if (nested.Length == 0 && field != "chapters")
            {
                CheckReplacement(array[position], replacement, path);
                array[position] = replacement;
            }
            else if (field == "chapters" && nested.Length > 0 && array[position] is JsonObject chapter)
            {
                CheckReplacement(chapter[nested], replacement, path);
                chapter[nested] = replacement;
            }
            else
            {
                throw new JsonException($"The draft has no text at {path}.");
            }
        }

        foreach (var finding in audit.GetProperty("findings").EnumerateArray())
        {
            string firstPath = finding.GetProperty("firstPath").GetString()!;
            string secondPath = finding.GetProperty("secondPath").GetString()!;
            if ((NarrativePath().IsMatch(firstPath) || NarrativePath().IsMatch(secondPath))
                && !changed.Contains(firstPath) && !changed.Contains(secondPath))
                throw new JsonException($"Edit at least one passage from the finding at {firstPath} or {secondPath}.");
        }
        if (changed.Count == 0) throw new JsonException("Supply at least one targeted edit.");

        var repaired = JsonSerializer.SerializeToElement(document);
        var emptyAudit = JsonSerializer.SerializeToElement(new { constraintsSatisfied = true, findings = Array.Empty<object>() });
        if (!AgentGraph.Passes(ContinuityChecks.AddFindings(emptyAudit, repaired)))
            throw new JsonException("The destruction and release conflict still exists. Make the antagonist's destruction outcome consistent.");
        return repaired;
    }

    private static void CheckReplacement(JsonNode? prior, string replacement, string path)
    {
        if (prior is not JsonValue existing || !existing.TryGetValue<string>(out string? original)
            || string.Equals(original.Trim(), replacement.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new JsonException($"Replace the existing text at {path} with a substantive change.");
    }

    [GeneratedRegex(@"^\$\.(?<field>title|synopsis|centralConflict)$|^\$\.(?<field>worldFacts|characters|foreshadowing|endings)\[(?<index>\d+)\]$|^\$\.(?<field>chapters)\[(?<index>\d+)\]\.(?<nested>name|objective|playerChoice|consequences)$", RegexOptions.CultureInvariant)]
    private static partial Regex NarrativePath();
}

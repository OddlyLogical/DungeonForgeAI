using System.Text.Json;
using System.Text.Json.Nodes;
using DungeonForge.Core;

namespace DungeonForge.Orchestration;

internal static class ChapterChecks
{
    internal static JsonElement ExpandChain(JsonElement chapter)
    {
        var draft = JsonNode.Parse(chapter.GetRawText())!.AsObject();
        var chain = draft["chain"]!;
        var fields = new[] { "firstClue", "secondClue", "thirdClue", "fourthClue" };
        var clues = new JsonArray();
        for (int i = 0; i < fields.Length; i++)
        {
            var clue = chain[fields[i]]!.DeepClone();
            clue["id"] = $"C{i + 1}";
            clues.Add(clue);
        }
        draft["clues"] = clues;
        draft["deductions"] = JsonSerializer.SerializeToNode(new[]
        {
            new { id = "D1", requires = new[] { "C1", "C2" }, inference = chain["firstInference"]!.GetValue<string>() },
            new { id = "D2", requires = new[] { "D1", "C3" }, inference = chain["secondInference"]!.GetValue<string>() },
            new { id = "D3", requires = new[] { "D2", "C4" }, inference = chain["finalInference"]!.GetValue<string>() }
        });
        draft.Remove("chain");
        return JsonSerializer.SerializeToElement(draft);
    }

    internal static void Validate(JsonElement chapter, Adventure adventure)
    {
        if (chapter.GetProperty("encounters").GetArrayLength() < 2 || chapter.GetProperty("choices").GetArrayLength() < 2)
            throw new JsonException("Supply at least two encounters and two distinct approaches.");
        var depth = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var clue in chapter.GetProperty("clues").EnumerateArray())
            if (!depth.TryAdd(clue.GetProperty("id").GetString()!, 0))
                throw new JsonException("Clue IDs must be unique.");
        if (depth.Count == 0) throw new JsonException("Place at least one observable clue.");

        int longest = 0;
        foreach (var step in chapter.GetProperty("deductions").EnumerateArray())
        {
            var requirements = step.GetProperty("requires").EnumerateArray().Select(item => item.GetString()!).ToArray();
            if (requirements.Length == 0 || requirements.Any(key => !depth.ContainsKey(key)))
                throw new JsonException("Each deduction must cite a placed clue or an earlier deduction by its exact ID.");
            int stepDepth = 1 + requirements.Max(key => depth[key]);
            if (!depth.TryAdd(step.GetProperty("id").GetString()!, stepDepth))
                throw new JsonException("Clue and deduction IDs must be unique.");
            longest = Math.Max(longest, stepDepth);
        }
        int minimumDepth = adventure.MinimumChallenge switch { 10 => 3, >= 7 => 2, >= 5 => 1, _ => 0 };
        if (longest < minimumDepth)
            throw new JsonException($"Include a chain of at least {minimumDepth} dependent deductions.");
        if (adventure.MaximumChallenge == 0 && (longest != 0 || !chapter.TryGetProperty("directDisclosure", out var disclosure)
            || string.IsNullOrWhiteSpace(disclosure.GetString())))
            throw new JsonException("At challenge 0, give players the critical information directly with no deductions.");
    }
}

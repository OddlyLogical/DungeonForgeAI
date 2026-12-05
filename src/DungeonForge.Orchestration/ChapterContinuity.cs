using System.Text.Json;
using System.Text.Json.Nodes;

namespace DungeonForge.Orchestration;

internal sealed record PriorChoice(string Id, string Approach, string Consequence);
internal sealed record ChapterPlan(int Number, string Name, JsonElement Scene, string? NextChapter,
    JsonElement WorldFacts, JsonElement Characters, JsonElement? Endings, IReadOnlyList<PriorChoice> EarlierChoices);

internal static class ChapterContinuity
{
    internal static ChapterPlan Plan(AgentTask task, IReadOnlyDictionary<string, JsonElement> outputs)
    {
        var outline = outputs[task.Dependencies[0]];
        var scenes = outline.GetProperty("chapters");
        var scene = scenes[task.ChapterNumber - 1];
        var earlier = Enumerable.Range(1, task.ChapterNumber - 1)
            .SelectMany(number => outputs[$"playable-chapter-{number}"].GetProperty("choices").EnumerateArray()
                .Select((choice, index) => new PriorChoice($"CH{number}-C{index + 1}",
                    choice.GetProperty("approach").GetString()!, choice.GetProperty("consequence").GetString()!)))
            .ToArray();
        string? next = task.ChapterNumber < scenes.GetArrayLength()
            ? scenes[task.ChapterNumber].GetProperty("name").GetString() : null;
        return new(task.ChapterNumber, scene.GetProperty("name").GetString()!, scene, next,
            outline.GetProperty("worldFacts"), outline.GetProperty("characters"),
            next is null ? outline.GetProperty("endings") : null, earlier);
    }

    internal static JsonElement Apply(ChapterPlan plan, JsonElement generated)
    {
        var allowed = plan.EarlierChoices.Select(choice => choice.Id).ToHashSet(StringComparer.Ordinal);
        var handled = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in generated.GetProperty("carryover").EnumerateArray())
        {
            var id = entry.GetProperty("choiceId").GetString()!;
            if (!allowed.Contains(id) || !handled.Add(id))
                throw new JsonException("Each carryover must reference a distinct earlier choice ID from ChapterPlan.");
        }
        var missing = allowed.Where(id => id.StartsWith($"CH{plan.Number - 1}-", StringComparison.Ordinal) && !handled.Contains(id)).ToArray();
        if (missing.Length > 0)
            throw new JsonException($"Give a conditional effect for each missing previous-chapter choice: {string.Join(", ", missing)}.");

        if (plan.NextChapter is { } next && !generated.GetProperty("transition").GetString()!.Contains(next, StringComparison.OrdinalIgnoreCase))
            throw new JsonException($"Write a concrete transition that explicitly names the next chapter, {next}. Leave the final resolution to that chapter when it is the finale.");

        var chapter = JsonNode.Parse(generated.GetRawText())!.AsObject();
        if (plan.Endings is { } endings)
            chapter["transition"] = string.Join(Environment.NewLine, endings.EnumerateArray().Select(ending => ending.GetString()));
        chapter["chapter"] = plan.Name;
        int index = 0;
        foreach (var choice in chapter["choices"]!.AsArray())
            choice!["id"] = $"CH{plan.Number}-C{++index}";
        return JsonSerializer.SerializeToElement(chapter);
    }
}

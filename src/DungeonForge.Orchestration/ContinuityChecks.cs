using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace DungeonForge.Orchestration;

internal static partial class ContinuityChecks
{
    internal static JsonElement AddFindings(JsonElement audit, JsonElement story)
    {
        var chapters = story.GetProperty("chapters").EnumerateArray().Select((chapter, index) =>
            (Path: $"$.chapters[{index}].consequences", Text: chapter.GetProperty("consequences").GetString()!));
        var endings = story.GetProperty("endings").EnumerateArray().Select((ending, index) =>
            (Path: $"$.endings[{index}]", Text: ending.GetString()!));
        var claims = chapters.Concat(endings).ToArray();
        var ended = claims.FirstOrDefault(claim => EndsAntagonist().IsMatch(claim.Text));
        var released = claims.FirstOrDefault(claim => ReleasesNecromancer().IsMatch(claim.Text));
        if (ended.Path is null || released.Path is null || ended.Path == released.Path) return audit;

        var annotated = JsonNode.Parse(audit.GetRawText())!;
        annotated["findings"]!.AsArray().Add(new JsonObject
        {
            ["firstPath"] = ended.Path,
            ["firstClaim"] = ended.Text,
            ["secondPath"] = released.Path,
            ["secondClaim"] = released.Text,
            ["conflict"] = "The destruction route ends the necromancer in one passage and releases the necromancer in another. State one consistent fate or give the release a different trigger."
        });
        return JsonSerializer.SerializeToElement(annotated);
    }

    // Direct wording from the monastery regression. The audit handles other effects and paraphrases.
    [GeneratedRegex(@"\b(?:destruction|destroy(?:s|ing)? (?:the |it|artifact|relic|reliquary))[^.!?]{0,90}\b(?:his demise|ends? (?:the necromancer|him)|kills? (?:him|the necromancer))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EndsAntagonist();

    [GeneratedRegex(@"\b(?:destruction|destroy(?:s|ing)? (?:the |it|artifact|relic|reliquary))[^.!?]{0,75}\b(?:free(?:s|ing)?|releas(?:e|es|ing)) (?:the necromancer|his soul)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReleasesNecromancer();
}

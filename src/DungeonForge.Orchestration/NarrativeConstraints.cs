using System.Text.Json;
using System.Text.RegularExpressions;
using DungeonForge.Core;

namespace DungeonForge.Orchestration;

internal static class NarrativeConstraints
{
    internal static void ValidateExclusions(JsonElement artifact, IEnumerable<CreativeSeed> seeds)
    {
        string[] narrative = artifact.EnumerateObject()
            .Where(field => field.Name is not ("seedEvidence" or "seedIntegration" or "originality" or "weaknesses"))
            .SelectMany(field => TextValues(field.Value)).ToArray();
        foreach (var seed in seeds.Where(seed => seed.IsNegative))
        {
            // Literal term checks complement the critic's review of semantic exclusions.
            string subject = seed.Text.Trim();
            if (subject.StartsWith("no ", StringComparison.OrdinalIgnoreCase)) subject = subject[3..].Trim();
            if (subject.Length < 3 || !subject.All(char.IsLetter)) continue;
            string singular = subject.EndsWith('s') && !subject.EndsWith("ss", StringComparison.OrdinalIgnoreCase)
                ? subject[..^1] : subject;
            string pattern = $@"(?<![\p{{L}}\p{{N}}])(?:{Regex.Escape(subject)}|{Regex.Escape(singular)}s?|{Regex.Escape(subject)}es)(?![\p{{L}}\p{{N}}])";
            if (narrative.Any(text => Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)))
                throw new JsonException($"The narrative contains the excluded term '{seed.Text}'. Remove it from all story content.");
        }
    }

    private static IEnumerable<string> TextValues(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => [value.GetString()!],
        JsonValueKind.Array => value.EnumerateArray().SelectMany(TextValues),
        JsonValueKind.Object => value.EnumerateObject().SelectMany(field => TextValues(field.Value)),
        _ => []
    };
}

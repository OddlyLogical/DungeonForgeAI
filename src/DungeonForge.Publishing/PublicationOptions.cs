using System.Text.Json;

namespace DungeonForge.Publishing;

public sealed record PlayerObservation(string Place, string Text);
public sealed record MapKey(string Marker, string Name, string Description);
public sealed record PublicationMap(string Title, string Image, MapKey[]? Keys);
public sealed record PlayerBrief(string? Opening, PlayerObservation[]? Observations, PublicationMap? Map = null);
public sealed record SubjectPortrait(string Subject, string Image);
public sealed record EncounterIllustration(int Chapter, int Encounter, string Image);
public sealed record RunNote(string Label, string Text);
public sealed record EncounterAudioCue(int Chapter, int Encounter, string Title, string FileName, string Trigger);
public sealed record EncounterRevision(int Chapter, int Encounter, string? Opening, string? Stakes,
    string? Resolution, string? Fallback, RunNote[]? Notes, bool ReplaceRolls = false,
    string? ChoiceId = null, string? ChoiceConsequence = null, string? ChapterAnswer = null, string? ChapterFallback = null,
    RunNote[]? DeductionOverrides = null, RunNote[]? CarryoverOverrides = null);
public sealed record PublicationOptions(string? CoverImage, string[]? GameMasterNotes, PlayerBrief? Player,
    EncounterIllustration[]? EncounterIllustrations = null, PublicationMap? GameMasterMap = null, EncounterRevision[]? EncounterRevisions = null,
    EncounterAudioCue[]? AudioCues = null, string? EmbeddedAudioFolder = null, SubjectPortrait[]? Portraits = null)
{
    public static PublicationOptions Load(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(fullPath)!;
        var options = JsonSerializer.Deserialize<PublicationOptions>(File.ReadAllText(fullPath), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        }) ?? throw new JsonException("Publication options are empty.");

        var illustrations = options.EncounterIllustrations?.Select(item =>
        {
            if (item.Chapter < 1 || item.Encounter < 1 || string.IsNullOrWhiteSpace(item.Image))
                throw new JsonException("Encounter art requires positive chapter and encounter numbers and an image path.");
            return item with { Image = Path.GetFullPath(item.Image, directory) };
        }).ToArray();

        return options with
        {
            CoverImage = string.IsNullOrWhiteSpace(options.CoverImage) ? null : Path.GetFullPath(options.CoverImage, directory),
            EncounterIllustrations = illustrations,
            Portraits = options.Portraits?.Select(portrait =>
                portrait with { Image = Path.GetFullPath(portrait.Image, directory) }).ToArray(),
            EmbeddedAudioFolder = string.IsNullOrWhiteSpace(options.EmbeddedAudioFolder) ? null : Path.GetFullPath(options.EmbeddedAudioFolder, directory),
            GameMasterMap = ResolveMap(options.GameMasterMap, directory),
            Player = options.Player is { } brief ? brief with { Map = ResolveMap(brief.Map, directory) } : null
        };
    }

    private static PublicationMap? ResolveMap(PublicationMap? map, string directory)
    {
        if (map is null) return null;
        if (string.IsNullOrWhiteSpace(map.Title) || string.IsNullOrWhiteSpace(map.Image))
            throw new JsonException("A publication map needs a title and an image path.");
        if (map.Keys is { } keys && (keys.Any(key => string.IsNullOrWhiteSpace(key.Marker)
                || string.IsNullOrWhiteSpace(key.Name) || string.IsNullOrWhiteSpace(key.Description))
            || keys.Select(key => key.Marker).Distinct(StringComparer.OrdinalIgnoreCase).Count() != keys.Length))
            throw new JsonException("Map keys need unique markers, names and descriptions.");
        return map with { Image = Path.GetFullPath(map.Image, directory) };
    }
}

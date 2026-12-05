using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PdfSharp.Drawing;

namespace DungeonForge.Publishing;

public static class AdventurePackage
{
    public static async Task<string> BuildAsync(Guid id, JsonElement adventure, string root,
        Func<string, int, CancellationToken, Task<byte[]>>? generateArtwork, IProgress<string>? progress,
        CancellationToken token)
    {
        string directory = Path.GetFullPath(Path.Combine(root, id.ToString("N")));
        string art = Path.Combine(directory, "Art");
        string audio = Path.Combine(directory, "Audio");
        if (generateArtwork is not null) Directory.CreateDirectory(art);
        Directory.CreateDirectory(audio);
        using var lease = File.Open(Path.Combine(directory, ".build.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);

        const string style = "Original painterly fantasy adventure illustration, strong readable composition, atmospheric light, no text.";
        string title = Text(adventure, "title");
        string synopsis = Text(adventure, "synopsis");
        var scenes = adventure.GetProperty("playableChapters").EnumerateArray()
            .SelectMany((chapter, c) => chapter.GetProperty("encounters").EnumerateArray().Select((scene, e) =>
            {
                string name = Text(scene, "location");
                if (name.Length == 0) name = Text(scene, "title");
                if (name.Length == 0) name = $"Encounter {e + 1}";
                return new Scene(c + 1, e + 1, name, Text(scene, "obstacle"), Text(chapter, "chapter"));
            })).ToArray();
        if (scenes.Length == 0) throw new InvalidOperationException("The package requires at least one playable encounter.");

        var cover = new Artwork("cover.png", $"{style} Cover scene for {title}. {synopsis}", 1);
        var pictures = scenes.Select((scene, index) => new Artwork($"{scene.Key}.png",
            $"{style} {scene.ChapterName}: {scene.Name}. {scene.Setup}", index + 2)).ToArray();
        var cast = Items(adventure, "characters")
            .Where(item => item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
            .Select(item => (Subject: CastSubject(item.GetString()!), Description: item.GetString()!));
        var bestiary = Items(adventure, "playableChapters")
            .SelectMany(chapter => Items(chapter.GetProperty("mechanics"), "encounters"))
            .SelectMany(encounter => Items(encounter, "creatures"))
            .Select(creature =>
            {
                var stat = creature.GetProperty("statBlock");
                return (Subject: CreatureSubject(creature),
                    Description: $"{Text(creature, "name")}, {Text(stat, "type")}, based on the {Text(stat, "name")} creature profile.");
            });
        var portraits = cast.Concat(bestiary).DistinctBy(entry => entry.Subject, StringComparer.Ordinal).Select(entry =>
        {
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(entry.Subject));
            string file = $"portrait-{Convert.ToHexString(hash.AsSpan(0, 12)).ToLowerInvariant()}.png";
            int seed = BinaryPrimitives.ReadInt32LittleEndian(hash) & int.MaxValue;
            return (entry.Subject, Art: new Artwork(file, $"{style} Single subject portrait for {title}. {entry.Description}", seed));
        }).ToArray();
        var assets = new[] { cover }.Concat(pictures).Concat(portraits.Select(entry => entry.Art));
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
        await File.WriteAllTextAsync(Path.Combine(directory, "module.json"), adventure.GetRawText(), token);
        await File.WriteAllTextAsync(Path.Combine(directory, "art-briefs.json"),
            JsonSerializer.Serialize(assets, json), token);
        var reports = adventure.GetProperty("playableChapters").EnumerateArray()
            .Select((chapter, index) => (chapter, index))
            .Where(item => item.chapter.TryGetProperty("playtest", out _))
            .Select(item => new { chapter = item.index + 1, report = item.chapter.GetProperty("playtest") }).ToArray();
        if (reports.Length > 0)
            await File.WriteAllTextAsync(Path.Combine(directory, "playtest.json"),
                JsonSerializer.Serialize(reports, json), token);
        progress?.Report("Preparing WAV cues.");
        var cues = new List<EncounterAudioCue>();
        foreach (var scene in scenes)
        {
            token.ThrowIfCancellationRequested();
            string file = scene.Key + ".wav";
            var sound = SoundFor(scene.Setup + " " + scene.Name);
            cues.Add(new(scene.Chapter, scene.Encounter, sound.Title, file, $"Play as you introduce {scene.Name}."));
            if (!File.Exists(Path.Combine(audio, file)))
                WriteWave(Path.Combine(audio, file), sound.Tone, sound.Rhythm, scene.Chapter * 1000 + scene.Encounter);
        }

        foreach (Artwork picture in generateArtwork is null ? [] : assets)
        {
            token.ThrowIfCancellationRequested();
            string path = Path.Combine(art, picture.File);
            if (File.Exists(path)) continue;
            progress?.Report($"Generating artwork: {picture.File}");
            byte[] bytes = await generateArtwork!(picture.Prompt, picture.Seed, token);
            using (var image = XImage.FromStream(new MemoryStream(bytes)))
                if (image.PixelWidth < 1 || image.PixelHeight < 1)
                    throw new InvalidOperationException("The art provider returned an empty image.");
            string temporary = path + ".part";
            await File.WriteAllBytesAsync(temporary, bytes, token);
            File.Move(temporary, path, true);
        }
        progress?.Report("Drawing the first chapter site map.");
        var landmarks = scenes.Where(scene => scene.Chapter == 1)
            .Select((scene, i) => new SiteLandmark(scene.Key, i == 0 ? "Approach" : $"Landmark {i + 1}",
                Required: true, GmMarker: scene.Name)).Take(12).ToArray();
        var routes = landmarks.Zip(landmarks.Skip(1), (from, to) => new SiteRoute(from.Id, to.Id)).ToArray();
        var maps = SiteMapExport.Write(new SiteMap("First Chapter Approach", landmarks[0].Id, landmarks, routes),
            Path.Combine(directory, "Maps"));
        var gmMap = maps.GameMaster with { Image = Path.GetRelativePath(directory, maps.GameMaster.Image) };
        var playerMap = maps.Player with { Image = Path.GetRelativePath(directory, maps.Player.Image) };
        var options = new PublicationOptions(generateArtwork is null ? null : Path.Combine("Art", cover.File), Pacing(adventure, scenes), new PlayerBrief(null, null, playerMap),
            generateArtwork is null ? null : scenes.Select((scene, i) =>
            new EncounterIllustration(scene.Chapter, scene.Encounter, Path.Combine("Art", pictures[i].File))).ToArray(),
            GameMasterMap: gmMap, AudioCues: cues.ToArray(), EmbeddedAudioFolder: "Audio",
            Portraits: generateArtwork is null ? null : portraits.Select(entry =>
                new SubjectPortrait(entry.Subject, Path.Combine("Art", entry.Art.File))).ToArray());
        string optionsPath = Path.Combine(directory, "publication.json");
        await File.WriteAllTextAsync(optionsPath, JsonSerializer.Serialize(options, json), token);
        progress?.Report("Building the GM PDF.");
        string pdf = Path.Combine(directory, "GM Module.pdf");
        var publication = PublicationOptions.Load(optionsPath);
        AdventurePdf.ExportGameMaster(adventure, pdf, publication);
        AdventurePdf.ExportPlayer(title, Path.Combine(directory, "Player Handout.pdf"), publication.Player);
        return pdf;
    }

    private static string[]? Pacing(JsonElement adventure, Scene[] scenes)
    {
        if (!adventure.TryGetProperty("targetMinutes", out var target)) return null;
        int minutes = target.GetInt32();
        int perScene = minutes / scenes.Length;
        int remainder = minutes % scenes.Length;
        return [$"Target table time: {minutes} minutes. The encounter timings are estimates.",
            .. scenes.Select((scene, i) => $"Chapter {scene.Chapter}, encounter {scene.Encounter} ({scene.Name}): {perScene + (i < remainder ? 1 : 0)} min.")];
    }

    private static (string Title, double Tone, double Rhythm) SoundFor(string context)
    {
        string text = context.ToLowerInvariant();
        if (text.Contains("bell") || text.Contains("toll")) return ("Distant toll", 108, 0);
        if (text.Contains("chain") || text.Contains("winch")) return ("Metal rattle", 190, 2.4);
        if (text.Contains("steps") || text.Contains("tracks")) return ("Footsteps", 48, 1.8);
        return ("Room ambience", 44, 0);
    }

    private static void WriteWave(string path, double tone, double rhythm, int seed)
    {
        const int rate = 24000;
        const int count = rate * 5;
        using (var writer = new BinaryWriter(File.Create(path + ".part")))
        {
            writer.Write("RIFF"u8); writer.Write(36 + count * 2);
            writer.Write("WAVEfmt "u8); writer.Write(16);
            writer.Write((short)1); writer.Write((short)1);
            writer.Write(rate); writer.Write(rate * 2);
            writer.Write((short)2); writer.Write((short)16);
            writer.Write("data"u8); writer.Write(count * 2);
            var random = new Random(seed);
            double noise = 0;
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / rate;
                noise = noise * .93 + (random.NextDouble() - .5) * .07;
                double envelope = Math.Min(1, t * 28) * Math.Min(1, (5 - t) * 2);
                double pulse = rhythm == 0 ? Math.Exp(-t * .65) : Math.Pow(Math.Max(0, Math.Sin(Math.Tau * t * rhythm)), 5);
                double sample = Math.Sin(Math.Tau * tone * t) * .35 + Math.Sin(Math.Tau * tone * 2.71 * t) * .13;
                writer.Write((short)(18000 * envelope * pulse * (sample + noise)));
            }
        }
        File.Move(path + ".part", path, true);
    }

    internal static string CastSubject(string character) => $"npc:{character}";

    internal static string CreatureSubject(JsonElement creature) =>
        $"creature:{Text(creature.GetProperty("statBlock"), "id")}:{Text(creature, "name")}";

    private static IEnumerable<JsonElement> Items(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var items) && items.ValueKind == JsonValueKind.Array
            ? items.EnumerateArray().ToArray() : [];

    private static string Text(JsonElement item, string key) =>
        item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";

    private sealed record Artwork(string File, string Prompt, int Seed);
    private sealed record Scene(int Chapter, int Encounter, string Name, string Setup, string ChapterName)
    {
        public string Key => $"chapter-{Chapter:00}-scene-{Encounter:00}";
    }
}


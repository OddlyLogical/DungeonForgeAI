using System.Security.Cryptography;
using System.Text.Json;
using MigraDoc.DocumentObjectModel;
using MigraDoc.Rendering;
using PdfSharp.Fonts;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace DungeonForge.Publishing;

public static class AdventurePdf
{
    private static readonly Color Ink = Color.FromRgb(39, 32, 30);
    private static readonly Color Wine = Color.FromRgb(111, 38, 42);
    private static readonly Color Bronze = Color.FromRgb(151, 100, 50);
    private static readonly Color Sand = Color.FromRgb(248, 239, 220);
    private static readonly Color Gray = Color.FromRgb(95, 81, 74);

    static AdventurePdf()
    {
        if (OperatingSystem.IsWindows()) GlobalFontSettings.UseWindowsFontsUnderWindows = true;
    }

    public static void ExportGameMaster(JsonElement adventure, string path, PublicationOptions? options = null)
    {
        var chapters = Items(adventure, "playableChapters").ToArray();
        if (chapters.Length == 0) throw new InvalidOperationException("Complete adventure generation before exporting the GM module.");

        var portraits = (options?.Portraits ?? []).ToDictionary(item => item.Subject, item => item.Image, StringComparer.Ordinal);
        var artwork = IndexArtwork(options?.EncounterIllustrations ?? [], chapters);
        var revisions = IndexRevisions(options?.EncounterRevisions ?? [], chapters);
        var cues = IndexAudioCues(options?.AudioCues ?? [], chapters);
        var attachments = ResolveEmbeddedSounds(options?.EmbeddedAudioFolder, cues.Values.SelectMany(group => group));
        var gallery = new IllustrationGallery();
        var title = Text(adventure, "title");
        var doc = Create(title, "Game master edition");
        var front = Page(doc, "GM EDITION");
        Eyebrow(front, "DUNGEONFORGE ADVENTURES");
        front.AddParagraph(title, "BookTitle");
        var party = adventure.GetProperty("party");
        front.AddParagraph($"GAME MASTER EDITION   |   {Text(party, "size")} CHARACTERS   |   LEVEL {Text(party, "level")}", "Kicker");
        Heading(front, "Story overview · GM spoilers");
        front.AddParagraph(Text(adventure, "synopsis"), "Lead");
        if (!string.IsNullOrWhiteSpace(options?.CoverImage))
        {
            string pathToImage = Path.GetFullPath(options.CoverImage);
            FitImage(front.AddImage(pathToImage), pathToImage, 6.9, 4.6);
            gallery.Caption(front.AddParagraph("", "ImageCaption"), pathToImage, title, "Cover");
        }

        Heading(front, "Contents");
        for (int i = 0; i < chapters.Length; i++)
        {
            Contents(front, $"{i + 1:00}  {Text(chapters[i], "chapter")}", $"chapter-{i + 1}");
            if (i == 0 && options?.GameMasterMap is { } contentsMap)
                Contents(front, contentsMap.Title, "gm-entrance-map");
        }
        Contents(front, "Cast, endings and rules credit", "reference");
        Contents(front, "GM walkthrough", "gm-walkthrough");

        for (int i = 0; i < chapters.Length; i++)
        {
            var chapter = chapters[i];
            var chapterRevisions = revisions.Values.Where(item => item.Chapter == i + 1).ToArray();
            var section = Page(doc, "GM EDITION");
            Eyebrow(section, $"CHAPTER {i + 1:00}");
            var header = section.AddParagraph(Text(chapter, "chapter"), "ChapterTitle");
            header.AddBookmark($"chapter-{i + 1}");
            Label(section, "Objective", Text(chapter, "objective"));
            if (i == 0 && options?.GameMasterMap is { } chapterMap)
                Contents(section, chapterMap.Title, "gm-entrance-map");
            Callout(section, "READ ALOUD", Text(chapter, "readAloud"));
            if (Text(chapter, "directDisclosure") is { Length: > 0 } disclosure)
                Callout(section, "TELL THE PLAYERS", disclosure);

            if (Items(chapter, "carryover").Any())
            {
                Heading(section, "Earlier choices");
                foreach (var item in Items(chapter, "carryover"))
                {
                    string id = Text(item, "choiceId");
                    var authored = chapterRevisions.SelectMany(revision => revision.CarryoverOverrides ?? []).SingleOrDefault(note => note.Label == id);
                    Label(section, id, authored?.Text ?? Text(item, "effect"));
                }
            }

            var encounters = Items(chapter, "encounters").ToArray();
            var mechanics = Items(chapter.GetProperty("mechanics"), "encounters").ToArray();
            if (encounters.Length != mechanics.Length) throw new InvalidOperationException("A chapter is missing encounter mechanics.");
            for (int encounter = 0; encounter < encounters.Length; encounter++)
                Encounter(section, encounters[encounter], mechanics[encounter], encounter + 1,
                    artwork.GetValueOrDefault((i + 1, encounter + 1)), revisions.GetValueOrDefault((i + 1, encounter + 1)),
                    cues.GetValueOrDefault((i + 1, encounter + 1)) ?? [], attachments.Count > 0, portraits,
                    gallery, i + 1,
                    chapter.TryGetProperty("playtest", out var playtest) ? Items(playtest, "notes")
                        .Where(note => note.GetProperty("encounter").GetInt32() == encounter + 1).ToArray() : []);

            var treasure = Items(chapter, "treasure").ToArray();
            if (treasure.Length > 0)
            {
                Heading(section, "Treasure and rewards");
                foreach (var reward in treasure)
                    Label(section, Text(reward, "name"),
                        $"{Text(reward, "location")}. {Text(reward, "howToGet")} {Text(reward, "use")}");
            }
            Heading(section, "Clues and deductions");
            foreach (var clue in Items(chapter, "clues"))
                Label(section, $"{Text(clue, "id")} · {Text(clue, "location")}", Text(clue, "observation"));
            foreach (var step in Items(chapter, "deductions"))
            {
                string id = Text(step, "id");
                var authored = chapterRevisions.SelectMany(revision => revision.DeductionOverrides ?? []).SingleOrDefault(note => note.Label == id);
                Label(section, $"{id} · {Join(step, "requires", " + ")}", authored?.Text ?? Text(step, "inference"));
            }

            var answer = chapterRevisions.Select(item => item.ChapterAnswer).SingleOrDefault(text => text is not null);
            Callout(section, "GM ANSWER", answer ?? Text(chapter, "gmAnswer"));

            Heading(section, "Choices and consequences");
            foreach (var choice in Items(chapter, "choices"))
            {
                string id = Text(choice, "id");
                var revision = chapterRevisions.FirstOrDefault(item => item.ChoiceId == id);
                Label(section, $"{id} · {Text(choice, "approach")}", revision?.ChoiceConsequence ?? Text(choice, "consequence"));
            }
            var fallback = chapterRevisions.Select(item => item.ChapterFallback).SingleOrDefault(text => text is not null);
            Label(section, "Fallback", fallback ?? Text(chapter, "fallback"));
            if (i + 1 < chapters.Length) Label(section, "Transition", Text(chapter, "transition"));
            if (i == 0 && options?.GameMasterMap is { } map)
            {
                var mapPage = Page(doc, "GM EDITION");
                Eyebrow(mapPage, "CHAPTER 01 · GM MAP");
                mapPage.AddParagraph(map.Title, "ChapterTitle").AddBookmark("gm-entrance-map");
                MapBody(mapPage, map, gallery: gallery);
            }
        }

        var reference = doc.LastSection;
        reference.AddParagraph("REFERENCE", "Kicker").Format.SpaceBefore = Unit.FromPoint(15);
        reference.AddParagraph("Cast and endings", "ChapterTitle").AddBookmark("reference");
        Heading(reference, "Cast and world");
        Label(reference, "Central conflict", Text(adventure, "centralConflict"));
        foreach (var entry in Items(adventure, "characters"))
        {
            string character = entry.GetString() ?? "";
            if (portraits.TryGetValue(AdventurePackage.CastSubject(character), out string? portrait))
            {
                var imageParagraph = reference.AddParagraph();
                var caption = reference.AddParagraph("", "ImageCaption");
                string name = character.Split([" - ", " — ", ": "], 2, StringSplitOptions.TrimEntries)[0];
                FitImage(imageParagraph.AddImage(portrait), portrait, 2.1, 2.1);
                imageParagraph.Format.KeepWithNext = true;
                gallery.Caption(caption, portrait, name, $"Cast: {name}");
                caption.Format.KeepWithNext = true;
            }
            reference.AddParagraph(character);
        }
        foreach (var entry in Items(adventure, "worldFacts"))
            reference.AddParagraph(entry.GetString() ?? "");
        Heading(reference, "Endings");
        foreach (var ending in Items(adventure, "endings")) reference.AddParagraph(ending.GetString() ?? "");
        if (options?.GameMasterNotes is { Length: > 0 } notes)
        {
            Heading(reference, "GM notes");
            foreach (var note in notes) reference.AddParagraph(note);
        }
        Heading(reference, "Rules credit");
        var rules = adventure.GetProperty("rulesReference");
        Label(reference, Text(rules, "source"), $"{Text(rules, "author")} · {Text(rules, "sourceUrl")}");
        Label(reference, Text(rules, "license"), Text(rules, "licenseUrl"));
        reference.AddParagraph(Text(rules, "adaptation"));
        if (gallery.HasImages)
        {
            Contents(front, "Illustration Gallery", "illustration-gallery");
            gallery.Publish(doc);
        }
        AddWalkthrough(doc, adventure, chapters, revisions, options?.GameMasterMap is not null);
        Save(doc, path, attachments);
    }

    private static void AddWalkthrough(Document document, JsonElement adventure, JsonElement[] chapters,
        IReadOnlyDictionary<(int Chapter, int Encounter), EncounterRevision> revisions, bool hasMap)
    {
        var section = Page(document, "GM EDITION");
        Eyebrow(section, "ADDENDUM");
        section.AddParagraph("GM walkthrough", "ChapterTitle").AddBookmark("gm-walkthrough");
        Label(section, "Background", Text(adventure, "centralConflict"));
        Callout(section, "OPENING READ-ALOUD", Text(chapters[0], "readAloud"));
        Label(section, "Before the first choice", "Introduce the person asking for help, give the party a reason to act, and explain what delay could cost.");
        if (adventure.TryGetProperty("targetMinutes", out var duration))
            Label(section, "Target play time", $"{duration.GetInt32()} minutes for the whole adventure.");
        Label(section, "If time runs short", "Shorten optional detours. Keep the clues, the consequence of failure, and the ending choice.");
        if (hasMap) Contents(section, "First chapter GM map", "gm-entrance-map");

        for (int i = 0; i < chapters.Length; i++)
        {
            int number = i + 1;
            var chapter = chapters[i];
            var chapterRevisions = revisions.Values.Where(revision => revision.Chapter == number).ToArray();
            Heading(section, $"{number:00}  {Text(chapter, "chapter")}");
            Contents(section, "Chapter details and creature stat blocks", $"chapter-{number}");
            Label(section, "Goal", Text(chapter, "objective"));
            Label(section, "What is happening", chapterRevisions.Select(revision => revision.ChapterAnswer)
                .SingleOrDefault(text => text is not null) ?? Text(chapter, "gmAnswer"));

            foreach (var clue in Items(chapter, "clues"))
                Label(section, $"Clue {Text(clue, "id")} at {Text(clue, "location")}", Text(clue, "observation"));
            foreach (var deduction in Items(chapter, "deductions"))
            {
                string id = Text(deduction, "id");
                var note = chapterRevisions.SelectMany(revision => revision.DeductionOverrides ?? [])
                    .SingleOrDefault(item => item.Label == id);
                Label(section, $"Deduction {id}", note?.Text ?? Text(deduction, "inference"));
            }
            Label(section, "If the group stalls", chapterRevisions.Select(revision => revision.ChapterFallback)
                .SingleOrDefault(text => text is not null) ?? Text(chapter, "fallback"));

            var scenes = Items(chapter, "encounters").ToArray();
            var mechanics = Items(chapter.GetProperty("mechanics"), "encounters").ToArray();
            var playtestNotes = chapter.TryGetProperty("playtest", out var test) ? Items(test, "notes").ToArray() : [];
            for (int e = 0; e < scenes.Length; e++)
            {
                var revision = revisions.GetValueOrDefault((number, e + 1));
                Label(section, $"Encounter {e + 1} at {Text(scenes[e], "location")}",
                    revision?.Resolution ?? Text(mechanics[e], "resolution"));
                Label(section, "If the attempt fails", revision?.Fallback ?? Text(mechanics[e], "failForward"));
                foreach (var note in playtestNotes.Where(note => note.GetProperty("encounter").GetInt32() == e + 1))
                    Label(section, "Playtest tip", Text(note, "text"));
            }

            foreach (var choice in Items(chapter, "choices"))
            {
                var revision = chapterRevisions.FirstOrDefault(item => item.ChoiceId == Text(choice, "id"));
                Label(section, Text(choice, "approach"), revision?.ChoiceConsequence ?? Text(choice, "consequence"));
            }
            if (number < chapters.Length) Label(section, "Next scene", Text(chapter, "transition"));
        }

        Heading(section, "Close the adventure");
        foreach (var ending in Items(adventure, "endings"))
            section.AddParagraph(ending.GetString() ?? "");
    }

    public static void ExportPlayer(string title, string path, PlayerBrief? brief = null)
    {
        var doc = Create(title, "Player handout");
        var section = Page(doc, "PLAYER HANDOUT");
        Eyebrow(section, "PLAYER HANDOUT");
        section.AddParagraph(title, "BookTitle");
        if (!string.IsNullOrWhiteSpace(brief?.Opening)) section.AddParagraph(brief.Opening, "Lead");

        if (brief?.Observations is { Length: > 0 } observations)
        {
            Heading(section, "What you can see");
            foreach (var observation in observations) Label(section, observation.Place, observation.Text);
        }
        if (brief?.Map is { } map)
        {
            Heading(section, map.Title);
            MapBody(section, map, maximumHeight: 4.05);
        }
        Heading(section, "Party notes");
        for (int i = 0; i < (brief?.Map is null ? 8 : 2); i++)
        {
            var line = section.AddParagraph(" ");
            line.Format.SpaceBefore = Unit.FromPoint(12);
            line.Format.SpaceAfter = Unit.FromPoint(0);
            line.Format.Borders.Bottom.Color = Color.FromRgb(197, 177, 157);
            line.Format.Borders.Bottom.Width = Unit.FromPoint(0.45);
        }
        Save(doc, path);
    }

    private static void MapBody(Section section, PublicationMap map, double maximumHeight = 4.4,
        IllustrationGallery? gallery = null)
    {
        FitImage(section.AddImage(map.Image), map.Image, 6.9, maximumHeight);
        var caption = section.AddParagraph("", "ImageCaption");
        if (gallery is null) caption.AddText(map.Title);
        else gallery.Caption(caption, map.Image, map.Title, "GM map");
        if (map.Keys is not { Length: > 0 } keys) return;
        Heading(section, "Map key");
        foreach (var key in keys) Label(section, $"{key.Marker} · {key.Name}", key.Description);
    }

    private static void Encounter(Section section, JsonElement scene, JsonElement rules, int number, string? artwork, EncounterRevision? revision,
        IEnumerable<EncounterAudioCue> cues, bool embeddedAudio, IReadOnlyDictionary<string, string> portraits,
        IllustrationGallery gallery, int chapterNumber, IEnumerable<JsonElement> playtestNotes)
    {
        Heading(section, $"Encounter {number} · {Text(scene, "location")}");
        section.AddParagraph(Text(scene, "obstacle"));
        foreach (var cue in cues)
            Callout(section, $"SOUND CUE · {cue.Title}", embeddedAudio
                ? $"{cue.Trigger}  Open {cue.FileName} in Attachments."
                : $"{cue.Trigger}  Audio/{cue.FileName}");
        if (revision?.Opening is { } opening) Callout(section, "READ ALOUD", opening);
        Label(section, "Stakes", revision?.Stakes ?? Text(scene, "stakes"));
        Label(section, "Resolution", revision?.Resolution ?? Text(rules, "resolution"));
        Label(section, "Keep play moving", revision?.Fallback ?? Text(rules, "failForward"));
        if (Text(rules, "combatXp") != "0")
            Label(section, "Combat budget", $"{Text(rules, "combatXp")} XP · {Text(rules, "combatBudgetBand")}");
        foreach (var note in playtestNotes)
            Label(section, "GM playtest note", Text(note, "text"));
        string artworkSource = $"Chapter {chapterNumber}, encounter {number}";
        var creatures = Items(rules, "creatures").ToArray();
        bool useSceneArtForCreature = artwork is not null && creatures.Length > 0 &&
            !portraits.ContainsKey(AdventurePackage.CreatureSubject(creatures[0]));
        if (artwork is not null && !useSceneArtForCreature)
        {
            FitImage(section.AddImage(artwork), artwork, 4.35, 3.5);
            gallery.Caption(section.AddParagraph("", "ImageCaption"), artwork, Text(scene, "location"), artworkSource);
        }
        for (int i = 0; i < creatures.Length; i++)
        {
            var creature = creatures[i];
            string? portrait = portraits.GetValueOrDefault(AdventurePackage.CreatureSubject(creature));
            if (i == 0 && useSceneArtForCreature) portrait = artwork;
            if (portrait is null) StatBlock(section.AddParagraph("", "Creature"), creature);
            else IllustratedStatBlock(section, creature, portrait,
                i == 0 && useSceneArtForCreature ? Text(scene, "location") : Text(creature, "name"),
                artworkSource, gallery);
        }
        if (revision?.Notes is { Length: > 0 } notes)
        {
            Heading(section, "Running the encounter");
            foreach (var note in notes) Label(section, note.Label, note.Text, keepTogether: true);
        }
        foreach (var roll in revision?.ReplaceRolls == true ? [] : Items(rules, "rolls"))
        {
            string proficiency = Text(roll, "proficiency");
            string skill = Text(roll, "kind") == "check" && proficiency != "none" ? $" ({proficiency})" : "";
            Outcome(section, $"DC {Text(roll, "dc")} {Text(roll, "ability")}{skill} {Text(roll, "kind")}",
                Text(roll, "trigger"), Text(roll, "success"), Text(roll, "failure"));
        }
        foreach (var hazard in Items(rules, "hazards"))
        {
            Label(section, "Hazard", Text(hazard, "trigger"));
            Label(section, $"DC {Text(hazard, "saveDc")} {Text(hazard, "saveAbility")} save",
                $"{Text(hazard, "damageDice")} {Text(hazard, "damageType")} damage.");
            Label(section, "Success", Text(hazard, "onSuccess"));
            Label(section, "Failure", Text(hazard, "onFailure"));
        }
    }

    private static void Outcome(Section section, string label, string trigger, string success, string failure)
    {
        var paragraph = section.AddParagraph();
        paragraph.Format.KeepTogether = true;
        paragraph.AddFormattedText(label, TextFormat.Bold);
        paragraph.AddText($"  {trigger}");
        paragraph.AddLineBreak();
        paragraph.AddFormattedText("Success  ", TextFormat.Bold);
        paragraph.AddText(success);
        paragraph.AddLineBreak();
        paragraph.AddFormattedText("Failure  ", TextFormat.Bold);
        paragraph.AddText(failure);
    }

    private static Dictionary<(int Chapter, int Encounter), List<EncounterAudioCue>> IndexAudioCues(
        IEnumerable<EncounterAudioCue> entries, JsonElement[] chapters)
    {
        var result = new Dictionary<(int, int), List<EncounterAudioCue>>();
        foreach (var cue in entries)
        {
            if (cue.Chapter < 1 || cue.Chapter > chapters.Length || cue.Encounter < 1 ||
                cue.Encounter > Items(chapters[cue.Chapter - 1], "encounters").Count())
                throw new InvalidOperationException($"Audio cue points to missing chapter {cue.Chapter}, encounter {cue.Encounter}.");
            if (string.IsNullOrWhiteSpace(cue.Title) || string.IsNullOrWhiteSpace(cue.Trigger) ||
                string.IsNullOrWhiteSpace(cue.FileName) || cue.FileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                !string.Equals(Path.GetFileName(cue.FileName), cue.FileName, StringComparison.Ordinal) ||
                Path.GetExtension(cue.FileName).ToLowerInvariant() is not (".wav" or ".mp3"))
                throw new InvalidOperationException("Audio cues need a title, a trigger and a plain WAV or MP3 filename.");
            var key = (cue.Chapter, cue.Encounter);
            if (!result.TryGetValue(key, out var cues))
                result[key] = cues = [];
            cues.Add(cue);
        }
        return result;
    }

    private static Dictionary<(int Chapter, int Encounter), EncounterRevision> IndexRevisions(
        IEnumerable<EncounterRevision> entries, JsonElement[] chapters)
    {
        var result = new Dictionary<(int, int), EncounterRevision>();
        var choices = new HashSet<(int, string)>();
        foreach (var entry in entries)
        {
            if (entry.Chapter < 1 || entry.Chapter > chapters.Length || entry.Encounter < 1 ||
                entry.Encounter > Items(chapters[entry.Chapter - 1], "encounters").Count())
                throw new InvalidOperationException($"GM revision points to missing chapter {entry.Chapter}, encounter {entry.Encounter}.");
            if (!result.TryAdd((entry.Chapter, entry.Encounter), entry))
                throw new InvalidOperationException($"Duplicate GM revision for chapter {entry.Chapter}, encounter {entry.Encounter}.");
            if (entry.ChoiceId is { } id && (!choices.Add((entry.Chapter, id)) ||
                !Items(chapters[entry.Chapter - 1], "choices").Any(choice => Text(choice, "id") == id)
                || string.IsNullOrWhiteSpace(entry.ChoiceConsequence)))
                throw new InvalidOperationException($"Invalid or duplicate revision of choice {id} in chapter {entry.Chapter}.");
        }
        return result;
    }

    private static Dictionary<(int Chapter, int Encounter), string> IndexArtwork(
        IEnumerable<EncounterIllustration> illustrations, JsonElement[] chapters)
    {
        var indexed = new Dictionary<(int, int), string>();
        foreach (var item in illustrations)
        {
            if (item.Chapter < 1 || item.Chapter > chapters.Length || item.Encounter < 1 ||
                item.Encounter > Items(chapters[item.Chapter - 1], "encounters").Count())
                throw new InvalidOperationException($"Illustration points to missing chapter {item.Chapter}, encounter {item.Encounter}.");
            if (!indexed.TryAdd((item.Chapter, item.Encounter), item.Image))
                throw new InvalidOperationException($"Only one illustration can be assigned to chapter {item.Chapter}, encounter {item.Encounter}.");
        }
        return indexed;
    }

    private static void IllustratedStatBlock(Section section, JsonElement creature, string artwork, string caption,
        string source, IllustrationGallery gallery)
    {
        var table = section.AddTable();
        table.Rows.LeftIndent = Unit.FromInch(0);
        table.AddColumn(Unit.FromInch(2.45)).LeftPadding = Unit.FromPoint(0);
        table.AddColumn(Unit.FromInch(0.2));
        var stats = table.AddColumn(Unit.FromInch(4.25));
        stats.LeftPadding = Unit.FromPoint(9);
        stats.RightPadding = Unit.FromPoint(9);

        var row = table.AddRow();
        row.TopPadding = Unit.FromPoint(5);
        row.BottomPadding = Unit.FromPoint(5);
        FitImage(row.Cells[0].AddImage(artwork), artwork, 2.45, 3.7);
        var label = row.Cells[0].AddParagraph();
        label.Style = "ImageCaption";
        gallery.Caption(label, artwork, caption, source);
        row.Cells[2].Shading.Color = Sand;
        var paragraph = row.Cells[2].AddParagraph();
        paragraph.Style = "CreatureInline";
        StatBlock(paragraph, creature);
    }

    private sealed class IllustrationGallery
    {
        private readonly Dictionary<string, Entry> entriesByHash = new(StringComparer.Ordinal);
        private readonly List<Entry> entries = [];
        private int useCount;

        internal bool HasImages => entries.Count != 0;

        internal void Caption(Paragraph captionParagraph, string path, string caption, string source)
        {
            using var imageFile = File.OpenRead(path);
            string hash = Convert.ToHexString(SHA256.HashData(imageFile));
            if (!entriesByHash.TryGetValue(hash, out var entry))
            {
                entry = new Entry(path, caption, $"gallery-image-{entries.Count + 1}");
                entriesByHash.Add(hash, entry);
                entries.Add(entry);
            }

            string returnBookmark = $"gallery-source-{++useCount}";
            entry.Sources.Add((source, returnBookmark));
            captionParagraph.AddBookmark(returnBookmark);
            captionParagraph.AddText(caption + "  ");
            captionParagraph.AddHyperlink(entry.Bookmark).AddText("Full-page view");
        }

        internal void Publish(Document doc)
        {
            var index = Page(doc, "GM EDITION");
            index.AddParagraph("Illustration Gallery", "ChapterTitle").AddBookmark("illustration-gallery");
            foreach (var entry in entries)
                Contents(index, entry.Caption, entry.Bookmark);

            foreach (var entry in entries)
            {
                var page = Page(doc, "ILLUSTRATION GALLERY");
                var caption = page.AddParagraph(entry.Caption, "ImageCaption");
                caption.AddBookmark(entry.Bookmark);
                var links = page.AddParagraph("", "ImageCaption");
                links.AddHyperlink("illustration-gallery").AddText("Gallery");
                foreach (var source in entry.Sources)
                {
                    links.AddText("   ");
                    links.AddHyperlink(source.Bookmark).AddText($"Back to {source.Label}");
                }
                var art = page.AddParagraph();
                art.Format.Alignment = ParagraphAlignment.Center;
                FitImage(art.AddImage(entry.Path), entry.Path, 6.9, 7.8);
            }
        }

        private sealed record Entry(string Path, string Caption, string Bookmark)
        {
            internal List<(string Label, string Bookmark)> Sources { get; } = [];
        }
    }

    private static void FitImage(MigraDoc.DocumentObjectModel.Shapes.Image target, string source, double width, double height)
    {
        using var picture = XImage.FromFile(source);
        double ratio = (double)picture.PixelWidth / picture.PixelHeight;
        target.Width = Unit.FromInch(Math.Min(width, height * ratio));
        target.Height = Unit.FromInch(target.Width.Inch / ratio);
        target.LockAspectRatio = true;
    }

    private static void StatBlock(Paragraph block, JsonElement creature)
    {
        var stat = creature.GetProperty("statBlock");
        block.AddFormattedText($"{Text(creature, "count")} × {Text(creature, "name")}", TextFormat.Bold);
        block.AddLineBreak();
        block.AddText($"{Text(stat, "name")} profile · {Text(stat, "type")} · CR {Text(stat, "cr")}");
        block.AddLineBreak();
        block.AddText($"AC {Text(stat, "ac")}   HP {Text(stat, "hp")} ({Text(stat, "hitDice")})   Initiative {Text(stat, "initiative")}   Speed {Text(stat, "speedFeet")} ft.");
        block.AddLineBreak();
        string[] abilities = ["STR", "DEX", "CON", "INT", "WIS", "CHA"];
        var scores = Items(stat, "abilityScores").Select(value => value.GetInt32());
        block.AddText(string.Join("   ", abilities.Zip(scores, (ability, score) =>
            $"{ability} {score} ({Math.Floor((score - 10) / 2.0):+0;-0;0})")));
        block.AddLineBreak();
        var saves = Items(stat, "saves").Select(value => value.GetInt32());
        block.AddText("Saves " + string.Join("   ", abilities.Zip(saves, (ability, save) => $"{ability} {save:+0;-0;0}")));
        foreach (string key in new[] { "movement", "skills", "senses", "languages" })
            if (Text(stat, key) is { Length: > 0 } value) { block.AddLineBreak(); block.AddText(value); }
        foreach (var rule in Items(stat, "defenses").Concat(Items(stat, "actions")))
        {
            block.AddLineBreak();
            block.AddText(rule.GetString() ?? "");
        }
    }

    private static Document Create(string title, string subject)
    {
        var doc = new Document();
        doc.Info.Title = title;
        doc.Info.Subject = subject;
        var normal = doc.Styles["Normal"]!;
        normal.Font.Name = "Times New Roman";
        normal.Font.Size = 11;
        normal.Font.Color = Ink;
        normal.ParagraphFormat.SpaceAfter = 4;
        normal.ParagraphFormat.WidowControl = true;
        Style(doc, "BookTitle", 38, Wine, true, 2, 12);
        Style(doc, "ChapterTitle", 31, Wine, true, 1, 15);
        Style(doc, "Kicker", 9, Bronze, true, 0, 12, "Arial");
        Style(doc, "Lead", 12, Ink, false, 10, 9);
        Style(doc, "Subhead", 16, Wine, true, 10, 4);
        Style(doc, "Box", 11, Ink, false, 4, 8);
        Style(doc, "Creature", 10, Wine, false, 5, 8);
        Style(doc, "ImageCaption", 9, Gray, false, 2, 6);
        Style(doc, "CreatureInline", 9, Wine, false, 3, 3);
        Style(doc, "TOC", 12, Wine, true, 0, 5);
        Style(doc, "Folio", 8, Gray, false, 0, 0, "Arial");
        foreach (string name in new[] { "Box", "Creature" })
        {
            var format = doc.Styles[name]!.ParagraphFormat;
            format.Shading.Color = Sand;
            format.LeftIndent = Unit.FromPoint(9);
            format.RightIndent = Unit.FromPoint(9);
            format.Borders.Distance = Unit.FromPoint(5);
            format.Borders.Left.Width = Unit.FromPoint(1.25);
            format.Borders.Left.Color = Bronze;
            format.KeepTogether = true;
        }
        return doc;
    }

    private static void Style(Document doc, string name, int size, Color color, bool bold, int before, int after, string font = "Times New Roman")
    {
        var style = doc.Styles.AddStyle(name, "Normal");
        style.Font.Name = font;
        style.Font.Size = size;
        style.Font.Color = color;
        style.Font.Bold = bold;
        style.ParagraphFormat.SpaceBefore = before;
        style.ParagraphFormat.SpaceAfter = after;
        style.ParagraphFormat.KeepWithNext = name is "Kicker" or "Subhead" or "ChapterTitle" or "BookTitle";
    }

    private static Section Page(Document doc, string audience)
    {
        var section = doc.AddSection();
        section.PageSetup.PageFormat = PageFormat.Letter;
        section.PageSetup.LeftMargin = Unit.FromInch(0.8);
        section.PageSetup.RightMargin = Unit.FromInch(0.8);
        section.PageSetup.TopMargin = Unit.FromInch(0.7);
        section.PageSetup.BottomMargin = Unit.FromInch(0.7);
        section.PageSetup.FooterDistance = Unit.FromInch(0.4);
        var footer = section.Footers.Primary.AddParagraph();
        footer.Style = "Folio";
        footer.Format.Borders.Top.Color = Bronze;
        footer.Format.Borders.Top.Width = Unit.FromPoint(0.5);
        footer.Format.Borders.Distance = Unit.FromPoint(5);
        footer.Format.AddTabStop(Unit.FromInch(6.9), TabAlignment.Right);
        footer.AddText($"DUNGEONFORGE   /   {audience}");
        footer.AddTab();
        footer.AddPageField();
        return section;
    }

    private static void Contents(Section section, string label, string bookmark)
    {
        var line = section.AddParagraph("", "TOC");
        line.Format.AddTabStop(Unit.FromInch(6.9), TabAlignment.Right, TabLeader.Dots);
        line.AddHyperlink(bookmark).AddText(label);
        line.AddTab();
        line.AddPageRefField(bookmark);
    }

    private static void Eyebrow(Section section, string text) => section.AddParagraph(text, "Kicker");
    private static void Heading(Section section, string text) => section.AddParagraph(text, "Subhead");

    private static void Callout(Section section, string title, string content)
    {
        if (content.Length == 0) return;
        var paragraph = section.AddParagraph("", "Box");
        paragraph.AddFormattedText(title, TextFormat.Bold);
        paragraph.AddLineBreak();
        paragraph.AddText(content);
    }

    private static void Label(Section section, string label, string value, bool keepTogether = false)
    {
        if (value.Length == 0) return;
        var line = section.AddParagraph();
        line.Format.KeepTogether = keepTogether;
        line.AddFormattedText(label, TextFormat.Bold);
        line.AddText($"  {value}");
    }

    private static IEnumerable<JsonElement> Items(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];

    private static string Text(JsonElement parent, string name) =>
        parent.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : "";

    private static string Join(JsonElement parent, string name, string separator) =>
        string.Join(separator, Items(parent, name).Select(value => value.ToString()));

    private static Dictionary<string, string> ResolveEmbeddedSounds(string? folder, IEnumerable<EncounterAudioCue> cues)
    {
        if (string.IsNullOrWhiteSpace(folder)) return [];

        var paths = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string file in cues.Select(cue => cue.FileName).Distinct(StringComparer.Ordinal))
        {
            string source = Path.Combine(folder, file);
            if (!File.Exists(source))
                throw new FileNotFoundException($"Cannot embed {file}. Check the configured audio folder.", source);
            paths.Add(file, source);
        }
        return paths;
    }

    private static void Save(Document document, string path, IReadOnlyDictionary<string, string>? attachments = null)
    {
        var renderer = new PdfDocumentRenderer { Document = document };
        renderer.RenderDocument();
        using var pdf = renderer.PdfDocument;
        if (attachments is { Count: > 0 })
        {
            pdf.Version = Math.Max(pdf.Version, 16);
            pdf.PageMode = PdfPageMode.UseAttachments;
            foreach (var (name, source) in attachments) pdf.AddEmbeddedFile(name, source);
        }
        string target = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(target)!, $".dungeonforge-{Guid.NewGuid():N}.pdf");
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                pdf.Save(stream, false);
            File.Move(temporary, target, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}




using System.Text.Json;
using DungeonForge.AI.Contracts;
using DungeonForge.AI.Http;
using DungeonForge.AI.Plugins;
using DungeonForge.Core;
using DungeonForge.Orchestration;
using DungeonForge.Persistence;
using DungeonForge.Publishing;
using Microsoft.Extensions.Logging.Abstractions;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: <database> start <ollama|compatible> <endpoint> <model> <concept-count> <seed-file> [<lower-challenge> <upper-challenge> [<party-level> <party-size>]] | start-package <folder> <minutes> <kind> <endpoint> <model> <concept-count> <seed-file> [challenge and party bounds] [--no-art] | package <id> <folder> [--no-art] | resume <id> | export <id> <gm|player> <pdf-path> [publication.json] | map <site.json> <folder> | list | models <kind> <endpoint>");
    return 2;
}

using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };
var token = cancel.Token;
try
{
    var registry = new ProviderRegistry([new HttpProviderFactory("ollama"), new HttpProviderFactory("compatible"), .. ApprovedPluginLoader.LoadConfigured()]);
    if (args is [_, "models", var discoveryKind, var discoveryEndpoint])
    {
        var settings = AdventureRunner.LocalSettings(new("local", discoveryKind, discoveryEndpoint, ""));
        foreach (var model in await registry.Resolve(settings).DiscoverAsync(token))
            Console.WriteLine($"{model.Id}  {model.SizeBytes?.ToString() ?? "unknown size"}");
        return 0;
    }

    if (args is [_, "map", var siteFile, var mapFolder])
    {
        var site = JsonSerializer.Deserialize<SiteMap>(await File.ReadAllTextAsync(siteFile, token),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? throw new JsonException("Empty site map.");
        var maps = SiteMapExport.Write(site, mapFolder);
        Console.WriteLine(maps.GameMaster.Image);
        Console.WriteLine(maps.Player.Image);
        return 0;
    }

    var store = new SqliteAdventureStore(args[0]);
    if (args is [_, "export", var exportId, var audience, var path, .. var extras] &&
        audience is "gm" or "player" && extras.Length <= 1)
    {
        var options = extras.Length == 1 ? PublicationOptions.Load(extras[0]) : null;
        if (audience == "gm")
        {
            var source = await AdventureRunner.LoadPublishedSourceAsync(store, Guid.Parse(exportId), token);
            AdventurePdf.ExportGameMaster(source, path, options);
        }
        else
        {
            var saved = await store.FindAsync(Guid.Parse(exportId), token) ?? throw new KeyNotFoundException("Adventure not found.");
            string title = saved.Title;
            var checkpoints = await store.CheckpointsAsync(saved.Id, token);
            var outline = checkpoints.GetValueOrDefault("continuity-repair")?.Artifact ?? checkpoints.GetValueOrDefault("revision")?.Artifact;
            if (outline is { } draft && draft.TryGetProperty("title", out var authoredTitle)) title = authoredTitle.GetString() ?? title;
            AdventurePdf.ExportPlayer(title, path, options?.Player);
        }
        return 0;
    }
    using var resources = new SequentialResourceManager();
    var runner = new AdventureRunner(store, registry, resources, NullLogger<AdventureRunner>.Instance,
        Path.Combine(AppContext.BaseDirectory, "prompts"));
    Guid id;
    int? target = null;
    string? packageRoot = null;
    bool includeArtwork = true;
    if ((args[1] is "start-package" or "package") && args[^1] == "--no-art")
    {
        includeArtwork = false;
        args = args[..^1];
    }
    if (args is [var db, "start-package", var directory, var duration, .. var startArguments])
    {
        if (!int.TryParse(duration, out int minutes))
            throw new ArgumentException("Enter target duration in whole minutes.");
        target = minutes;
        packageRoot = directory;
        args = [db, "start", .. startArguments];
    }
    switch (args)
    {
        case [_, "start", var kind, var endpoint, var model, var count, var seedFile, .. var bounds]:
            if (!int.TryParse(count, out int concepts) || concepts is < 1 or > 10)
                throw new ArgumentException("Choose between 1 and 10 concepts.");
            int lower = 3, upper = 7, partyLevel = 3, partySize = 4;
            if (bounds.Length != 0 && (bounds.Length is not (2 or 4) || !int.TryParse(bounds[0], out lower) || !int.TryParse(bounds[1], out upper)))
                throw new ArgumentException("Specify both challenge bounds as whole numbers.");
            if (bounds.Length == 4 && (!int.TryParse(bounds[2], out partyLevel) || !int.TryParse(bounds[3], out partySize)))
                throw new ArgumentException("Specify party level and party size as whole numbers.");
            var assignment = new ModelAssignment(kind, kind, endpoint, model, kind == "ollama" ? 8192 : 0,
                ReasoningEffort: Environment.GetEnvironmentVariable("DUNGEONFORGE_REASONING_EFFORT"));
            _ = registry.Resolve(AdventureRunner.LocalSettings(assignment));
            var adventure = new Adventure(Guid.NewGuid(), "Untitled adventure",
                CreativeSeed.Parse(await File.ReadAllTextAsync(seedFile, token)), assignment, concepts, DateTimeOffset.UtcNow, MinimumChallenge: lower, MaximumChallenge: upper,
                PartyLevel: partyLevel, PartySize: partySize, TargetMinutes: target);
            adventure.ValidateChallengeRange();
            adventure.ValidateParty();
            await store.SaveAsync(adventure, token);
            id = adventure.Id;
            break;
        case [_, "package", var packageId, var folder]:
            id = Guid.Parse(packageId);
            packageRoot = folder;
            break;
        case [_, "resume", var runId]:
            id = Guid.Parse(runId);
            break;
        case [_, "list"]:
            foreach (var item in await store.ListAsync(token)) Console.WriteLine($"{item.Id}  {item.Title}  {item.Created.LocalDateTime:g}");
            return 0;
        default:
            throw new ArgumentException("Invalid command or arguments.");
    }

    Console.Error.WriteLine($"Adventure {id}");
    var result = await runner.RunAsync(id, new ConsoleProgress(), token, playtest: packageRoot is not null);
    if (packageRoot is not null)
    {
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
        ComfyArtwork? art = null;
        string pdf = await AdventurePackage.BuildAsync(id, result, packageRoot,
            includeArtwork ? (brief, seed, ct) => (art ??= ComfyArtwork.FromConfiguration(client)).GenerateAsync(brief, seed, ct) : null,
            new PackageProgress(), token);
        Console.WriteLine(pdf);
    }
    else Console.WriteLine(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    return 0;
}
catch (OperationCanceledException) when (token.IsCancellationRequested)
{
    Console.Error.WriteLine("Paused.");
    return 130;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

sealed class ConsoleProgress : IProgress<GenerationProgress>
{
    public void Report(GenerationProgress value) =>
        Console.Error.WriteLine($"[{value.Completed}/{value.Total}] {value.TaskId} · {value.Model ?? "local"} · {value.Message}");
}

sealed class PackageProgress : IProgress<string>
{
    public void Report(string message) => Console.Error.WriteLine(message);
}

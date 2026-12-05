using System.Net;
using System.Text;
using System.Text.Json;
using DungeonForge.AI.Contracts;
using DungeonForge.AI.Http;
using DungeonForge.Core;
using DungeonForge.Orchestration;
using DungeonForge.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace DungeonForge.Tests;

public sealed class AdventureTests
{
    private static readonly string PromptDirectory = Path.Combine(
        AppContext.BaseDirectory, "..", "..", "..", "..", "..", "prompts");
    private static readonly ModelAssignment Local = new("local", "mock", "http://127.0.0.1:11434", "test");

    [Fact]
    public void ParsesRequiredOptionalAndExcludedSeeds()
    {
        var seeds = CreativeSeed.Parse("+ Betrayal\n- Dragons\nA broken clock\n");
        Assert.True(seeds[0].IsMandatory);
        Assert.True(seeds[1].IsNegative);
        Assert.True(seeds[1].IsMandatory);
        Assert.False(seeds[2].IsMandatory);
        var exclusion = Assert.Single(CreativeSeed.Parse("No dragons"));
        Assert.True(exclusion.IsNegative);
        Assert.Equal("dragons", exclusion.Text);
        Assert.Empty(CreativeSeed.Parse(""));
        Assert.Throws<ArgumentException>(() => CreativeSeed.Parse("+"));
    }

    [Theory]
    [InlineData("https://example.org/api")]
    [InlineData("http://localhost.example.org")]
    [InlineData("http://key@127.0.0.1")]
    [InlineData("http://127.0.0.1/?token=secret")]
    public void RejectsRemoteOrCredentialBearingEndpoints(string endpoint) =>
        Assert.Throws<ArgumentException>(() => AdventureRunner.LocalSettings(Local with { Endpoint = endpoint }));

    [Fact]
    public async Task RetriesMalformedOutputAndRecoversWithoutRepeatingCompletedStages()
    {
        using var db = new TestDatabase();
        using var resources = new SequentialResourceManager();
        using var pause = new CancellationTokenSource();
        var model = new MockProvider();
        var adventure = new Adventure(Guid.NewGuid(), "Clock vault", [], Local, 2, DateTimeOffset.UtcNow,
            new() { ["story-architect"] = Local with { Model = "alternate" } }, MinimumChallenge: 2, MaximumChallenge: 9);
        var runner = new AdventureRunner(db.Store, new ProviderRegistry([model]), resources,
            NullLogger<AdventureRunner>.Instance, PromptDirectory);
        await db.Store.SaveAsync(adventure, CancellationToken.None);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.RunAsync(adventure.Id,
            new ProgressSink(p => { if (p.TaskId == "story" && p.State == TaskState.Running) pause.Cancel(); }), pause.Token));

        var reopened = new SqliteAdventureStore(db.Path);
        var checkpoints = await reopened.CheckpointsAsync(adventure.Id, CancellationToken.None);
        Assert.Equal(TaskState.Paused, checkpoints["story"].State);
        Assert.Equal("concept-2", checkpoints["selection"].Artifact!.Value.GetProperty("selected").GetString());
        Assert.Equal(2, model.Calls["seeds"]);

        var recovered = new AdventureRunner(reopened, new ProviderRegistry([model]), resources,
            NullLogger<AdventureRunner>.Instance, PromptDirectory);
        var updates = new List<GenerationProgress>();
        var result = await recovered.RunAsync(adventure.Id, new ProgressSink(updates.Add), CancellationToken.None);
        Assert.Equal("The clock vault", result.GetProperty("title").GetString());
        Assert.Equal(2, model.Calls["seeds"]);
        Assert.Equal(1, model.Calls["concept-1"]);
        Assert.Contains("alternate", model.Models);
        Assert.All(model.ChallengeRanges, range => Assert.Equal((2, 9), range));
        Assert.Equal(18, updates[^1].Completed);
        Assert.Equal(18, updates[^1].Total);
        Assert.Equal(1, model.Calls["continuity-repair"]);
        Assert.Equal(1, model.Calls["continuity-recheck"]);
        Assert.Equal("Letter", result.GetProperty("playableChapter").GetProperty("chapter").GetString());
        var chapters = result.GetProperty("playableChapters");
        Assert.Equal(3, chapters.GetArrayLength());
        Assert.Equal("Key", chapters[1].GetProperty("chapter").GetString());
        Assert.Equal("10 gp", chapters[1].GetProperty("treasure")[0].GetProperty("name").GetString());
        Assert.Equal(1, model.Calls["playable-chapter-1"]);
        Assert.Equal(3, model.Calls["playable-chapter-2"]);
        Assert.Equal("Midnight", Assert.Single(result.GetProperty("storyBible").EnumerateArray()).GetProperty("value").GetString());
        Assert.Equal(2, chapters[1].GetProperty("mechanics").GetProperty("encounters").GetArrayLength());
        Assert.Equal("CH1-C1", chapters[1].GetProperty("carryover")[0].GetProperty("choiceId").GetString());
        Assert.Equal("CH2-C1", chapters[2].GetProperty("carryover")[2].GetProperty("choiceId").GetString());
        await recovered.RunAsync(adventure.Id, null, CancellationToken.None);
        Assert.Equal(1, model.Calls["continuity-repair"]);
        var published = await AdventureRunner.LoadPublishedSourceAsync(reopened, adventure.Id, CancellationToken.None);
        Assert.Equal(3, published.GetProperty("playableChapters").GetArrayLength());
        Assert.NotNull((await reopened.CheckpointsAsync(adventure.Id, CancellationToken.None))["revision"].Provenance);
    }

    [Fact]
    public async Task BlocksChapterWhenRecheckStillFindsAConflict()
    {
        using var db = new TestDatabase();
        using var resources = new SequentialResourceManager();
        var provider = new MockProvider(rejectRepair: true);
        var adventure = new Adventure(Guid.NewGuid(), "Clock vault", [], Local, 2, DateTimeOffset.UtcNow);
        await db.Store.SaveAsync(adventure, CancellationToken.None);
        var runner = new AdventureRunner(db.Store, new ProviderRegistry([provider]), resources,
            NullLogger<AdventureRunner>.Instance, PromptDirectory);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            runner.RunAsync(adventure.Id, null, CancellationToken.None));
        Assert.Contains("unresolved issues", error.Message);
        var saved = await db.Store.CheckpointsAsync(adventure.Id, CancellationToken.None);
        Assert.True(saved.ContainsKey("revision"));
        Assert.True(saved.ContainsKey("continuity-repair"));
        Assert.False(saved.ContainsKey("playable-chapter-1"));
        Assert.False(provider.Calls.ContainsKey("playable-chapter-1"));
    }

    [Fact]
    public async Task CompatibleAdapterDiscoversAndParsesStreamingUsage()
    {
        using var handler = new MemoryHandler(request => request.Method == HttpMethod.Get
            ? """{"data":[{"id":"fiction-writer"}]}"""
            : """
                data: {"choices":[{"delta":{"content":"The vault"},"finish_reason":null}]}

                data: {"choices":[{"delta":{"content":" opens."},"finish_reason":"stop"}]}

                data: {"choices":[],"usage":{"prompt_tokens":11,"completion_tokens":4}}

                data: [DONE]
                """);
        using var client = new HttpClient(handler);
        var provider = new HttpProvider(client, new("local", "compatible", new("http://127.0.0.1:1234/v1")), false);
        Assert.Equal("fiction-writer", Assert.Single(await provider.DiscoverAsync(CancellationToken.None)).Id);
        var request = new AiRequest("local", "fiction-writer", "Write", [new("user", "A vault")], null,
            100, 0, default, TimeSpan.FromSeconds(10), Guid.NewGuid(), StreamingEnabled: true);
        var response = await provider.GenerateAsync(request, CancellationToken.None);
        Assert.Equal("The vault opens.", response.Content);
        Assert.Equal(11, response.InputTokens);
        Assert.Equal(4, response.OutputTokens);
        Assert.Equal(new[] { "/v1/models", "/v1/chat/completions" }, handler.Paths);
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            provider.GenerateAsync(request with { ContextBudget = 4096 }, CancellationToken.None));
    }

    [Fact]
    [Trait("Category", "Live")]
    public async Task LiveOllamaMonastery()
    {
        var selected = Environment.GetEnvironmentVariable("DUNGEONFORGE_TEST_MODEL");
        Assert.False(string.IsNullOrWhiteSpace(selected), "Set DUNGEONFORGE_TEST_MODEL to an installed local Ollama model.");
        var kind = Environment.GetEnvironmentVariable("DUNGEONFORGE_TEST_PROVIDER") ?? "ollama";
        var endpoint = Environment.GetEnvironmentVariable("DUNGEONFORGE_TEST_ENDPOINT") ?? Local.Endpoint;
        var assignment = Local with { Kind = kind, Endpoint = endpoint, Model = selected!,
            ContextBudget = kind == "ollama" ? 8192 : 0,
            ReasoningEffort = Environment.GetEnvironmentVariable("DUNGEONFORGE_TEST_REASONING") };
        var registry = new ProviderRegistry([new HttpProviderFactory(kind)]);
        var provider = registry.Resolve(AdventureRunner.LocalSettings(assignment));
        Assert.Contains(await provider.DiscoverAsync(CancellationToken.None), model => model.Id == selected);
        using var db = new TestDatabase(Environment.GetEnvironmentVariable("DUNGEONFORGE_TEST_DB"));
        using var resources = new SequentialResourceManager();
        var adventure = new Adventure(Guid.NewGuid(), "Untitled adventure",
            CreativeSeed.Parse("+ Evil necromancer\n+ Abandoned monastery\n+ Memory-consuming artifact\n+ Betrayal\n- Dragons"),
            assignment, 3, DateTimeOffset.UtcNow);
        await db.Store.SaveAsync(adventure, CancellationToken.None);
        var runner = new AdventureRunner(db.Store, registry, resources, NullLogger<AdventureRunner>.Instance, PromptDirectory);
        var logPath = Environment.GetEnvironmentVariable("DUNGEONFORGE_TEST_LOG");
        var result = await runner.RunAsync(adventure.Id, new ProgressSink(update =>
        {
            if (logPath is not null)
                File.AppendAllText(logPath, $"{update.Completed}/{update.Total} {update.TaskId}: {update.Message}\n");
        }), CancellationToken.None);
        Assert.Equal(5, result.GetProperty("seedEvidence").GetArrayLength());
        Assert.True(result.GetProperty("chapters").GetArrayLength() >= 3);
        NarrativeConstraints.ValidateExclusions(result, adventure.Seeds);
        Assert.True(result.TryGetProperty("playableChapter", out _));
        var storyPath = Environment.GetEnvironmentVariable("DUNGEONFORGE_TEST_STORY");
        if (storyPath is not null)
            await File.WriteAllTextAsync(storyPath, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
    }

    [Fact]
    [Trait("Category", "Live")]
    public async Task CompareChapterChallengesOnTheSameMonasteryOutline()
    {
        var path = Environment.GetEnvironmentVariable("DUNGEONFORGE_CHAPTER_SOURCE");
        var outputPath = Environment.GetEnvironmentVariable("DUNGEONFORGE_CHAPTER_RESULTS");
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(outputPath)) return;
        var source = new SqliteAdventureStore(path);
        var original = Assert.Single(await source.ListAsync(CancellationToken.None));
        var seed = await source.CheckpointsAsync(original.Id, CancellationToken.None);
        using var db = new TestDatabase(outputPath + ".db");
        using var resources = new SequentialResourceManager();
        var runner = new AdventureRunner(db.Store, new ProviderRegistry([new HttpProviderFactory("ollama")]),
            resources, NullLogger<AdventureRunner>.Instance, PromptDirectory);
        var chapters = new Dictionary<int, JsonElement>();
        var previous = await db.Store.ListAsync(CancellationToken.None);
        foreach (int level in new[] { 5, 0, 10 })
        {
            var adventure = previous.FirstOrDefault(item => item.MinimumChallenge == level && item.MaximumChallenge == level);
            if (level == 0 && adventure is not null)
            {
                var stages = await db.Store.CheckpointsAsync(adventure.Id, CancellationToken.None);
                if (stages.TryGetValue("playable-chapter", out var savedChapter) && savedChapter.Artifact is { } artifact
                    && !artifact.TryGetProperty("directDisclosure", out _)) adventure = null;
            }
            if (adventure is null)
            {
                adventure = original with { Id = Guid.NewGuid(), MinimumChallenge = level, MaximumChallenge = level };
                await db.Store.SaveAsync(adventure, CancellationToken.None);
                foreach (var entry in seed.Values.Where(entry => entry.State == TaskState.Completed && !entry.TaskId.StartsWith("playable-chapter", StringComparison.Ordinal)))
                    await db.Store.WriteAsync(adventure.Id, entry, CancellationToken.None);
            }
            var result = await runner.RunAsync(adventure.Id, new ProgressSink(update =>
                File.AppendAllText(outputPath + ".log", $"{level} {update.TaskId}: {update.Message}\n")), CancellationToken.None);
            seed = await db.Store.CheckpointsAsync(adventure.Id, CancellationToken.None);
            var chapter = result.GetProperty("playableChapter");
            ChapterChecks.Validate(chapter, adventure);
            chapters.Add(level, chapter);
            await File.WriteAllTextAsync(outputPath, JsonSerializer.Serialize(new { Story = result, Chapters = chapters },
                new JsonSerializerOptions { WriteIndented = true }));
        }
    }

    private sealed class MemoryHandler(Func<HttpRequestMessage, string> reply) : HttpMessageHandler
    {
        public List<string> Paths { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Paths.Add(request.RequestUri!.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(reply(request), Encoding.UTF8)
            });
        }
    }

    private sealed class ProgressSink(Action<GenerationProgress> action) : IProgress<GenerationProgress>
    {
        public void Report(GenerationProgress value) => action(value);
    }

    private sealed class TestDatabase : IDisposable
    {
        private readonly DirectoryInfo? temporary;
        public string Path { get; }
        public SqliteAdventureStore Store { get; }

        public TestDatabase(string? path = null)
        {
            if (path is null) temporary = Directory.CreateTempSubdirectory("dungeonforge-tests-");
            Path = path ?? System.IO.Path.Combine(temporary!.FullName, "test.db");
            Store = new(Path);
        }

        public void Dispose()
        {
            if (temporary is null) return;
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            temporary.Delete(recursive: true);
        }
    }

    private sealed class MockProvider(bool rejectRepair = false) : IAiProviderFactory, IAiProvider
    {
        public string Kind => "mock";
        public AiCapabilities Capabilities => new(false, true, true, true);
        public Dictionary<string, int> Calls { get; } = [];
        public List<string> Models { get; } = [];
        public List<(int, int)> ChallengeRanges { get; } = [];
        public IAiProvider Create(ProviderSettings settings) => this;
        public Task ValidateAsync(CancellationToken token) => Task.CompletedTask;
        public Task<IReadOnlyList<AiModel>> DiscoverAsync(CancellationToken token) =>
            Task.FromResult<IReadOnlyList<AiModel>>([new("test")]);

        public Task<AiResponse> GenerateAsync(AiRequest request, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Models.Add(request.ModelId);
            var context = request.Messages[0].Content.Split('\n')[0];
            using var data = JsonDocument.Parse(context);
            string id = data.RootElement.GetProperty("Id").GetString()!;
            var challenge = data.RootElement.GetProperty("Challenge");
            if (challenge.ValueKind == JsonValueKind.Object)
                ChallengeRanges.Add((challenge.GetProperty("Minimum").GetInt32(), challenge.GetProperty("Maximum").GetInt32()));
            int call = Calls[id] = Calls.GetValueOrDefault(id) + 1;
            string json = id switch
            {
                "seeds" when call == 1 => "invalid json",
                "seeds" => """{"interpretations":[],"unresolvedConflict":false,"conflictExplanation":"No conflicts."}""",
                "review-1" => """{"score":99,"assessment":"Strong but excluded.","constraintsSatisfied":false,"constraintEvidence":"Rejected."}""",
                "review-2" => """{"score":88,"assessment":"Choice is consequential.","constraintsSatisfied":true,"constraintEvidence":"Requirements honored."}""",
                "critique" => """{"findings":["Foreshadow the key."],"strengths":["Two endings."],"revisionBrief":"Reveal a spare key earlier."}""",
                "continuity-audit" or "continuity-recheck" when id == "continuity-audit" || rejectRepair => """{"constraintsSatisfied":true,"constraintEvidence":"Seeds honored.","findings":[{"firstPath":"$.chapters[2].consequences","firstClaim":"Break the pact.","secondPath":"$.endings[0]","secondClaim":"Preserve the pact.","conflict":"The same action has two outcomes."}]}""",
                "continuity-recheck" => """{"constraintsSatisfied":true,"constraintEvidence":"Seeds honored.","findings":[]}""",
                _ when id.StartsWith("chapter-mechanics-", StringComparison.Ordinal) => """
                    {"encounters":[{"number":1,"resolution":"Open the gate.","failForward":"Take the long road.","creatures":[],"rolls":[],"hazards":[]},
                    {"number":2,"resolution":"The guard can be calmed.","failForward":"Retreat and owe a favor.","creatures":[{"name":"Vault Guard","profile":"bandit","count":1}],"rolls":[],"hazards":[]}]}
                    """,
                _ when id.StartsWith("playable-chapter-", StringComparison.Ordinal) => """
                    {"chapter":"Letter","readAloud":"A letter waits.","objective":"Find it.",
                    "encounters":[{"location":"Gate","obstacle":"Locked gate","stakes":"Time","failureConsequence":"A guard arrives."},
                    {"location":"Vault","obstacle":"Watchful guard","stakes":"Trust","failureConsequence":"Lose access."}],
                    "clues":[{"id":"C1","location":"Gate","observation":"The key is on the hook."}],
                    "deductions":[],"gmAnswer":"Aldric wrote the letter.","choices":[{"approach":"Ask","consequence":"Earn trust."},
                    {"approach":"Steal","consequence":"Trigger a search."}],"fallback":"Ask the caretaker.","transition":"Take the key upstairs.","carryover":[]}
                    """,
                "continuity-repair" => """{"edits":[{"path":"$.endings[0]","replacement":"The pact ends and the clock is free."}]}""",
                "story" or "revision" => """
                    {"title":"The clock vault","synopsis":"A clock binds a city.","centralConflict":"Undo the pact.",
                    "worldFacts":["Time is stored in a vault."],"characters":["Ira wants to stop the city clock."],
                    "chapters":[{"name":"Letter","objective":"Find the letter.","playerChoice":"Steal or ask.","consequences":"Gain a clue."},
                    {"name":"Key","objective":"Get the key.","playerChoice":"Bargain or trade.","consequences":"Ira may help."},
                    {"name":"Clock","objective":"Stop the clock.","playerChoice":"Free or bind it.","consequences":"A pact ends."}],
                    "foreshadowing":["A key bowl sits beside the gate."],"endings":["Free the clock.","Seal the vault."],"seedEvidence":[]}
                    """,
                _ => """
                    {"title":"Vault","premise":"A broken clock.","conflict":"An old pact.","antagonist":"Ira",
                    "antagonistMotivation":"Stop the clock.","playerMotivation":"Save a friend.","setting":"A watchtower",
                    "themes":["Time"],"mystery":"Who wound the clock?","twists":["It runs on dreams."],
                    "endings":["Free the clock.","Seal the vault."],"seedIntegration":"No required seeds.",
                    "originality":"Dream currency.","weaknesses":["Sparse history."]}
                    """
            };
            if (data.RootElement.GetProperty("ChapterPlan") is { ValueKind: JsonValueKind.Object } plan)
            {
                var chapter = System.Text.Json.Nodes.JsonNode.Parse(json)!.AsObject();
                if (id == "playable-chapter-2" && Calls[id] == 2)
                    chapter["readAloud"] = "The Hollow Rider crosses the orchard gate at dusk.";
                chapter["treasure"] = JsonSerializer.SerializeToNode(new[]
                {
                    new { name = "10 gp", location = "Caretaker's office",
                        howToGet = "The caretaker offers it for returning the key.", use = "Spend it in town." }
                });
                chapter["canonFacts"] = JsonSerializer.SerializeToNode(new[]
                {
                    new { kind = "character", entity = "Hollow Rider", property = "Orchard gate crossing time",
                        value = id == "playable-chapter-2" && Calls[id] == 1 ? "Dusk" : "Midnight" }
                });
                chapter["carryover"] = JsonSerializer.SerializeToNode(plan.GetProperty("EarlierChoices").EnumerateArray()
                    .Select(choice => new { choiceId = choice.GetProperty("Id").GetString(), effect = "It changes the guard response." }));
                if (plan.GetProperty("NextChapter").GetString() is { } next) chapter["transition"] = next;
                else chapter.Remove("transition");
                json = chapter.ToJsonString();
            }
            return Task.FromResult(new AiResponse(json, "stop", 30, 50, TimeSpan.Zero));
        }
    }
}




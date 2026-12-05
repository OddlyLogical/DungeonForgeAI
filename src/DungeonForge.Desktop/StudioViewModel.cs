using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.IO;
using DungeonForge.Publishing;
using Microsoft.Win32;
using System.Windows.Input;
using DungeonForge.AI.Contracts;
using DungeonForge.Core;
using DungeonForge.Hardware;
using DungeonForge.Orchestration;

namespace DungeonForge.Desktop;

public sealed class StudioViewModel : INotifyPropertyChanged
{
    private readonly IAdventureStore store;
    private readonly IAiProviderRegistry providers;
    private readonly AdventureRunner runner;
    private CancellationTokenSource? cancellation;
    private Task? active;
    private Adventure? selectedAdventure;
    private PreviewEntry? selectedArtifact;
    private string endpoint = "http://127.0.0.1:11434";
    private string kind = "ollama";
    private string model = "";
    private string status = "Ready";
    private string hardware = "Reading hardware…";
    private string progressText = "0 saved stages";
    private double percent;
    private int minimumChallenge = 3;
    private int maximumChallenge = 7;
    private bool initialized;
    private PublicationOptions? publicationOptions;

    public StudioViewModel(IAdventureStore store, IAiProviderRegistry providers, AdventureRunner runner, string[] kinds)
    {
        this.store = store;
        this.providers = providers;
        this.runner = runner;
        Kinds = kinds;
        Discover = new ActionCommand(() => RunAsync(DiscoverAsync), () => !IsBusy);
        Start = new ActionCommand(() => RunAsync(token => StartAsync(false, token)), () => !IsBusy);
        GeneratePackage = new ActionCommand(() => RunAsync(token => StartAsync(true, token)), () => !IsBusy);
        RetryPackage = new ActionCommand(() => RunAsync(PackageAsync), () => !IsBusy && SelectedAdventure is not null);
        OpenStoryBible = new ActionCommand(() => SelectedArtifact = StoryBiblePreview, () => SelectedAdventure is not null);
        OpenPackage = new ActionCommand(() => OpenPackagePath("GM Module.pdf"), () => PackageExists("GM Module.pdf"));
        OpenAudio = new ActionCommand(() => OpenPackagePath("Audio"), () => PackageExists("GM Module.pdf"));
        Resume = new ActionCommand(() => RunAsync(token => ResumeAsync(token)), () => !IsBusy && SelectedAdventure is not null);
        SetPublication = new ActionCommand(ChoosePublication, () => !IsBusy && SelectedAdventure is not null);
        ExportGameMaster = new ActionCommand(() => RunAsync(token => ExportAsync(true, token)), () => !IsBusy && SelectedAdventure is not null);
        ExportPlayer = new ActionCommand(() => RunAsync(token => ExportAsync(false, token)), () => !IsBusy && SelectedAdventure is not null);
        Pause = new ActionCommand(() => cancellation?.Cancel(), () => IsBusy);
    }

    public ObservableCollection<Adventure> Library { get; } = [];
    public ObservableCollection<string> Models { get; } = [];
    public ObservableCollection<PreviewEntry> Artifacts { get; } = [];
    public ObservableCollection<string> Activity { get; } = [];
    public string[] Kinds { get; }
    public int[] ConceptCounts { get; } = [1, 3, 5, 10];
    public int[] ContextBudgets { get; } = [4096, 8192, 16384];
    public int ContextBudget { get; set; } = 8192;
    public bool AllowsContextBudget => Kind == "ollama";
    public string ReasoningEffort { get; set; } = "";
    public int ConceptCount { get; set; } = 5;
    public int[] PartyLevels { get; } = Enumerable.Range(1, 20).ToArray();
    public int[] PartySizes { get; } = Enumerable.Range(1, 8).ToArray();
    public int PartyLevel { get; set; } = 3;
    public int PartySize { get; set; } = 4;
    public string TargetMinutes { get; set; } = "60";
    public bool IncludeArtwork { get; set; }
    public int MinimumChallenge
    {
        get => minimumChallenge;
        set
        {
            var next = Math.Clamp(value, 0, 10);
            if (next == minimumChallenge) return;
            if (next > maximumChallenge) Set(ref maximumChallenge, next, nameof(MaximumChallenge));
            Set(ref minimumChallenge, next);
        }
    }
    public int MaximumChallenge
    {
        get => maximumChallenge;
        set
        {
            var next = Math.Clamp(value, 0, 10);
            if (next == maximumChallenge) return;
            if (next < minimumChallenge) Set(ref minimumChallenge, next, nameof(MinimumChallenge));
            Set(ref maximumChallenge, next);
        }
    }
    public string Title { get; set; } = "";
    public string Seeds { get; set; } = "";
    public string Endpoint { get => endpoint; set => Set(ref endpoint, value); }
    public string Kind
    {
        get => kind;
        set
        {
            if (value == kind) return;
            Set(ref kind, value);
            PropertyChanged?.Invoke(this, new(nameof(AllowsContextBudget)));
            Endpoint = value == "ollama" ? "http://127.0.0.1:11434" : "http://127.0.0.1:1234/v1";
            Models.Clear();
            Model = "";
        }
    }
    public string Model { get => model; set => Set(ref model, value); }
    public string Status { get => status; private set => Set(ref status, value); }
    public string Hardware { get => hardware; private set => Set(ref hardware, value); }
    public string ProgressText { get => progressText; private set => Set(ref progressText, value); }
    public double Percent { get => percent; private set => Set(ref percent, value); }
    public bool IsBusy => cancellation is not null;
    public bool CanConfigure => !IsBusy;
    public ICommand Discover { get; }
    public ICommand Start { get; }
    public ICommand GeneratePackage { get; }
    public ICommand RetryPackage { get; }
    public ICommand OpenPackage { get; }
    public ICommand OpenStoryBible { get; }
    private PreviewEntry StoryBiblePreview { get; set; } = new("Story Bible", "No chapter facts saved yet.");
    public ICommand OpenAudio { get; }
    public ICommand Resume { get; }
    public ICommand Pause { get; }
    public ICommand SetPublication { get; }
    public ICommand ExportGameMaster { get; }
    public ICommand ExportPlayer { get; }

    public Adventure? SelectedAdventure
    {
        get => selectedAdventure;
        set
        {
            if (selectedAdventure?.Id != value?.Id) publicationOptions = null;
            Set(ref selectedAdventure, value);
            if (!IsBusy) _ = LoadPreviewAsync(value);
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public PreviewEntry? SelectedArtifact
    {
        get => selectedArtifact;
        set => Set(ref selectedArtifact, value);
    }

    private void ChoosePublication()
    {
        var dialog = new OpenFileDialog { Title = "Choose publication extras", Filter = "Publication JSON (*.json)|*.json" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            publicationOptions = PublicationOptions.Load(dialog.FileName);
            Status = $"Publication extras loaded from {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception error) { Status = error.Message; }
    }

    private async Task ExportAsync(bool gameMaster, CancellationToken token)
    {
        var adventure = SelectedAdventure ?? throw new InvalidOperationException("Choose an adventure first.");
        JsonElement source = gameMaster
            ? await AdventureRunner.LoadPublishedSourceAsync(store, adventure.Id, token)
            : default;
        string title = adventure.Title;
        if (gameMaster)
        {
            title = source.GetProperty("title").GetString() ?? title;
        }
        else
        {
            var checkpoints = await store.CheckpointsAsync(adventure.Id, token);
            var outline = checkpoints.GetValueOrDefault("continuity-repair")?.Artifact ?? checkpoints.GetValueOrDefault("revision")?.Artifact;
            if (outline is { } draft && draft.TryGetProperty("title", out var authoredTitle)) title = authoredTitle.GetString() ?? title;
        }
        var dialog = new SaveFileDialog
        {
            Filter = "PDF documents (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            FileName = gameMaster ? "DungeonForge GM.pdf" : "DungeonForge Players.pdf"
        };
        if (dialog.ShowDialog() != true) return;
        var options = publicationOptions;
        await Task.Run(() =>
        {
            if (gameMaster) AdventurePdf.ExportGameMaster(source, dialog.FileName, options);
            else AdventurePdf.ExportPlayer(title, dialog.FileName, options?.Player);
        }, token);
        Status = $"Saved {Path.GetFileName(dialog.FileName)}.";
    }

    public async Task InitializeAsync()
    {
        if (initialized) return;
        initialized = true;
        await RunAsync(async token =>
        {
            foreach (var item in await store.ListAsync(token)) Library.Add(item);
            var probe = Task.Run(() => HardwareProbe.ReadAsync(App.DatabasePath, token), token);
            try { await DiscoverAsync(token); }
            finally
            {
                var info = await probe;
                var vram = string.Join(", ", info.VideoMemory.Select(gpu => $"{gpu.Name} {Format(gpu.FreeMiB)} free / {Format(gpu.TotalMiB)} total"));
                Hardware = $"{info.Cpu} · {info.Cores?.ToString() ?? "?"} cores / {info.Threads?.ToString() ?? "?"} threads\n" +
                    $"{info.Gpus}\nVRAM {(vram.Length == 0 ? "unknown" : vram)}\nRAM {Format(info.FreeRamMiB)} free / {Format(info.RamMiB)} total · " +
                    $"Disk {Format(info.DiskMiB)} free\nComfyUI {(info.ComfyAvailable ? "reachable" : "unreachable")} · {info.Recommendation}";
            }
        });
    }

    public Task PauseAndWaitAsync()
    {
        cancellation?.Cancel();
        return active ?? Task.CompletedTask;
    }

    private async Task DiscoverAsync(CancellationToken token)
    {
        var settings = AdventureRunner.LocalSettings(new("local", Kind, Endpoint, ""));
        var available = await providers.Resolve(settings).DiscoverAsync(token);
        Models.Clear();
        foreach (var item in available.OrderBy(item => item.SizeBytes ?? long.MaxValue)) Models.Add(item.Id);
        Model = Models.FirstOrDefault() ?? "";
        Status = $"{Kind} reachable · {available.Count} models found";
    }

    private async Task StartAsync(bool package, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(Model)) throw new ArgumentException("Discover or enter a model first.");
        var assignment = new ModelAssignment(Kind, Kind, Endpoint, Model.Trim(), AllowsContextBudget ? ContextBudget : 0,
            ReasoningEffort: string.IsNullOrWhiteSpace(ReasoningEffort) ? null : ReasoningEffort.Trim());
        _ = AdventureRunner.LocalSettings(assignment);
        int? target = null;
        if (package)
        {
            if (!int.TryParse(TargetMinutes, out int minutes))
                throw new ArgumentException("Enter the target duration in whole minutes.");
            target = minutes;
        }
        var adventure = new Adventure(Guid.NewGuid(), string.IsNullOrWhiteSpace(Title) ? "Untitled adventure" : Title.Trim(),
            CreativeSeed.Parse(Seeds), assignment, ConceptCount, DateTimeOffset.UtcNow,
            MinimumChallenge: MinimumChallenge, MaximumChallenge: MaximumChallenge, PartyLevel: PartyLevel, PartySize: PartySize, TargetMinutes: target);
        adventure.ValidateParty();
        await store.SaveAsync(adventure, token);
        Library.Insert(0, adventure);
        SelectedAdventure = adventure;
        await ResumeAsync(token, playtest: package);
        if (package) await BuildPackageAsync(adventure, token);
    }

    private async Task PackageAsync(CancellationToken token)
    {
        var adventure = SelectedAdventure ?? throw new InvalidOperationException("Select an adventure.");
        await ResumeAsync(token, playtest: true);
        await BuildPackageAsync(adventure, token);
    }

    private static string PackageRoot => Path.Combine(Path.GetDirectoryName(App.DatabasePath)!, "Packages");

    private string? PackagePath(string name) => SelectedAdventure is { } adventure
        ? Path.Combine(PackageRoot, adventure.Id.ToString("N"), name) : null;

    private bool PackageExists(string name) => !IsBusy && File.Exists(PackagePath(name));

    private void OpenPackagePath(string name)
    {
        if (PackagePath(name) is not { } path) return;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception error) { Status = error.Message; }
    }

    private async Task BuildPackageAsync(Adventure adventure, CancellationToken token)
    {
        var source = await AdventureRunner.LoadPublishedSourceAsync(store, adventure.Id, token);
        var progress = new Progress<string>(message => Status = message);
        using var client = new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler { AllowAutoRedirect = false });
        ComfyArtwork? art = null;
        string pdf = await Task.Run(() => AdventurePackage.BuildAsync(adventure.Id, source, PackageRoot,
            IncludeArtwork ? (brief, seed, ct) => (art ??= ComfyArtwork.FromConfiguration(client)).GenerateAsync(brief, seed, ct) : null,
            progress, token), token);
        Status = $"Package saved to {Path.GetDirectoryName(pdf)}.";
    }

    private async Task ResumeAsync(CancellationToken token, bool playtest = false)
    {
        var adventure = SelectedAdventure ?? throw new InvalidOperationException("Select an adventure.");
        Activity.Clear();
        await LoadPreviewAsync(adventure);
        var progress = new Progress<GenerationProgress>(value =>
        {
            if (SelectedAdventure?.Id != value.AdventureId) return;
            Percent = 100d * value.Completed / value.Total;
            ProgressText = $"{value.Completed} / {value.Total} saved stages";
            Activity.Insert(0, $"{DateTime.Now:HH:mm:ss}  {value.TaskId}  {value.Message}");
            Status = value.Model is null ? value.Message : $"{value.Message} · {value.Provider} · {value.Model}";
            if (value.Artifact is { } output) AddPreview(value.TaskId, output);
        });
        await Task.Run(() => runner.RunAsync(adventure.Id, progress, token, playtest), token);
        await LoadPreviewAsync(adventure);
        Status = "Storyline complete · continuity review passed";
    }

    private async Task LoadPreviewAsync(Adventure? adventure)
    {
        Artifacts.Clear();
        SelectedArtifact = null;
        StoryBiblePreview = new("Story Bible", "No chapter facts saved yet.");
        Percent = 0;
        ProgressText = "0 saved stages";
        if (adventure is null) return;
        try
        {
            var records = await store.CheckpointsAsync(adventure.Id, CancellationToken.None);
            if (SelectedAdventure?.Id != adventure.Id) return;
            foreach (var record in records.Values)
                if (record.TaskId is not ("final-review" or "playable-chapter") && record.Artifact is { } artifact) AddPreview(record.TaskId, artifact);
            bool repairNeeded = records.TryGetValue("continuity-audit", out var audit) && audit.Artifact is { } review &&
                (!review.GetProperty("constraintsSatisfied").GetBoolean() || review.GetProperty("findings").GetArrayLength() != 0);
            string auditId = repairNeeded ? "continuity-recheck" : "continuity-audit";
            int chapterCount = records.TryGetValue(auditId, out var finalAudit) && finalAudit.Artifact is { } approved
                && approved.GetProperty("constraintsSatisfied").GetBoolean() && approved.GetProperty("findings").GetArrayLength() == 0
                && records.TryGetValue(repairNeeded ? "continuity-repair" : "revision", out var outline) && outline.Artifact is { } story
                ? story.GetProperty("chapters").GetArrayLength() : 0;
            int total = 6 + 2 * adventure.ConceptCount + (repairNeeded ? 2 : 0) + 2 * chapterCount + records.Keys.Count(key => key.StartsWith("playtest-", StringComparison.Ordinal));
            Percent = 100d * Artifacts.Count / total;
            ProgressText = $"{Artifacts.Count} / {total} saved stages";
            var facts = AdventureRunner.ReadStoryBible(records).EnumerateArray().Select(fact =>
                $"{fact.GetProperty("entity").GetString()}  |  {fact.GetProperty("kind").GetString()}\n" +
                $"{fact.GetProperty("property").GetString()} = {fact.GetProperty("value").GetString()}\n" +
                $"Established in chapter {fact.GetProperty("establishedInChapter").GetInt32()}").ToArray();
            var issues = records.Values.Where(record => record.State == TaskState.Failed &&
                record.TaskId.StartsWith("playable-chapter-", StringComparison.Ordinal) && record.Detail is not null)
                .Select(record => $"{record.TaskId}: {record.Detail}").ToArray();
            string bibleText = facts.Length == 0 ? "No chapter facts saved yet." : string.Join("\n\n", facts);
            if (issues.Length != 0) bibleText += "\n\nUnresolved chapter errors\n" + string.Join("\n", issues);
            StoryBiblePreview = new("Story Bible", bibleText);
            Artifacts.Add(StoryBiblePreview);
            SelectedArtifact = Artifacts.FirstOrDefault(entry => entry.Name == "playable-chapter-1") ?? Artifacts.LastOrDefault(entry => entry != StoryBiblePreview);
        }
        catch (Exception error) { Status = error.Message; }
    }

    private void AddPreview(string name, JsonElement output)
    {
        var entry = new PreviewEntry(name, ArtifactPreview.Format(output, SelectedAdventure?.Seeds ?? []));
        Artifacts.Add(entry);
        SelectedArtifact ??= entry;
    }

    private Task RunAsync(Func<CancellationToken, Task> action)
    {
        if (IsBusy) return Task.CompletedTask;
        cancellation = new();
        NotifyBusy();
        active = ExecuteAsync(action, cancellation);
        return active;
    }

    private async Task ExecuteAsync(Func<CancellationToken, Task> action, CancellationTokenSource source)
    {
        try { await action(source.Token); }
        catch (OperationCanceledException) when (source.IsCancellationRequested) { Status = "Paused · resume from the saved checkpoint"; }
        catch (Exception error) { Status = error.Message; }
        finally
        {
            source.Dispose();
            cancellation = null;
            NotifyBusy();
        }
    }

    private void NotifyBusy()
    {
        PropertyChanged?.Invoke(this, new(nameof(IsBusy)));
        PropertyChanged?.Invoke(this, new(nameof(CanConfigure)));
        CommandManager.InvalidateRequerySuggested();
    }

    private static string Format(long? mib) => mib is { } amount ? $"{amount / 1024d:N1} GiB" : "unknown";
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        field = value;
        PropertyChanged?.Invoke(this, new(property));
    }

    public record PreviewEntry(string Name, string Content);

    private sealed class ActionCommand(Action act, Func<bool> canExecute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }
        public bool CanExecute(object? parameter) => canExecute();
        public void Execute(object? parameter) => act();
    }
}

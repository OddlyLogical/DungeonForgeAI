using System.Text.Json;

namespace DungeonForge.Core;

public enum SeedCategory
{
    Character, Villain, Creature, Location, Environment, Object, Artifact, Event, Theme, Mood,
    Conflict, PlotTwist, GameMechanic, NarrativeConstraint, GeneralConcept
}

public record CreativeSeed(Guid Id, string Text, SeedCategory Category, int Priority, int InfluenceWeight,
    bool IsMandatory, bool IsNegative, bool IsLocked, string Source, DateTimeOffset CreatedDate,
    DateTimeOffset ModifiedDate, string? Interpretation = null, IReadOnlyList<Guid>? RelatedSeedIds = null,
    string Status = "Pending", IReadOnlyList<string>? IntegrationEvidence = null)
{
    public static CreativeSeed[] Parse(string lines) => lines.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Select(line =>
        {
            bool marked = line[0] is '+' or '-';
            bool naturalExclusion = !marked && line.StartsWith("no ", StringComparison.OrdinalIgnoreCase);
            bool negative = line[0] == '-' || naturalExclusion;
            bool mandatory = marked || naturalExclusion;
            string text = marked ? line[1..].Trim() : naturalExclusion ? line[3..].Trim() : line;
            if (text.Length == 0) throw new ArgumentException("A seed marker must be followed by text.");
            var now = DateTimeOffset.UtcNow;
            return new CreativeSeed(Guid.NewGuid(), text, SeedCategory.GeneralConcept, 0, 3,
                mandatory, negative, false, "User", now, now);
        }).ToArray();
}

public enum TaskState { Pending, Running, Completed, Failed, Paused, Skipped, AwaitingApproval }
public record ModelAssignment(string Provider, string Kind, string Endpoint, string Model,
    int ContextBudget = 8192, int OutputTokens = 1400, double? Temperature = 0.5, string? ReasoningEffort = null);
public record Adventure(Guid Id, string Title, CreativeSeed[] Seeds, ModelAssignment DefaultModel,
    int ConceptCount, DateTimeOffset Created, Dictionary<string, ModelAssignment>? Overrides = null,
    int MinimumChallenge = 3, int MaximumChallenge = 7, int PartyLevel = 3, int PartySize = 4, int? TargetMinutes = null)
{
    public void ValidateParty()
    {
        if (TargetMinutes is < 15 or > 720)
            throw new ArgumentException("Choose a target duration from 15 to 720 minutes.");
        if (PartyLevel is < 1 or > 20 || PartySize is < 1 or > 8)
            throw new ArgumentException("Choose a party level from 1–20 and a party size from 1–8.");
    }

    public void ValidateChallengeRange()
    {
        if (MinimumChallenge is < 0 or > 10 || MaximumChallenge is < 0 or > 10 || MinimumChallenge > MaximumChallenge)
            throw new ArgumentException("Challenge bounds must be between 0 and 10, with the lower bound at or below the upper bound.");
    }
}
public record GenerationProgress(Guid AdventureId, string TaskId, TaskState State, int Completed, int Total,
    string Message, string? Provider = null, string? Model = null, JsonElement? Artifact = null);
public record Checkpoint(string TaskId, TaskState State, JsonElement? Artifact, string? Detail,
    DateTimeOffset Updated, string? Provenance = null);
public record Attempt(string TaskId, Guid CorrelationId, DateTimeOffset Time, string Provider, string Model,
    int? InputTokens, int? OutputTokens, long DurationMs, string Outcome);
public interface IAdventureStore
{
    Task SaveAsync(Adventure adventure, CancellationToken token);
    Task<Adventure?> FindAsync(Guid id, CancellationToken token);
    Task<IReadOnlyList<Adventure>> ListAsync(CancellationToken token);
    Task<IReadOnlyDictionary<string, Checkpoint>> CheckpointsAsync(Guid id, CancellationToken token);
    Task WriteAsync(Guid id, Checkpoint checkpoint, CancellationToken token);
    Task RecordAttemptAsync(Guid id, Attempt attempt, CancellationToken token);
    IDisposable Acquire(Guid id);
}

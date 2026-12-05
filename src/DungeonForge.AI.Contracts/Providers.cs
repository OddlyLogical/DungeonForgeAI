using System.Text.Json;

namespace DungeonForge.AI.Contracts;

public record ProviderSettings(string Id, string Kind, Uri Endpoint, string? CredentialReference = null);
public record AiMessage(string Role, string Content);
public record AiModel(string Id, long? SizeBytes = null, string? Version = null, int? ContextSize = null);
public record AiRequest(
    string ProviderId, string ModelId, string SystemPrompt, IReadOnlyList<AiMessage> Messages,
    double? Temperature, int MaxOutputTokens, int ContextBudget, JsonElement StructuredOutputSchema,
    TimeSpan Timeout, Guid CorrelationId, double? TopP = null, int? Seed = null,
    IReadOnlyList<string>? StopSequences = null, IReadOnlyList<JsonElement>? ToolDefinitions = null,
    bool StreamingEnabled = false, string? ReasoningEffort = null);
public record AiResponse(
    string Content, string? FinishReason, int? InputTokens, int? OutputTokens, TimeSpan Duration,
    decimal? EstimatedCost = null, JsonElement? StructuredOutput = null,
    IReadOnlyList<JsonElement>? ToolCalls = null, IReadOnlyDictionary<string, string>? ProviderMetadata = null,
    IReadOnlyList<string>? ValidationErrors = null);
public record AiCapabilities(bool Streaming, bool JsonSchema, bool ContextControl, bool UsageReporting);

public interface IAiProvider : IAiModelDiscovery, IAiCapabilityProvider, IAiConnectionValidator
{
    Task<AiResponse> GenerateAsync(AiRequest request, CancellationToken token);
}
public interface IAiModelDiscovery { Task<IReadOnlyList<AiModel>> DiscoverAsync(CancellationToken token); }
public interface IAiCapabilityProvider { AiCapabilities Capabilities { get; } }
public interface IAiConnectionValidator { Task ValidateAsync(CancellationToken token); }
public interface IAiProviderFactory
{
    string Kind { get; }
    IAiProvider Create(ProviderSettings settings);
}
public interface IAiProviderRegistry
{
    IAiProvider Resolve(ProviderSettings settings);
}
public interface IAiResourceManager
{
    Task<AiResponse> ExecuteAsync(IAiProvider provider, AiRequest request, CancellationToken token);
}
public interface IAiUsageTracker
{
    ValueTask RecordAsync(AiRequest request, AiResponse response, CancellationToken token);
}
public interface IEmbeddingProvider
{
    Task<ReadOnlyMemory<float>> EmbedAsync(string model, string input, CancellationToken token);
}
public interface IImageGenerationProvider
{
    Task<ReadOnlyMemory<byte>> GenerateAsync(string model, string prompt, int width, int height, int? seed, CancellationToken token);
}

public sealed class ProviderRegistry(IEnumerable<IAiProviderFactory> factories) : IAiProviderRegistry
{
    private readonly Dictionary<string, IAiProviderFactory> factoriesByKind =
        factories.ToDictionary(factory => factory.Kind, StringComparer.OrdinalIgnoreCase);

    public IAiProvider Resolve(ProviderSettings settings) =>
        factoriesByKind.TryGetValue(settings.Kind, out var factory)
            ? factory.Create(settings)
            : throw new ArgumentException($"Unknown provider type: {settings.Kind}");
}

public sealed class SequentialResourceManager : IAiResourceManager, IDisposable
{
    private readonly SemaphoreSlim gate = new(1);

    public async Task<AiResponse> ExecuteAsync(IAiProvider provider, AiRequest request, CancellationToken token)
    {
        await gate.WaitAsync(token);
        try { return await provider.GenerateAsync(request, token); }
        finally { gate.Release(); }
    }

    public void Dispose() => gate.Dispose();
}

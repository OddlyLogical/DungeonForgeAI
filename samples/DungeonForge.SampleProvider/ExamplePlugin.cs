using System.Text.Json;
using DungeonForge.AI.Contracts;

namespace DungeonForge.SampleProvider;

// SDK demonstration for a developer smoke test with a plain-text prompt.
public sealed class ExamplePlugin : IProviderPlugin, IAiProviderFactory, IAiProvider
{
    public string Id => "sample-echo";
    public Version Version => new(1, 0, 0);
    public int SdkMajorVersion => ProviderSdk.MajorVersion;
    public AiCapabilities Capabilities => new(false, false, false, false);
    public JsonElement ConfigurationSchema => JsonSerializer.SerializeToElement(new { type = "object" });
    public IAiProviderFactory Factory => this;
    public string Kind => Id;
    public IAiProvider Create(ProviderSettings settings) => this;
    public Task ValidateAsync(CancellationToken token) => Task.CompletedTask;
    public Task<IReadOnlyList<AiModel>> DiscoverAsync(CancellationToken token) =>
        Task.FromResult<IReadOnlyList<AiModel>>([new("echo")]);

    public Task<AiResponse> GenerateAsync(AiRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (request.StructuredOutputSchema.ValueKind == JsonValueKind.Object || request.StreamingEnabled
            || request.ContextBudget != 0 || request.ToolDefinitions is { Count: > 0 })
            throw new NotSupportedException("The sample provider accepts plain-text prompts only.");
        return Task.FromResult(new AiResponse(string.Join("\n", request.Messages.Select(message => message.Content)),
            "stop", null, null, TimeSpan.Zero));
    }
}

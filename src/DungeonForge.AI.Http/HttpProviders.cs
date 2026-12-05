using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DungeonForge.AI.Contracts;

namespace DungeonForge.AI.Http;

public sealed class HttpProviderFactory(string kind) : IAiProviderFactory
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    public string Kind { get; } = kind;
    public IAiProvider Create(ProviderSettings settings) => new HttpProvider(Client, settings, Kind == "ollama");
}

public sealed class HttpProvider(HttpClient client, ProviderSettings settings, bool ollama) : IAiProvider
{
    public AiCapabilities Capabilities => new(true, true, ollama, true);

    public async Task ValidateAsync(CancellationToken token) => await DiscoverAsync(token);

    public async Task<IReadOnlyList<AiModel>> DiscoverAsync(CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        using var message = CreateMessage(HttpMethod.Get, ollama ? "api/tags" : "models");
        using var response = await client.SendAsync(message, timeout.Token);
        EnsureSuccess(response);
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(timeout.Token), cancellationToken: timeout.Token);
        return json.RootElement.GetProperty(ollama ? "models" : "data").EnumerateArray()
            .Where(model => !ollama || (Number(model, "size") > 0 && !model.TryGetProperty("remote_host", out _)
                && !model.TryGetProperty("remote_model", out _) && !(String(model, "name") ?? "").EndsWith("-cloud", StringComparison.OrdinalIgnoreCase)))
            .Select(model => new AiModel(String(model, ollama ? "name" : "id") ?? throw new JsonException("Missing model identifier."),
                Number(model, "size"), String(model, "digest"),
                model.TryGetProperty("details", out var details) ? (int?)Number(details, "context_length") : null))
            .ToArray();
    }

    public async Task<AiResponse> GenerateAsync(AiRequest request, CancellationToken token)
    {
        if (request.ToolDefinitions is { Count: > 0 })
            throw new NotSupportedException("Tool definitions are not supported by this adapter.");
        if (!ollama && request.ContextBudget != 0)
            throw new NotSupportedException("The compatible API does not expose a context-window setting. Set the context budget to 0.");
        var installed = ollama
            ? (await DiscoverAsync(token)).FirstOrDefault(model => model.Id == request.ModelId)
            : null;
        if (ollama && installed is null)
            throw new InvalidOperationException("Choose a locally installed Ollama model from discovery.");

        var messages = new[] { new AiMessage("system", request.SystemPrompt) }.Concat(request.Messages);
        var payload = new Dictionary<string, object?>
        {
            ["model"] = request.ModelId, ["messages"] = messages, ["stream"] = request.StreamingEnabled
        };
        var sampling = new Dictionary<string, object>();
        if (request.Temperature is { } temperature) sampling["temperature"] = temperature;
        if (request.TopP is { } topP) sampling["top_p"] = topP;
        if (request.Seed is { } seed) sampling["seed"] = seed;
        if (request.StopSequences is { Count: > 0 } stops) sampling["stop"] = stops;
        bool hasSchema = request.StructuredOutputSchema.ValueKind == JsonValueKind.Object;
        if (ollama)
        {
            sampling["num_predict"] = request.MaxOutputTokens;
            if (request.ContextBudget > 0) sampling["num_ctx"] = request.ContextBudget;
            payload["options"] = sampling;
            payload["think"] = request.ReasoningEffort is { } effort && effort != "none" ? effort : false;
            if (hasSchema) payload["format"] = request.StructuredOutputSchema;
        }
        else
        {
            foreach (var option in sampling) payload[option.Key] = option.Value;
            payload["max_tokens"] = request.MaxOutputTokens;
            if (request.ReasoningEffort is { } effort) payload["reasoning_effort"] = effort;
            if (hasSchema) payload["response_format"] = new
            {
                type = "json_schema",
                json_schema = new { name = "artifact", strict = true, schema = request.StructuredOutputSchema }
            };
            if (request.StreamingEnabled) payload["stream_options"] = new { include_usage = true };
        }

        using var message = CreateMessage(HttpMethod.Post, ollama ? "api/chat" : "chat/completions");
        message.Content = JsonContent.Create(payload);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(request.Timeout);
        var watch = Stopwatch.StartNew();
        try
        {
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            EnsureSuccess(response);
            using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            var content = new StringBuilder();
            int? input = null, output = null;
            string? finish = null;
            void Read(JsonElement root, bool streaming)
            {
                if (root.TryGetProperty("error", out _)) throw new InvalidOperationException("Provider returned a generation error.");
                if (ollama)
                {
                    if (root.TryGetProperty("message", out var chunk)) content.Append(String(chunk, "content"));
                    finish = String(root, "done_reason") ?? finish;
                    input = (int?)Number(root, "prompt_eval_count") ?? input;
                    output = (int?)Number(root, "eval_count") ?? output;
                    return;
                }
                if (root.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
                {
                    var choice = choices[0];
                    finish = String(choice, "finish_reason") ?? finish;
                    if (choice.TryGetProperty(streaming ? "delta" : "message", out var chunk)) content.Append(String(chunk, "content"));
                }
                if (root.TryGetProperty("usage", out var usage) && usage.ValueKind == JsonValueKind.Object)
                {
                    input = (int?)Number(usage, "prompt_tokens") ?? input;
                    output = (int?)Number(usage, "completion_tokens") ?? output;
                }
            }

            if (request.StreamingEnabled)
            {
                using var reader = new StreamReader(stream);
                while (await reader.ReadLineAsync(timeout.Token) is { } line)
                {
                    if (!ollama && !line.StartsWith("data:", StringComparison.Ordinal)) continue;
                    var data = ollama ? line.Trim() : line[5..].Trim();
                    if (data == "[DONE]") break;
                    if (data.Length == 0) continue;
                    using var chunk = JsonDocument.Parse(data);
                    Read(chunk.RootElement, true);
                }
                if (finish is null) throw new IOException("Provider stream ended before reporting completion.");
            }
            else
            {
                using var document = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);
                Read(document.RootElement, false);
            }
            string outputText = content.ToString();
            JsonElement? structured = null;
            string[]? validationErrors = null;
            if (hasSchema)
            {
                try
                {
                    using var parsed = JsonDocument.Parse(outputText);
                    structured = parsed.RootElement.Clone();
                }
                catch (JsonException error) { validationErrors = [error.Message]; }
            }
            return new(outputText, finish, input, output, watch.Elapsed, StructuredOutput: structured,
                ProviderMetadata: installed?.Version is { } version ? new Dictionary<string, string> { ["modelVersion"] = version } : null,
                ValidationErrors: validationErrors);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("Generation exceeded the configured provider timeout.");
        }
    }

    private HttpRequestMessage CreateMessage(HttpMethod method, string path) =>
        new(method, new Uri(new Uri(settings.Endpoint.AbsoluteUri.TrimEnd('/') + "/"), path));

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Provider returned HTTP {(int)response.StatusCode}. Check endpoint, model, and parameter support.",
                null, response.StatusCode);
    }

    private static string? String(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    private static long? Number(JsonElement json, string name) =>
        json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var result) ? result : null;
}

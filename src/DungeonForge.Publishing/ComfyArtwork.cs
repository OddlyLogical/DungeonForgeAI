using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DungeonForge.Publishing;

// A local Stable Diffusion checkpoint with the standard ComfyUI text-to-image nodes.
public sealed class ComfyArtwork(HttpClient client, string checkpoint)
{
    public static ComfyArtwork FromConfiguration(HttpClient client)
    {
        string? checkpoint = Environment.GetEnvironmentVariable("DUNGEONFORGE_COMFY_CHECKPOINT");
        if (string.IsNullOrWhiteSpace(checkpoint))
            throw new InvalidOperationException("Set DUNGEONFORGE_COMFY_CHECKPOINT to a local ComfyUI checkpoint filename.");
        return new(client, checkpoint);
    }

    public async Task<byte[]> GenerateAsync(string brief, int seed, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(8));
        var ct = deadline.Token;
        try
        {
            const string server = "http://127.0.0.1:8188";
            var graph = JsonNode.Parse("""
                {
                  "1":{"class_type":"CheckpointLoaderSimple","inputs":{"ckpt_name":""}},
                  "2":{"class_type":"CLIPTextEncode","inputs":{"clip":["1",1],"text":""}},
                  "3":{"class_type":"CLIPTextEncode","inputs":{"clip":["1",1],"text":"letters, logos, watermarks"}},
                  "4":{"class_type":"EmptyLatentImage","inputs":{"width":832,"height":576,"batch_size":1}},
                  "5":{"class_type":"KSampler","inputs":{"model":["1",0],"positive":["2",0],"negative":["3",0],"latent_image":["4",0],"seed":0,"steps":24,"cfg":6,"sampler_name":"euler","scheduler":"normal","denoise":1}},
                  "6":{"class_type":"VAEDecode","inputs":{"samples":["5",0],"vae":["1",2]}},
                  "7":{"class_type":"SaveImage","inputs":{"images":["6",0],"filename_prefix":"DungeonForge"}}
                }
                """)!;
            graph["1"]!["inputs"]!["ckpt_name"] = checkpoint;
            graph["2"]!["inputs"]!["text"] = brief;
            graph["5"]!["inputs"]!["seed"] = seed;
            using var request = new StringContent(JsonSerializer.Serialize(new { prompt = graph }), System.Text.Encoding.UTF8, "application/json");
            using var submission = await client.PostAsync(server + "/prompt", request, ct);
            if (!submission.IsSuccessStatusCode)
                throw new InvalidOperationException($"ComfyUI rejected the artwork request ({(int)submission.StatusCode}). Check the checkpoint and ComfyUI log.");
            var response = await submission.Content.ReadFromJsonAsync<JsonElement>(ct);
            string id = Guid.Parse(response.GetProperty("prompt_id").GetString()!).ToString();
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
                var history = await client.GetFromJsonAsync<JsonElement>($"{server}/history/{id}", ct);
                if (!history.TryGetProperty(id, out var job)) continue;
                if (!job.GetProperty("outputs").TryGetProperty("7", out var output))
                    throw new InvalidOperationException("ComfyUI returned no artwork. Check its execution log.");
                var image = output.GetProperty("images")[0];
                string Query(string key) => Uri.EscapeDataString(image.GetProperty(key).GetString()!);
                return await client.GetByteArrayAsync($"{server}/view?filename={Query("filename")}&subfolder={Query("subfolder")}&type={Query("type")}", ct);
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("ComfyUI artwork generation timed out.");
        }
        catch (HttpRequestException error)
        {
            throw new InvalidOperationException("ComfyUI artwork request failed at 127.0.0.1:8188. Check that ComfyUI is running.", error);
        }
    }
}


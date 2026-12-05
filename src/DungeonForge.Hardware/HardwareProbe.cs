using System.Management;
using System.Runtime.Versioning;

namespace DungeonForge.Hardware;

public record HardwareInfo(string Cpu, int? Cores, int? Threads, long? RamMiB, long? FreeRamMiB,
    long? DiskMiB, string Gpus, IReadOnlyList<GpuMemory> VideoMemory, bool ComfyAvailable)
{
    public string Recommendation => Math.Max(FreeRamMiB ?? 0, VideoMemory.MaxBy(gpu => gpu.FreeMiB)?.FreeMiB ?? 0) >= 6000
        ? "Try a locally installed 7–8B quantized model at 8K context, or a 3B model for speed."
        : "Start with a locally installed 1–3B quantized model at 4K context.";
}

[SupportedOSPlatform("windows")]
public static class HardwareProbe
{
    public static async Task<HardwareInfo> ReadAsync(string dataPath, CancellationToken token)
    {
        var cpu = Query("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor",
            row => (Name: (string)row["Name"], Cores: (uint)row["NumberOfCores"], Threads: (uint)row["NumberOfLogicalProcessors"]));
        var ram = Query("SELECT TotalVisibleMemorySize, FreePhysicalMemory FROM Win32_OperatingSystem",
            row => (Total: Convert.ToInt64(row["TotalVisibleMemorySize"]) / 1024, Free: Convert.ToInt64(row["FreePhysicalMemory"]) / 1024));
        var gpus = Query("SELECT Name FROM Win32_VideoController", row => (string)row["Name"]);
        var videoMemory = await NvidiaProbe.ReadAsync(token);
        long? disk = null;
        try { disk = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dataPath))!).AvailableFreeSpace / 1048576; }
        catch (IOException) { }
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
        { Timeout = TimeSpan.FromSeconds(2) };
        bool comfy = false;
        try
        {
            using var response = await client.GetAsync("http://127.0.0.1:8188/system_stats", token);
            comfy = response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
        return new(cpu.Count == 0 ? "Unknown" : string.Join(", ", cpu.Select(c => c.Name)),
            cpu.Count == 0 ? null : cpu.Sum(c => (int)c.Cores),
            cpu.Count == 0 ? null : cpu.Sum(c => (int)c.Threads),
            ram.Count == 0 ? null : ram[0].Total, ram.Count == 0 ? null : ram[0].Free, disk,
            gpus.Count == 0 ? "Unknown" : string.Join(", ", gpus), videoMemory, comfy);
    }

    private static List<T> Query<T>(string query, Func<ManagementObject, T> select)
    {
        var results = new List<T>();
        try
        {
            using var search = new ManagementObjectSearcher(query);
            using var rows = search.Get();
            foreach (ManagementObject row in rows)
                using (row) results.Add(select(row));
        }
        catch (Exception error) when (error is ManagementException or UnauthorizedAccessException or InvalidCastException or NullReferenceException) { }
        return results;
    }
}

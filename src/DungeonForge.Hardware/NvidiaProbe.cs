using System.Diagnostics;
using System.Globalization;

namespace DungeonForge.Hardware;

public record GpuMemory(string Name, long TotalMiB, long FreeMiB);

internal static class NvidiaProbe
{
    internal static async Task<GpuMemory[]> ReadAsync(CancellationToken token)
    {
        string executable = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");
        if (!File.Exists(executable)) return [];

        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                Arguments = "--query-gpu=name,memory.total,memory.free --format=csv,noheader,nounits",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            });
            if (process is null) return [];
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            string report = await process.StandardOutput.ReadToEndAsync(timeout.Token);
            var gpus = new List<GpuMemory>();
            foreach (var line in report.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = line.Split(',', StringSplitOptions.TrimEntries);
                if (parts.Length == 3
                    && long.TryParse(parts[1], CultureInfo.InvariantCulture, out long total)
                    && long.TryParse(parts[2], CultureInfo.InvariantCulture, out long free))
                    gpus.Add(new(parts[0], total, free));
            }
            return [.. gpus];
        }
        catch (System.ComponentModel.Win32Exception) { return []; }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return []; }
    }
}

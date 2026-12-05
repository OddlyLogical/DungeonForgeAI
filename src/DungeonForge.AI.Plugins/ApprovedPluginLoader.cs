using System.Reflection;
using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json;
using DungeonForge.AI.Contracts;

namespace DungeonForge.AI.Plugins;

public sealed record PluginApproval(string Id, string Version, int SdkMajorVersion, string AssemblyFile,
    string Sha256, string EntryType);

public static class ApprovedPluginLoader
{
    public static IReadOnlyList<IAiProviderFactory> Load(string directory, IReadOnlyList<PluginApproval> approvals)
    {
        var factories = new List<IAiProviderFactory>();
        foreach (var approval in approvals)
        {
            if (approval.SdkMajorVersion != ProviderSdk.MajorVersion)
                throw new InvalidOperationException($"Plugin {approval.Id} targets an unsupported provider SDK.");
            if (string.IsNullOrWhiteSpace(approval.AssemblyFile) || Path.GetFileName(approval.AssemblyFile) != approval.AssemblyFile
                || !approval.AssemblyFile.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("An approved plugin assembly must be a DLL filename in the plugin directory.");

            byte[] bytes = File.ReadAllBytes(Path.Combine(directory, approval.AssemblyFile));
            if (!string.Equals(Convert.ToHexString(SHA256.HashData(bytes)), approval.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Approved hash mismatch for plugin {approval.Id}.");

            var context = new PluginLoadContext(approval.Id);
            using var stream = new MemoryStream(bytes, writable: false);
            var assembly = context.LoadFromStream(stream);
            var entry = assembly.GetType(approval.EntryType, throwOnError: true)!;
            if (!typeof(IProviderPlugin).IsAssignableFrom(entry) || entry.IsAbstract)
                throw new InvalidOperationException($"Plugin {approval.Id} has an invalid entry type.");
            var plugin = (IProviderPlugin)Activator.CreateInstance(entry)!;
            if (plugin.Id != approval.Id || plugin.Version != Version.Parse(approval.Version)
                || plugin.SdkMajorVersion != approval.SdkMajorVersion || plugin.Factory.Kind != plugin.Id)
                throw new InvalidOperationException($"Plugin {approval.Id} metadata does not match its approval.");
            factories.Add(plugin.Factory);
        }
        return factories;
    }

    public static IReadOnlyList<IAiProviderFactory> LoadConfigured()
    {
        string? directory = Environment.GetEnvironmentVariable("DUNGEONFORGE_PLUGIN_DIR");
        string? approvalsFile = Environment.GetEnvironmentVariable("DUNGEONFORGE_PLUGIN_APPROVALS");
        if (directory is null && approvalsFile is null) return [];
        if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(approvalsFile))
            throw new InvalidOperationException("Set both the plugin directory and the explicit approvals file.");
        var approvals = JsonSerializer.Deserialize<PluginApproval[]>(File.ReadAllText(approvalsFile))
            ?? throw new JsonException("The plugin approvals file must contain an array.");
        return Load(directory, approvals);
    }

    private sealed class PluginLoadContext(string name) : AssemblyLoadContext(name)
    {
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            var contracts = typeof(IProviderPlugin).Assembly;
            return AssemblyName.ReferenceMatchesDefinition(assemblyName, contracts.GetName()) ? contracts : null;
        }
    }
}

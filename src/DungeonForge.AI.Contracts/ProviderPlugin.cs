using System.Text.Json;

namespace DungeonForge.AI.Contracts;

public static class ProviderSdk
{
    public const int MajorVersion = 1;
}

public interface IProviderPlugin
{
    string Id { get; }
    Version Version { get; }
    int SdkMajorVersion { get; }
    AiCapabilities Capabilities { get; }
    JsonElement ConfigurationSchema { get; }
    IAiProviderFactory Factory { get; }
}

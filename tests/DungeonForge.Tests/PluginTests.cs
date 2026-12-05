using System.Security.Cryptography;
using DungeonForge.AI.Contracts;
using DungeonForge.AI.Plugins;

namespace DungeonForge.Tests;

public sealed class PluginTests
{
    [Fact]
    public async Task ApprovedAssemblyProvidesAFactoryWithoutStaticRegistration()
    {
        var approval = SampleApproval();
        var factory = Assert.Single(ApprovedPluginLoader.Load(AppContext.BaseDirectory, [approval]));
        var registry = new ProviderRegistry([factory]);
        var provider = registry.Resolve(new("example", approval.Id, new("http://127.0.0.1")));
        Assert.Equal("echo", Assert.Single(await provider.DiscoverAsync(CancellationToken.None)).Id);
        var response = await provider.GenerateAsync(new("example", "echo", "", [new("user", "A secret vault")],
            null, 100, 0, default, TimeSpan.FromSeconds(1), Guid.NewGuid()), CancellationToken.None);
        Assert.Equal("A secret vault", response.Content);
    }

    [Fact]
    public void RejectsIncorrectHashAndUnsupportedSdk()
    {
        var approval = SampleApproval();
        Assert.Throws<InvalidOperationException>(() =>
            ApprovedPluginLoader.Load(AppContext.BaseDirectory, [approval with { Sha256 = new string('0', 64) }]));
        Assert.Throws<InvalidOperationException>(() =>
            ApprovedPluginLoader.Load(AppContext.BaseDirectory, [approval with { SdkMajorVersion = 999 }]));
    }

    private static PluginApproval SampleApproval()
    {
        const string file = "DungeonForge.SampleProvider.dll";
        var hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, file))));
        return new("sample-echo", "1.0.0", ProviderSdk.MajorVersion, file, hash, "DungeonForge.SampleProvider.ExamplePlugin");
    }
}

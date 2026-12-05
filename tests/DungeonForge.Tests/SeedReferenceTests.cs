using System.Text.Json;
using DungeonForge.Core;
using DungeonForge.Orchestration;

namespace DungeonForge.Tests;

public sealed class SeedReferenceTests
{
    [Fact]
    public void RoundTripsShortModelReferencesToPersistentSeedIds()
    {
        var seeds = CreativeSeed.Parse("+ Betrayal\n- Dragons");
        var keys = new SeedReferences(seeds);
        using var json = JsonDocument.Parse("""{"seedEvidence":[{"seedId":"S2","evidence":"No dragons are present."}]}""");
        var stored = keys.ForStorage(json.RootElement);
        Assert.Equal(seeds[1].Id, stored.GetProperty("seedEvidence")[0].GetProperty("seedId").GetGuid());
        Assert.Equal("S2", keys.ForPrompt(stored).GetProperty("seedEvidence")[0].GetProperty("seedId").GetString());
    }

    [Fact]
    public void RejectsReferencesToUnknownSeeds()
    {
        var keys = new SeedReferences(CreativeSeed.Parse("Betrayal"));
        using var json = JsonDocument.Parse("""{"interpretations":[{"seedId":"S9"}]}""");
        Assert.Throws<JsonException>(() => keys.ForStorage(json.RootElement));
    }
}

using System.Text.Json;
using DungeonForge.Core;
using DungeonForge.Orchestration;

namespace DungeonForge.Tests;

public sealed class ExclusionTests
{
    [Theory]
    [InlineData("Three dragons protect the vault.")]
    [InlineData("The dragon blocks the door.")]
    [InlineData("A DRAGON'S theft starts the quest.")]
    public void RejectsExcludedCreaturesInNestedNarrative(string scene)
    {
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            chapters = new[] { new { objective = scene } },
            seedEvidence = new[] { "The reviewer says there are no dragons." }
        }));
        Assert.Throws<JsonException>(() => NarrativeConstraints.ValidateExclusions(json.RootElement, CreativeSeed.Parse("- Dragons")));
    }

    [Fact]
    public void AllowsExclusionEvidenceAndUnrelatedWords()
    {
        using var json = JsonDocument.Parse("""
            {"chapters":[{"objective":"Find the snapdragon."}],"seedEvidence":["There are no dragons."]}
            """);
        NarrativeConstraints.ValidateExclusions(json.RootElement, CreativeSeed.Parse("- Dragons"));
    }
}

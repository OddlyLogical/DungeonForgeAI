using System.Text.Json;
using DungeonForge.Core;
using DungeonForge.Orchestration;

namespace DungeonForge.Tests;

public sealed class ChapterChecksTests
{
    [Fact]
    public void ExpandsFixedHighChallengeIntoThreeLinkedSteps()
    {
        using var generated = JsonDocument.Parse("""
            {"chain":{"firstClue":{"location":"Gate","observation":"Blue triangle."},
            "secondClue":{"location":"Statue","observation":"Blue means east."},
            "thirdClue":{"location":"East door","observation":"Triangle requires iron."},
            "fourthClue":{"location":"Latch","observation":"Iron opens the lower latch."},
            "firstInference":"Take the east door.","secondInference":"Bring iron.",
            "finalInference":"Use iron on the lower latch."}}
            """);
        var chapter = ChapterChecks.ExpandChain(generated.RootElement);
        Assert.Equal(4, chapter.GetProperty("clues").GetArrayLength());
        Assert.Equal("D1", chapter.GetProperty("deductions")[1].GetProperty("requires")[0].GetString());
        Assert.Equal("D2", chapter.GetProperty("deductions")[2].GetProperty("requires")[0].GetString());
        Assert.False(chapter.TryGetProperty("chain", out _));
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(0, 1, false)]
    [InlineData(5, 0, false)]
    [InlineData(5, 1, true)]
    [InlineData(10, 2, false)]
    [InlineData(10, 3, true)]
    public void ChecksFixedChallengeAgainstActualDependencyDepth(int challenge, int steps, bool valid)
    {
        var adventure = new Adventure(Guid.NewGuid(), "Vault", [], new("local", "mock", "http://localhost", "test"),
            1, DateTimeOffset.UtcNow, MinimumChallenge: challenge, MaximumChallenge: challenge);
        var chapter = JsonSerializer.SerializeToElement(new
        {
            directDisclosure = "Take the key from the hook.",
            encounters = new[] { "Gate", "Vault" },
            choices = new[] { "Ask", "Sneak" },
            clues = new[] { new { id = "C1" } },
            deductions = Enumerable.Range(1, steps).Select(i => new
            {
                id = $"D{i}", requires = new[] { i == 1 ? "C1" : $"D{i - 1}" }
            })
        });
        if (valid) ChapterChecks.Validate(chapter, adventure);
        else Assert.Throws<JsonException>(() => ChapterChecks.Validate(chapter, adventure));
    }
}

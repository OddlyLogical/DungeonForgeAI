using System.Text.Json;
using System.Text.Json.Nodes;
using DungeonForge.Core;

namespace DungeonForge.Tests;

public sealed class ChallengeRangeTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0, 10)]
    [InlineData(5, 5)]
    [InlineData(10, 10)]
    public void AcceptsEndpointsAndIdenticalBounds(int lower, int upper)
    {
        var adventure = MakeAdventure() with { MinimumChallenge = lower, MaximumChallenge = upper };
        adventure.ValidateChallengeRange();
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(5, 11)]
    [InlineData(8, 2)]
    public void RejectsOutOfRangeOrReversedBounds(int lower, int upper)
    {
        var adventure = MakeAdventure() with { MinimumChallenge = lower, MaximumChallenge = upper };
        Assert.Throws<ArgumentException>(adventure.ValidateChallengeRange);
    }

    [Fact]
    public void OlderAdventuresUseTheDefaultChallengeRange()
    {
        var document = JsonSerializer.SerializeToNode(MakeAdventure())!.AsObject();
        document.Remove(nameof(Adventure.MinimumChallenge));
        document.Remove(nameof(Adventure.MaximumChallenge));
        var adventure = document.Deserialize<Adventure>();
        Assert.NotNull(adventure);
        Assert.Equal(3, adventure.MinimumChallenge);
        Assert.Equal(7, adventure.MaximumChallenge);
    }



    private static Adventure MakeAdventure() => new(Guid.NewGuid(), "Test", [],
        new("local", "mock", "http://127.0.0.1", "test-model"), 1, DateTimeOffset.UtcNow);
}

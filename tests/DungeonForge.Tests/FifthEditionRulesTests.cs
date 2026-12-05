using System.Text.Json;
using DungeonForge.Core;
using DungeonForge.Orchestration;

namespace DungeonForge.Tests;

public sealed class FifthEditionRulesTests
{
    private static Adventure Party(int minimum = 0, int maximum = 0) => new(
        Guid.NewGuid(), "Test", [], new("test", "mock", "http://localhost", "mock"), 1, DateTimeOffset.UtcNow,
        MinimumChallenge: minimum, MaximumChallenge: maximum, PartyLevel: 3, PartySize: 4);

    [Fact]
    public void UsesPartyLevelAndSizeIndependentlyOfPuzzleChallenge()
    {
        Assert.Equal((600, 900, 1600), FifthEditionRules.Budget(Party()));
        Assert.Equal(FifthEditionRules.Budget(Party(0, 0)), FifthEditionRules.Budget(Party(10, 10)));
        Assert.Equal((150, 225, 400), FifthEditionRules.Budget(Party() with { PartySize = 1 }));
    }

    [Fact]
    public void ExpandsFixedProfilesAndTotalsCombatXp()
    {
        var item = Expand(3, 12, 6);
        Assert.Equal(600, item.GetProperty("combatXp").GetInt32());
        Assert.Equal("Low", item.GetProperty("combatBudgetBand").GetString());
        var block = item.GetProperty("creatures")[0].GetProperty("statBlock");
        Assert.Equal(18, block.GetProperty("ac").GetInt32());
        Assert.Equal(33, block.GetProperty("hp").GetInt32());
        Assert.Equal("1d6", item.GetProperty("hazards")[0].GetProperty("damageDice").GetString());
    }

    [Theory]
    [InlineData(9, 12, 6)]
    [InlineData(1, 31, 6)]
    [InlineData(1, 12, 7)]
    public void RejectsOversizedCombatInvalidDcAndInvalidDice(int count, int dc, int sides) =>
        Assert.Throws<JsonException>(() => Expand(count, dc, sides));

    [Fact]
    public void RejectsSavingThrowsWithSkillProficiency()
    {
        using var chapter = JsonDocument.Parse("""{"encounters":[{"location":"Gate"}]}""");
        using var request = JsonDocument.Parse("""
            {"encounters":[{"number":1,"creatures":[],"rolls":[{"kind":"save","dc":13,"proficiency":"Perception"}],"hazards":[]}]}
            """);
        Assert.Throws<JsonException>(() => FifthEditionRules.AddMechanics(request.RootElement, chapter.RootElement, Party()));
    }

    [Fact]
    public void UsesChapterFallbackWhenMechanicsRequireRepeatingTheFailedAttempt()
    {
        using var chapter = JsonDocument.Parse("""{"fallback":"Take the visible side passage."}""");
        var block = System.Text.Json.Nodes.JsonNode.Parse("""
            {"encounters":[{"failForward":"Return to try again."}]}
            """)!.AsObject();
        var resolved = FifthEditionRules.KeepPlayMoving(block, chapter.RootElement);
        Assert.Contains("Take the visible side passage.", resolved["encounters"]![0]!["failForward"]!.GetValue<string>());
    }

    private static JsonElement Expand(int count, int dc, int sides)
    {
        using var chapter = JsonDocument.Parse("""{"encounters":[{"location":"Gate"}]}""");
        using var request = JsonDocument.Parse($$"""
            {"encounters":[{"number":1,"creatures":[{"profile":"animated-armor","count":{{count}}}],
            "rolls":[{"dc":{{dc}}}],"hazards":[{"saveDc":12,"diceCount":1,"diceSides":{{sides}}}]}]}
            """);
        return FifthEditionRules.AddMechanics(request.RootElement, chapter.RootElement, Party()).GetProperty("encounters")[0];
    }
}

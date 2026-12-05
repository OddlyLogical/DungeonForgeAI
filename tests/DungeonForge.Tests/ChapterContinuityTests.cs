using System.Text.Json;
using DungeonForge.Orchestration;

namespace DungeonForge.Tests;

public sealed class ChapterContinuityTests
{
    [Fact]
    public void FinaleUsesApprovedEndings()
    {
        var endings = JsonSerializer.SerializeToElement(new[] { "Destroy the relic.", "Release the spirit." });
        var plan = new ChapterPlan(1, "Finale", default, null, default, default, endings, []);
        using var input = JsonDocument.Parse("""{"carryover":[],"choices":[{"approach":"Destroy it"}]}""");
        var finale = ChapterContinuity.Apply(plan, input.RootElement);
        Assert.Equal($"Destroy the relic.{Environment.NewLine}Release the spirit.", finale.GetProperty("transition").GetString());
    }

    [Theory]
    [InlineData("The gate", "The story ends here.")]
    public void RejectsMissingHandoffs(string? next, string transition)
    {
        var chapter = JsonSerializer.SerializeToElement(new { transition, carryover = Array.Empty<object>() });
        var plan = new ChapterPlan(1, "The path", default, next, default, default, null, []);
        Assert.Throws<JsonException>(() => ChapterContinuity.Apply(plan, chapter));
    }

    [Theory]
    [InlineData("""[{"choiceId":"CH1-C1","effect":"The guard opens the gate."}]""")]
    [InlineData("""[{"choiceId":"CH1-C1","effect":"The guard opens the gate."},{"choiceId":"CH1-C1","effect":"The guard refuses to help."}]""")]
    [InlineData("""[{"choiceId":"CH1-C1","effect":"The guard opens the gate."},{"choiceId":"CH9-C1","effect":"The guard refuses to help."}]""")]
    public void RejectsMissingRepeatedAndUnknownCarryover(string carryover)
    {
        using var document = JsonDocument.Parse($$"""{"carryover":{{carryover}}}""");
        var plan = new ChapterPlan(2, "The gate", default, null, default, default, null,
            [new("CH1-C1", "Bargain", "The guard trusts the group"),
             new("CH1-C2", "Sneak", "The guard is suspicious")]);
        Assert.Throws<JsonException>(() => ChapterContinuity.Apply(plan, document.RootElement));
    }
}

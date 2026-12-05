using System.Text.Json;
using DungeonForge.Core;
using DungeonForge.Orchestration;

namespace DungeonForge.Tests;

public sealed class PlaytestChecksTests
{
    [Theory]
    [InlineData(2, 90, true)]
    [InlineData(3, 90, false)]
    [InlineData(2, 0, false)]
    public void ChecksEncounterTargetsAndTiming(int encounter, int estimatedMinutes, bool valid)
    {
        using var chapter = JsonDocument.Parse("""{"encounters":[{},{}]}""");
        var report = JsonSerializer.SerializeToElement(new
        {
            optionalRoute = new { estimatedMinutes },
            directRoute = new { estimatedMinutes = 65 },
            notes = new[] { new { encounter, text = "Repeat the clue after a failed check." } }
        });
        var adventure = new Adventure(Guid.NewGuid(), "Harvest", [], new("local", "mock", "http://localhost", "test"),
            1, DateTimeOffset.UtcNow);
        void Validate() => AdventureRunner.ValidatePlaytest(report, chapter.RootElement, adventure);

        if (valid) Validate();
        else Assert.Throws<JsonException>(Validate);
    }
}

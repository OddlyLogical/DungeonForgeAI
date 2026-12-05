using System.Text.Json;
using DungeonForge.Orchestration;

namespace DungeonForge.Tests;

public sealed class StoryBibleTests
{
    [Fact]
    public void ReportsContradictionsAndPreservesTheFirstChapter()
    {
        var accepted = Chapter("Hollow Rider", "Midnight");
        var draft = Chapter(" hollow  rider ", "Dusk");

        var error = Assert.Throws<JsonException>(() => StoryBible.Collect([accepted, draft]));
        Assert.Contains("Midnight", error.Message);
        Assert.Contains("chapter 1", error.Message);

        var canon = Assert.Single(StoryBible.Collect([accepted, Chapter("hollow rider", " midnight ")]));
        Assert.Equal("Midnight", canon.Value);
        Assert.Equal(1, canon.EstablishedInChapter);
        Assert.Equal(Assert.Single(StoryBible.Collect([accepted])).Id, canon.Id);
        Assert.Empty(StoryBible.Collect([JsonSerializer.SerializeToElement(new { chapter = "Legacy" })]));
    }

    [Theory]
    [InlineData("The Hollow Rider crosses the orchard gate at dusk.", false)]
    [InlineData("The Hollow Rider crosses the orchard gate at midnight.", true)]
    [InlineData("The heroes cross the orchard gate at dusk.", true)]
    [InlineData("The Hollow Rider waits by the orchard gate at dusk.", true)]
    public void ChecksExplicitCrossingTimesInReadAloud(string text, bool valid)
    {
        var accepted = Chapter("Hollow Rider", "Midnight");
        var draft = JsonSerializer.SerializeToElement(new { readAloud = text });
        void Check() => StoryBible.CheckReadAloud(draft, StoryBible.Collect([accepted]));
        if (valid) Check();
        else Assert.Contains("establishes Midnight", Assert.Throws<JsonException>(Check).Message);
    }

    private static JsonElement Chapter(string entity, string value) => JsonSerializer.SerializeToElement(new
    {
        canonFacts = new[] { new { kind = "character", entity, property = "Orchard gate crossing time", value } }
    });
}

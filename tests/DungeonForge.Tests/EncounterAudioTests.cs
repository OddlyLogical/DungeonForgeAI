using System.Text.Json;
using DungeonForge.Publishing;

namespace DungeonForge.Tests;

public sealed class EncounterAudioTests
{
    [Fact]
    public void MissingEmbeddedAudioLeavesExistingExportIntact()
    {
        using var source = JsonDocument.Parse("""{"playableChapters":[{"encounters":[{}]}]}""");
        string file = Path.Combine(Path.GetTempPath(), $"dungeonforge-{Guid.NewGuid():N}.pdf");
        var options = new PublicationOptions(null, null, null,
            AudioCues: [new(1, 1, "Bell", "bell.wav", "When they touch the mural.")],
            EmbeddedAudioFolder: Path.ChangeExtension(file, null));
        try
        {
            File.WriteAllText(file, "Existing export");
            Assert.Throws<FileNotFoundException>(() => AdventurePdf.ExportGameMaster(source.RootElement, file, options));
            Assert.Equal("Existing export", File.ReadAllText(file));
        }
        finally { File.Delete(file); }
    }

    [Theory]
    [InlineData(1, 1, "../bell.wav")]
    [InlineData(1, 1, "bell.pdf")]
    [InlineData(1, 2, "bell.wav")]
    public void RejectsInvalidCueTargetsBeforeWriting(int chapter, int encounter, string fileName)
    {
        using var source = JsonDocument.Parse("""{"playableChapters":[{"encounters":[{}]}]}""");
        var options = new PublicationOptions(null, null, null,
            AudioCues: [new(chapter, encounter, "Bell", fileName, "When the party touches the mural.")]);
        string file = Path.Combine(Path.GetTempPath(), $"dungeonforge-{Guid.NewGuid():N}.pdf");
        try
        {
            Assert.Throws<InvalidOperationException>(() => AdventurePdf.ExportGameMaster(source.RootElement, file, options));
            Assert.False(File.Exists(file));
        }
        finally { File.Delete(file); }
    }
}

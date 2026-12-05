using System.Text.Json;
using DungeonForge.Publishing;

namespace DungeonForge.Tests;

public sealed class EncounterRevisionTests
{
    [Fact]
    public void RejectsADuplicateEncounterRevisionBeforeWriting()
    {
        using var source = JsonDocument.Parse("""{"playableChapters":[{"encounters":[{}]}]}""");
        var revision = new EncounterRevision(1, 1, "Stop there.", null, null, null, null);
        var options = new PublicationOptions(null, null, null, EncounterRevisions: [revision, revision]);
        string file = Path.Combine(Path.GetTempPath(), $"dungeonforge-{Guid.NewGuid():N}.pdf");
        try
        {
            var error = Assert.Throws<InvalidOperationException>(() => AdventurePdf.ExportGameMaster(source.RootElement, file, options));
            Assert.Contains("Duplicate GM revision", error.Message);
            Assert.False(File.Exists(file));
        }
        finally { File.Delete(file); }
    }
}

using System.Text.Json;
using DungeonForge.Publishing;
using PdfSharp.Pdf.IO;

namespace DungeonForge.Tests;

public sealed class AdventurePdfTests
{
    [Fact]
    public void PlayerHandoutOpensAsAOnePagePdf()
    {
        string file = Path.Combine(Path.GetTempPath(), $"dungeonforge-{Guid.NewGuid():N}.pdf");
        try
        {
            AdventurePdf.ExportPlayer("The Test Monastery", file,
                new PlayerBrief("The party reaches the ruins.", [new("Gate", "Two roads meet here.")]));
            using var pdf = PdfReader.Open(file, PdfDocumentOpenMode.Import);
            Assert.Equal(1, pdf.PageCount);
            Assert.Equal("The Test Monastery", pdf.Info.Title);
            Assert.Equal("Player handout", pdf.Info.Subject);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void EncounterIllustrationPathsResolveWithoutACover()
    {
        string file = Path.Combine(Path.GetTempPath(), $"dungeonforge-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(file, """
                {"encounterIllustrations":[{"chapter":1,"encounter":2,"image":"guardian.png"}]}
                """);
            var options = PublicationOptions.Load(file);
            var art = Assert.Single(options.EncounterIllustrations!);
            Assert.Null(options.CoverImage);
            Assert.Equal(1, art.Chapter);
            Assert.Equal(2, art.Encounter);
            Assert.Equal(Path.Combine(Path.GetDirectoryName(file)!, "guardian.png"), art.Image);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void IncompleteAdventureCannotReplaceAGmExport()
    {
        string file = Path.Combine(Path.GetTempPath(), $"dungeonforge-{Guid.NewGuid():N}.pdf");
        try
        {
            File.WriteAllText(file, "Existing export");
            using var draft = JsonDocument.Parse("""{"title":"Test","playableChapters":[]}""");
            Assert.Throws<InvalidOperationException>(() => AdventurePdf.ExportGameMaster(draft.RootElement, file));
            Assert.Equal("Existing export", File.ReadAllText(file));
        }
        finally { File.Delete(file); }
    }
}

using DungeonForge.Publishing;

namespace DungeonForge.Tests;

public sealed class SiteMapTests
{
    private static SiteMap Orchard() => new("Orchard Approach", "road",
        [new("road", "Road"), new("rows", "Lantern Rows", GmMarker: "Straw bailiff"),
         new("gate", "Orchard Gate", Required: true, GmMarker: "Ribbon trap"),
         new("root", "Root Tunnel", Hidden: true)],
        [new("road", "rows"), new("rows", "gate"), new("road", "root", Secret: true),
         new("root", "gate", Secret: true), new("road", "gate", Secret: true)]);

    [Fact]
    public void SecretRoutesAloneCannotReachRequiredGate()
    {
        var map = Orchard();
        var broken = map with { Routes = map.Routes.Where(route => route.From != "rows").ToArray() };
        var error = Assert.Throws<InvalidDataException>(() => SiteMapExport.Write(broken, Path.GetTempPath()));
        Assert.Contains("Orchard Gate", error.Message);
    }

    [Fact]
    public void PlayerExportsAreIdenticalWithAndWithoutSecretData()
    {
        var map = Orchard();
        var publicOnly = map with
        {
            Landmarks = map.Landmarks.Where(place => !place.Hidden).Select(place => place with { GmMarker = null }).ToArray(),
            Routes = map.Routes.Where(route => !route.Secret).ToArray()
        };
        var actualDir = Directory.CreateTempSubdirectory();
        var publicDir = Directory.CreateTempSubdirectory();
        try
        {
            var actual = SiteMapExport.Write(map, actualDir.FullName);
            var expected = SiteMapExport.Write(publicOnly, publicDir.FullName);
            foreach (var extension in new[] { ".png", ".svg" })
                Assert.Equal(File.ReadAllBytes(Path.ChangeExtension(expected.Player.Image, extension)),
                    File.ReadAllBytes(Path.ChangeExtension(actual.Player.Image, extension)));
            Assert.Null(actual.Player.Keys);
            Assert.Contains(actual.GameMaster.Keys!, key => key.Description == "Ribbon trap");
        }
        finally
        {
            actualDir.Delete(recursive: true);
            publicDir.Delete(recursive: true);
        }
    }
}



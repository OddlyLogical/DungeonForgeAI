using DungeonForge.Publishing;

namespace DungeonForge.Tests;

public sealed class PublicationMapTests
{
    [Fact]
    public void ResolvesIndependentPlayerAndGameMasterMapAssets()
    {
        string file = Path.Combine(Path.GetTempPath(), $"dungeonforge-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(file, """
                {"gameMasterMap":{"title":"GM map","image":"hidden.png","keys":[{"marker":"D","name":"Guardian","description":"Combat starts here."}]},
                 "player":{"map":{"title":"Player map","image":"public.png","keys":[{"marker":"A","name":"Arch","description":"An old arch."}]}}}
                """);
            var options = PublicationOptions.Load(file);
            Assert.Equal(Path.GetFullPath("hidden.png", Path.GetDirectoryName(file)!), options.GameMasterMap!.Image);
            Assert.Equal(Path.GetFullPath("public.png", Path.GetDirectoryName(file)!), options.Player!.Map!.Image);
            Assert.Equal("D", Assert.Single(options.GameMasterMap.Keys!).Marker);
            Assert.Equal("A", Assert.Single(options.Player.Map.Keys!).Marker);
        }
        finally { File.Delete(file); }
    }
}

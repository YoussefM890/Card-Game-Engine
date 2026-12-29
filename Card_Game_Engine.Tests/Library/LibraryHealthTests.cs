using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Models.Global;
using Card_Game_Engine.Services;
using Card_Game_Engine.Tests.Simulation;

namespace Card_Game_Engine.Tests.Library;

/// <summary>v0.61: each Library game says which version it was last changed in, and the server knows whether it still works.</summary>
public class LibraryHealthTests
{
    [Fact]
    public void Every_Library_game_works_and_says_its_version()
    {
        Assert.Empty(new LibraryHealth(LibraryGamesTests.Folder()).Problems());
        var games = JsonNode.Parse(File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), "index.json")))!.AsArray();
        Assert.All(games, g =>
        {
            var updated = $"{g!["updated"]}";
            Assert.Matches(new Regex(@"^\d+\.\d+$"), updated);
            Assert.True(Version.Parse(updated) <= Version.Parse(AppVersion.Now), $"{g["id"]}: {updated}");
        });
    }

    [Fact]
    public void One_that_does_not_work_any_more_is_told_with_why()
    {
        var folder = Directory.CreateTempSubdirectory("cge-library-").FullName;
        try
        {
            var war = JsonNode.Parse(File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), "war.json")))!;
            File.WriteAllText(Path.Combine(folder, "war.json"), war.ToJsonString());
            File.WriteAllText(Path.Combine(folder, "text.json"), "{ not a game");
            war["rules"]![0]!["actions"]![0]!["id"] = 9999;
            File.WriteAllText(Path.Combine(folder, "unknown.json"), war.ToJsonString());
            File.WriteAllText(Path.Combine(folder, "index.json"), """
                [{"id": "war", "file": "war.json"}, {"id": "text", "file": "text.json"}, {"id": "unknown", "file": "unknown.json"}, {"id": "gone", "file": "gone.json"}]
                """);
            var health = new LibraryHealth(folder);
            Assert.Equal(new[] { "gone", "text", "unknown" }, health.Problems().Keys.Order());
            Assert.All(health.Problems().Values, why => Assert.NotEqual("", why));

            // A file that was put right works again without a restart
            File.WriteAllText(Path.Combine(folder, "text.json"), File.ReadAllText(Path.Combine(folder, "war.json")));
            File.SetLastWriteTimeUtc(Path.Combine(folder, "text.json"), DateTime.UtcNow.AddMinutes(1));
            Assert.Equal(new[] { "gone", "unknown" }, health.Problems().Keys.Order());
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}

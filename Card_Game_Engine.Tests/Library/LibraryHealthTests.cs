using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Models.Global;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Library;
using Card_Game_Engine.Tests.Simulation;
using Microsoft.Extensions.Logging.Abstractions;

namespace Card_Game_Engine.Tests.Library;

/// <summary>v0.61: each Library game says which version it was last changed in, and the server knows whether it still works.</summary>
public class LibraryHealthTests
{
    [Fact]
    public void Every_Library_game_works_and_says_its_version()
    {
        using var library = new LibraryStore(null, new ShippedLibrary(Path.GetDirectoryName(LibraryGamesTests.Folder())!), NullLogger<LibraryStore>.Instance);
        var games = JsonNode.Parse(File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), "index.json")))!.AsArray();
        Assert.Equal(games.Select(g => $"{g!["id"]}").Order(), library.Now.Games.Keys.Order());
        Assert.Empty(new LibraryHealth(library).Problems());
        Assert.All(games, g =>
        {
            var updated = $"{g!["updated"]}";
            Assert.Matches(new Regex(@"^\d+\.\d+$"), updated);
            Assert.True(Version.Parse(updated) <= Version.Parse(AppVersion.Now), $"{g["id"]}: {updated}");
        });
    }

    [Fact]
    public void One_that_does_not_work_any_more_is_shown_and_told_with_why()
    {
        var assets = Directory.CreateTempSubdirectory("cge-library-").FullName;
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(assets, "library")).FullName;
            var war = JsonNode.Parse(File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), "war.json")))!;
            File.WriteAllText(Path.Combine(folder, "war.json"), war.ToJsonString());
            foreach (var (_, file) in war["files"]!.AsObject())
            {
                var parts = $"{file!["src"]}".Split('/')[1..];
                Directory.CreateDirectory(Path.Combine(assets, Path.Combine(parts[..^1])));
                File.Copy(Path.Combine(Path.GetDirectoryName(LibraryGamesTests.Folder())!, Path.Combine(parts)), Path.Combine(assets, Path.Combine(parts)));
            }

            File.WriteAllText(Path.Combine(folder, "text.json"), "{ not a game");
            war["rules"]![0]!["actions"]![0]!["id"] = 9999;
            File.WriteAllText(Path.Combine(folder, "unknown.json"), war.ToJsonString());
            File.WriteAllText(Path.Combine(folder, "index.json"), """
                [{"id": "war", "title": "War", "file": "war.json"}, {"id": "text", "title": "Text", "file": "text.json"},
                 {"id": "unknown", "title": "Unknown", "file": "unknown.json"}, {"id": "gone", "title": "Gone", "file": "gone.json"}]
                """);
            using var library = new LibraryStore(null, new ShippedLibrary(assets), NullLogger<LibraryStore>.Instance);
            // What is no game at all is left out; one with a part this version doesn't have is listed, with the reason
            Assert.Equal(new[] { "unknown", "war" }, library.Now.Games.Keys.Order());
            var problem = Assert.Single(new LibraryHealth(library).Problems());
            Assert.Equal("unknown", problem.Key);
            Assert.NotEqual("", problem.Value);
        }
        finally
        {
            Directory.Delete(assets, true);
        }
    }
}

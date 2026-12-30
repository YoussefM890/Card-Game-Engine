using System.Text;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services.Stats;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>v0.62: what is counted of people, rooms and games.</summary>
public class CountingTests
{
    [Fact]
    public async Task A_game_is_counted_when_it_starts_and_when_it_is_over()
    {
        using var at = new StatsBench();
        await at.Playing();
        Assert.Equal((1, 0, 0), (at.Played().Started, at.Played().Finished, at.Played().Left));
        Assert.Equal(1, at.Counts.Moment().Playing);

        at.Clock.Goes(TimeSpan.FromMinutes(4));
        await at.As("host").InvokeExplicitTrigger(-1);
        var played = at.Played();
        Assert.Equal(("Quick One", false, 1, 1, 0, 240.0, 1), (played.Title, played.Library, played.Started, played.Finished, played.Left, played.Seconds, played.Friends));
        Assert.Equal(0, at.Counts.Moment().Playing);

        // Play again is another game, and leaving in the middle of it is one that was left
        await at.As("host").RestartGame();
        Assert.Equal((2, 1, 0), (at.Played().Started, at.Played().Finished, at.Played().Left));
        await at.As("host").LeaveRoom();
        Assert.Equal((2, 1, 1), (at.Played().Started, at.Played().Finished, at.Played().Left));
        Assert.Equal(new[] { 2 }, at.Stats.Read(_ => new[] { 2 }));
        Assert.Equal(1, at.Stats.Read(d => d.RoomsMade(0, long.MaxValue)));
        Assert.Empty(at.Counts.Rooms());
    }

    [Fact]
    public async Task Restart_in_the_middle_and_another_game_leave_the_one_before()
    {
        using var at = new StatsBench();
        await at.Playing();
        await at.As("host").RestartGame();
        await at.As("host").CreateGame(StatsBench.Game(StatsBench.Quick.Replace("Quick One", "Another")));
        var played = at.All().ToDictionary(g => g.Title);
        Assert.Equal((2, 0, 2), (played["Quick One"].Started, played["Quick One"].Finished, played["Quick One"].Left));
        Assert.False(played.ContainsKey("Another")); // (not started yet)
    }

    /// <summary>The page says before it sends a game where it comes from; the game after it starts from nothing again.</summary>
    [Theory]
    [InlineData("ai", "ai")]
    [InlineData("import", "import")]
    [InlineData("<script>", "built")]
    [InlineData(null, "built")]
    public async Task Where_a_game_comes_from_is_kept(string? says, string kept)
    {
        using var at = new StatsBench();
        await at.Playing(says == null ? null : new GameOrigin(says, null));
        at.Stats.Dispose();
        Assert.Contains(kept, Rows(at.File, "SELECT source FROM play"));
    }

    [Fact]
    public async Task How_far_people_come()
    {
        using var at = new StatsBench();
        at.Arrives("looker", hours: 5, phone: true);
        at.Arrives("builder", "create");
        at.Arrives("host");
        at.Arrives("guest", "join", hours: 24 * 400);
        at.Arrives("owner", "manage"); // (not a visit)
        Assert.Equal((4, 1), (at.Counts.Moment().People, at.Counts.Moment().Building));
        await at.Playing();
        at.Counts.Tick();
        Assert.Equal(new[] { 4, 2, 2, 0 }, at.People().Steps);
        await at.As("host").InvokeExplicitTrigger(-1);
        at.Counts.Gone("guest");
        at.Counts.Tick();
        var people = at.People();
        Assert.Equal((4, 2, 1, 1), (people.Visits, people.New, people.Phones, people.Built));
        Assert.Equal(new[] { 4, 2, 2, 2 }, people.Steps);
        Assert.Equal(3, at.Counts.Moment().People);
        // Somebody who was here within the time looked at is one person in two visits
        Assert.Equal(3, at.Stats.Read(d => d.People(at.Clock.Unix - 6 * 3600, at.Clock.Unix + 1))!.People);
    }

    [Fact]
    public void A_lost_connection_a_reload_and_a_new_start_of_the_server_make_no_other_visit()
    {
        using var at = new StatsBench();
        at.Arrives("tab");
        at.Counts.Gone("tab");
        at.Counts.Tick();
        at.Clock.Goes(TimeSpan.FromMinutes(10));
        at.Arrives("tab", "play", hours: 0.1, again: true);
        at.Arrives("tab after a new start of the server", hours: 0.1, again: true);
        Assert.Equal(2, at.Counts.Moment().People);
        Assert.Equal(1, at.People().Visits);
    }

    [Fact]
    public void Nobody_makes_up_visits_without_end()
    {
        using var at = new StatsBench();
        for (var i = 0; i < 500; i++) at.Arrives($"tab {i}", address: "10.9.9.9");
        at.Arrives("somebody else", address: "10.1.1.1");
        Assert.Equal(121, at.People().Visits);
    }

    /// <summary>What was shown for a moment is in the row of its minute.</summary>
    [Fact]
    public async Task A_row_a_minute_holds_the_most_of_it()
    {
        using var at = new StatsBench();
        at.Arrives("a");
        at.Arrives("b");
        await at.Playing();
        using (at.Counts.ChatRuns()) { }
        at.Counts.Gone("a");
        at.Counts.Tick();
        at.Clock.Goes(TimeSpan.FromMinutes(1));
        at.Counts.Tick();
        var curve = at.Stats.Read(d => d.Curve(0, long.MaxValue, 60))!;
        Assert.Equal(new[] { (2, 1, 1, 1), (1, 1, 1, 0) }, curve.Select(m => (m.People, m.Rooms, m.Playing, m.Chats)));
    }

    /// <summary>The page promises it: no name, no id of a browser, no address. The bytes of the file are searched for them.</summary>
    [Fact]
    public async Task Nobody_can_be_read_out_of_the_file()
    {
        using var at = new StatsBench();
        foreach (var who in new[] { "host", "guest" }) at.Arrives("u-0123456789abcdef-" + who, address: "203.0.113.77", hours: 30);
        var room = await at.Table("u-0123456789abcdef-host", "u-0123456789abcdef-guest");
        await at.As("u-0123456789abcdef-host").InvokeExplicitTrigger((int)TriggerEnum.GameStart);
        await at.As("u-0123456789abcdef-host").InvokeExplicitTrigger(-1);
        at.Counts.Tick();
        Assert.Equal((1, 2), (at.Played().Finished, at.People().Steps[3]));
        at.Stats.Dispose();
        var file = Encoding.UTF8.GetString(System.IO.File.ReadAllBytes(at.File));
        Assert.Contains("Quick One", file); // (so the search finds something that is there)
        foreach (var secret in new[] { "Secretname", "Hanna", "0123456789abcdef", "203.0.113", room.Id }) Assert.DoesNotContain(secret, file);
    }

    internal static List<string> Rows(string file, string sql)
    {
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={file};Pooling=False;Mode=ReadOnly");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<string>();
        while (reader.Read()) rows.Add($"{reader.GetValue(0)}");
        return rows;
    }
}

using System.Diagnostics;
using Card_Game_Engine.Services.Stats;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>v0.62: a file of the numbers that is full, locked, damaged or missing costs numbers, never a game.</summary>
public class StatsStoreTests
{
    private static StatsStore Store(StatsBench at) => new(at.Folder, NullLogger<StatsStore>.Instance, at.Clock);

    private static SqliteConnection Open(string file, string sql)
    {
        var connection = new SqliteConnection($"Data Source={file};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
        return connection;
    }

    [Fact]
    public async Task What_is_counted_is_there_after_a_new_start_and_a_running_game_was_cut()
    {
        using var at = new StatsBench();
        await at.Playing();
        at.Stats.Dispose();
        using var again = Store(at);
        var played = Assert.Single(again.Read(d => d.Played(0, long.MaxValue, 10))!);
        Assert.Equal((1, 0, 1), (played.Started, played.Finished, played.Left));
        Assert.Null(again.Problem);
    }

    /// <summary>Another program holds the file for seconds: nobody who plays waits for it, and nothing is lost.</summary>
    [Fact]
    public async Task A_file_that_can_not_be_written_holds_up_nobody()
    {
        using var at = new StatsBench();
        at.Stats.Start();
        at.Stats.Read(_ => 0);
        using (Open(at.File, "BEGIN EXCLUSIVE"))
        {
            var takes = Stopwatch.StartNew();
            await at.Playing();
            await at.As("host").InvokeExplicitTrigger(-1);
            Assert.True(takes.Elapsed < TimeSpan.FromSeconds(2), $"the game took {takes.Elapsed}");
            Assert.False(at.Stats.Change(d => d.Set("x", "y")));
            Assert.NotNull(at.Stats.Problem);
        }

        at.Clock.Goes(TimeSpan.FromMinutes(1));
        Assert.Equal((1, 1), (at.Played().Started, at.Played().Finished));
        Assert.Null(at.Stats.Problem);
        Assert.Equal(0, at.Stats.Lost);
    }

    [Fact]
    public void Only_so_much_waits_for_a_disk_that_takes_nothing()
    {
        using var at = new StatsBench();
        for (var i = 0; i < StatsStore.MostWaiting + 10; i++) at.Stats.Later(_ => { });
        Assert.Equal(10, at.Stats.Lost);
        at.Stats.Read(_ => 0);
        Assert.True(at.Stats.Later(_ => { }, StatsStore.MostWaitingBytes - 1));
        Assert.False(at.Stats.Later(_ => { }, 100));
    }

    [Fact]
    public void One_thing_that_can_not_be_written_costs_only_itself()
    {
        using var at = new StatsBench();
        at.Stats.Later(d => d.AddRoom(1, 5));
        at.Stats.Later(_ => throw new InvalidOperationException("a bug"));
        at.Stats.Later(d => d.AddRoom(1, 5)); // (the same number twice)
        at.Stats.Later(d => d.AddRoom(2, 5));
        Assert.Equal(2, at.Stats.Read(d => d.RoomsMade(0, 10)));
        Assert.Equal(2, at.Stats.Lost);
    }

    [Fact]
    public void What_is_written_before_the_disk_fails_is_not_written_again()
    {
        using var at = new StatsBench();
        int written = 0, tries = 0;
        at.Stats.Later(_ => written++);
        at.Stats.Later(_ => throw new InvalidOperationException("a bug"));
        at.Stats.Later(_ => { if (++tries == 1) throw new SqliteException("full", 13); });
        Assert.Equal(0, at.Stats.Read(_ => 0));
        Assert.NotNull(at.Stats.Problem);
        var before = written;
        at.Clock.Goes(TimeSpan.FromMinutes(1));
        at.Stats.Read(_ => 0);
        Assert.Equal((before, 2), (written, tries));
        Assert.Null(at.Stats.Problem);
        Assert.Equal(1, at.Stats.Lost);
    }

    [Fact]
    public void A_damaged_file_is_laid_aside_and_counting_begins_anew()
    {
        using var at = new StatsBench();
        at.Stats.Later(d => d.AddRoom(1, 5));
        at.Stats.Read(_ => 0);
        at.Stats.Dispose();
        File.WriteAllBytes(at.File, File.ReadAllBytes(at.File).Select((b, i) => i is > 200 and < 9000 ? (byte)(b ^ 0x5A) : b).ToArray());
        using var again = Store(at);
        Assert.True(again.Change(d => d.AddRoom(2, 6)));
        Assert.Equal(1, again.Read(d => d.RoomsMade(0, 10)));
        Assert.Contains("damaged", again.Problem);
        Assert.True(File.Exists(Path.Combine(at.Folder, "stats-damaged.db")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("a file, not a folder")]
    public void Without_a_place_for_it_the_numbers_live_until_the_server_stops(string? place)
    {
        using var at = new StatsBench();
        if (place != null) File.WriteAllText(place = Path.Combine(at.Folder, place), "");
        using var store = new StatsStore(place, NullLogger<StatsStore>.Instance, at.Clock);
        store.Later(d => d.AddRoom(1, 5));
        Assert.Equal(1, store.Read(d => d.RoomsMade(0, 10)));
        Assert.NotNull(store.Problem);
    }

    [Fact]
    public void Old_rows_become_one_an_hour_and_what_is_older_than_a_year_goes()
    {
        using var at = new StatsBench();
        var now = at.Clock.Unix;
        Assert.True(at.Stats.Change(d =>
        {
            for (var i = 0; i < 180; i++) d.Add(new Moment(now - now % 3600 - 40 * 86400L + i * 60, i, 1, 0, 0, 0));
            d.Add(new Moment(now, 3, 1, 0, 0, 0));
            d.Add(new VisitRow(1, now - 500 * 86400L, null, false));
            d.Add(new VisitRow(2, now - 300 * 86400L, null, false));
        }));
        for (var i = 0; i < 2; i++) at.Stats.Change(d => { d.Thin(now - 30 * 86400L); d.Forget(now - 400 * 86400L); });
        Assert.Equal(new[] { 59, 119, 179, 3 }, at.Stats.Read(d => d.Curve(0, long.MaxValue, 3600))!.Select(m => m.People));
        Assert.Equal(1, at.People().Visits);
        at.Stats.Dispose();
        Assert.Equal("4", Assert.Single(CountingTests.Rows(at.File, "SELECT COUNT(*) FROM sample")));
    }
}

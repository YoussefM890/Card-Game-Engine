using System.Net;
using System.Text.Json.Nodes;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services.Stats;
using Card_Game_Engine.Tests.Library;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>v0.63: who learns with Sam and how far they came, for the owner's page.</summary>
public sealed class LearnerTests : IDisposable
{
    private const string Nora = "5b0f5a53-6f0f-4f0c-9a53-0d1f6c0a7b11", Omar = "0e7f1f5e-9d1b-4b8e-8f0a-3c2b1a0f9e22";

    private readonly StatsBench _bench = new();

    public void Dispose() => _bench.Dispose();

    /// <summary>Somebody in a room to practise in, with their page open.</summary>
    private async Task Opens(string tab)
    {
        _bench.Rooms.Connected(tab);
        await _bench.As(tab).CreatePracticeRoom("Player");
    }

    private void Says(string tab, string chapter, int step = 1, string? id = null, string? name = null, params string[] finished) =>
        _bench.As(tab).Learns(new LearnReport(chapter, step, 12, id, name, finished));

    private List<LearnerRow> Kept() => _bench.Stats.Read(d => d.Learners())!;
    private LearnerRow One() => Assert.Single(Kept());

    [Fact]
    public async Task How_far_somebody_came_is_kept_and_there_after_a_new_start()
    {
        await Opens("tab");
        Says("tab", "two", 2, Nora, " Nora ");
        var first = _bench.Clock.Unix;
        _bench.Clock.Goes(TimeSpan.FromMinutes(9));
        Says("tab", "joins", 4, Nora, "Nora", "two");
        _bench.Stats.Dispose();

        using var again = new StatsStore(_bench.Folder, NullLogger<StatsStore>.Instance, _bench.Clock);
        var row = Assert.Single(again.Read(d => d.Learners())!);
        Assert.Equal((Nora, "Nora", first, first + 540, "joins", 4, 12), (row.Id, row.Name, row.First, row.Last, row.Chapter, row.Step, row.Steps));
        Assert.Equal(["two"], row.Finished);
    }

    [Fact]
    public async Task What_was_finished_stays_finished_and_a_name_stays_until_there_is_another()
    {
        await Opens("tab");
        Says("tab", "won", 1, Nora, "Nora", "two", "joins", "cheating");
        Says("tab", "two", 1, Nora, null, "two");
        Assert.Equal(("two", "Nora"), (One().Chapter, One().Name));
        Says("tab", "two", 2, Nora, "Nora B.", "won");
        Assert.Equal(["two", "joins", "cheating", "won"], One().Finished);
        Assert.Equal("Nora B.", One().Name);
    }

    /// <summary>The PO: people change their names, and he wants to know the persons.</summary>
    [Fact]
    public async Task One_browser_stays_one_line_with_all_the_names_used_there()
    {
        await Opens("tab");
        Says("tab", "two", 1, Nora, "Nora");
        Assert.Empty(One().Earlier);
        foreach (var name in new[] { "Omar", "omar", null, "Mia", "NORA", "Mia" }) Says("tab", "two", 1, Nora, name);
        Assert.Equal("Mia", One().Name);
        Assert.Equal(["NORA", "omar"], One().Earlier);

        for (var i = 0; i < 20; i++) Says("tab", "two", 1, Nora, $"Name {i}");
        Assert.Equal("Name 19", One().Name);
        Assert.Equal(Enumerable.Range(9, 10).Reverse().Select(i => $"Name {i}"), One().Earlier);
    }

    [Fact]
    public async Task Two_people_with_one_name_are_two_lines_and_two_tabs_of_one_are_one()
    {
        foreach (var (tab, id) in new[] { ("a", Nora), ("b", Omar), ("c", Omar) })
        {
            await Opens(tab);
            Says(tab, "two", 3, id, "Alex");
        }

        Assert.Equal(["Alex", "Alex"], Kept().Select(l => l.Name));
        Assert.Equal(3, _bench.Counts.Learning());
    }

    /// <summary>Before the page has said who sees it, it sends neither the number nor the name: then nothing is kept.</summary>
    [Fact]
    public async Task Without_a_number_nothing_is_kept_and_no_name_is_known()
    {
        await Opens("tab");
        Says("tab", "two", 3, null, "Nora", "two");
        var here = Assert.Single(_bench.Counts.LearnHere());
        Assert.Equal((null, null, "two", 3, 12), (here.Id, here.Name, here.Chapter, here.Step, here.Steps));
        Assert.Empty(Kept());
        Assert.DoesNotContain("Nora", _bench.Written());
    }

    [Theory]
    [InlineData("two", 1, 12, "not a number")]
    [InlineData("two", 1, 12, "")]
    [InlineData("<b>two</b>", 1, 12, Nora)]
    [InlineData("two joins", 1, 12, Nora)]
    [InlineData("", 1, 12, Nora)]
    [InlineData(null, 1, 12, Nora)]
    [InlineData("a-key-that-is-much-longer-than-any-of-ours-is", 1, 12, Nora)]
    [InlineData("two", 0, 12, Nora)]
    [InlineData("two", 13, 12, Nora)]
    [InlineData("two", 1, 0, Nora)]
    [InlineData("two", 1, 1000000, Nora)]
    public async Task What_our_page_never_says_is_left_out(string? chapter, int step, int steps, string id)
    {
        await Opens("tab");
        _bench.As("tab").Learns(new LearnReport(chapter, step, steps, id, "Nora"));
        Assert.Null(Assert.Single(_bench.Counts.LearnHere()).Chapter);
        Assert.Empty(Kept());
    }

    [Fact]
    public async Task A_name_and_the_finished_chapters_are_cut_to_size()
    {
        await Opens("tab");
        Says("tab", "two", 1, Nora.ToUpperInvariant(), "Nora\n" + new string('x', 400), Enumerable.Range(0, 500).Select(i => "c" + i).Prepend("no key").Prepend("c1").ToArray());
        Assert.Equal((Nora, "Nora" + new string('x', 20), 100), (One().Id, One().Name, One().Finished.Count));
        Says("tab", "two", 2, Nora, " \u0007 ", "another");
        Assert.Equal((2, 100), (One().Step, One().Finished.Count));
        Assert.Equal(24, One().Name!.Length);
    }

    [Fact]
    public async Task Only_who_has_a_room_of_their_own_says_something()
    {
        var room = await _bench.Table();
        foreach (var tab in new[] { "guest", "nobody" }) Says(tab, "own", 1, Nora, "Nora");
        Assert.Empty(_bench.Counts.LearnHere());
        Assert.Empty(Kept());
        Assert.NotNull(room);
    }

    [Fact]
    public async Task Who_is_here_goes_with_the_connection_and_comes_back_with_it()
    {
        await Opens("nora");
        await Opens("omar");
        Assert.Equal(2, _bench.Counts.Learning()); // (their pages said nothing yet)
        Says("nora", "two", 1, Nora, "Nora");
        Says("omar", "joins", 1, Omar, "Omar");
        var since = _bench.Clock.Unix;
        _bench.Clock.Goes(TimeSpan.FromMinutes(3));
        Says("omar", "joins", 2, Omar, "Omar");
        Assert.Equal([("Omar", "joins", 2, since), ("Nora", "two", 1, since)], _bench.Counts.LearnHere().Select(l => (l.Name, l.Chapter, l.Step, l.Since)));
        Says("omar", "cheating", 1, Omar, "Omar", "joins");
        Assert.Equal(since + 180, _bench.Counts.LearnHere()[0].Since);

        await _bench.As("omar").OnDisconnectedAsync(null);
        Assert.Equal(["Nora"], _bench.Counts.LearnHere().Select(l => l.Name));
        _bench.Rooms.Connected("omar");
        Assert.Equal(2, _bench.Counts.Learning());
        await _bench.As("omar").LeaveRoom();
        Assert.Equal(1, _bench.Counts.Learning());
        Assert.Equal(2, Kept().Count);
    }

    /// <summary>The last chapter is played in a real room; and the other pages of the app can be opened beside an open room.</summary>
    [Fact]
    public async Task Who_leaves_the_chapter_is_not_here_any_more_and_the_last_one_counts_in_a_real_room()
    {
        await Opens("tab");
        Says("tab", "power", 12, Nora, "Nora");
        foreach (var (page, learning) in new[] { ("create", 1), ("manage", 0), ("play", 1), ("home", 0) })
        {
            _bench.Arrives("tab", page);
            Assert.Equal(learning, _bench.Counts.Learning());
        }

        _bench.Counts.At("tab", "create");
        await _bench.As("tab").CreateRoom("Nora");
        Assert.Equal(0, _bench.Counts.Learning());
        Says("tab", "own", 1, Nora, "Nora", "power");
        Assert.Equal((1, 1), (_bench.Counts.Learning(), _bench.Counts.Moment().Rooms));
        Assert.Equal("own", Assert.Single(_bench.Counts.LearnHere()).Chapter);
        _bench.As("tab").Learns(null);
        Assert.Equal((0, 1), (_bench.Counts.Learning(), _bench.Counts.Moment().Rooms));
    }

    [Fact]
    public async Task Who_was_deleted_comes_back_only_by_learning_on()
    {
        await Opens("tab");
        Says("tab", "joins", 3, Nora, "Nora", "two");
        _bench.Stats.Change(d => d.DeleteLearner(Nora));
        Assert.Empty(Kept());
        Assert.DoesNotContain("Nora", _bench.Written());
        Says("tab", "joins", 3, Nora, "Nora", "two"); // (only the connection came back)
        Assert.Empty(Kept());
        Says("tab", "joins", 4, Nora, "Nora", "two");
        Assert.Equal(("Nora", 4), (One().Name, One().Step));
    }

    [Fact]
    public async Task After_400_days_somebody_is_forgotten_and_only_so_many_are_kept()
    {
        await Opens("tab");
        Says("tab", "two", 1, Nora, "Nora");
        var now = _bench.Clock.Unix;
        foreach (var (days, left) in new[] { (399, 1), (401, 0) })
        {
            _bench.Stats.Change(d => d.Forget(now + days * 86400L - (long)StatsStore.EachFor.TotalSeconds));
            Assert.Equal(left, Kept().Count);
        }

        _bench.Stats.Change(d =>
        {
            for (var i = 0; i < StatsDatabase.MostLearners + 3; i++) d.Save(new Learner(Guid.NewGuid().ToString(), $"{i}", "two", 1, 12, ""), now + i);
        });
        Assert.Equal((StatsDatabase.MostLearners, "3"), (Kept().Count, Kept()[^1].Name));
    }

    [Fact]
    public async Task Nobody_makes_up_people_without_end()
    {
        await Opens("tab");
        for (var i = 0; i < 300; i++) Says("tab", "two", 1, Guid.NewGuid().ToString(), $"{i}");
        Assert.Equal(120, Kept().Count);
        _bench.Clock.Goes(TimeSpan.FromHours(1));
        Says("tab", "two", 2, Nora, "Nora");
        Assert.Equal(121, Kept().Count);
    }

    /// <summary>The name stands in the table of who learns, and nowhere else.</summary>
    [Fact]
    public async Task A_name_gets_into_nothing_else()
    {
        await Opens("tab");
        Says("tab", "two", 1, Nora, "Norasname");
        _bench.As("tab").GameFrom(new GameOrigin("tutorial", null));
        await _bench.As("tab").CreateGame(StatsBench.Game());
        Assert.Contains("Norasname", _bench.Written());
        _bench.Stats.Change(d => d.DeleteLearner(Nora));
        Assert.DoesNotContain("Norasname", _bench.Written());
    }

    /// <summary>The file as the first v0.63 left it: without the table.</summary>
    [Fact]
    public async Task A_file_without_the_table_opens_and_keeps_everything()
    {
        await _bench.Playing();
        _bench.Stats.Dispose();
        using (var old = new SqliteConnection($"Data Source={_bench.File};Pooling=False"))
        {
            old.Open();
            using var command = old.CreateCommand();
            command.CommandText = "DROP TABLE learner; PRAGMA user_version = 6;";
            command.ExecuteNonQuery();
        }

        using var file = StatsDatabase.At(_bench.File);
        Assert.Empty(file.Learners());
        Assert.Equal(1, file.RoomsMade(0, long.MaxValue));
        file.Save(new Learner(Nora, "Nora", "two", 1, 12, ""), 5);
        Assert.Single(file.Learners());
    }

    [Fact]
    public async Task Only_the_owner_sees_and_deletes_them()
    {
        using var bench = new LibraryBench("war");
        var password = OwnerAccessTests.NewPassword();
        using var app = RunningApp.Start(bench, password);
        app.Get<StatsStore>().Change(d => d.Save(new Learner(Nora, "Nora", "joins", 3, 12, "two"), 1_800_000_000));
        Assert.Equal(HttpStatusCode.Unauthorized, await app.Status("GET", "/api/owner/stats/learners"));
        Assert.Equal(HttpStatusCode.Unauthorized, await app.Status("DELETE", $"/api/owner/stats/learners/{Nora}"));

        var owner = await app.SignIn(password);
        async Task<JsonNode> Look()
        {
            using var answer = await app.Call("GET", "/api/owner/stats/learners", cookie: owner);
            return JsonNode.Parse(await answer.Content.ReadAsStringAsync())!;
        }

        var all = await Look();
        Assert.Equal((0, "Nora", "two"), (all["here"]!.AsArray().Count, (string)all["learners"]![0]!["name"]!, (string)all["learners"]![0]!["finished"]![0]!));
        Assert.Equal(HttpStatusCode.NoContent, await app.Status("DELETE", $"/api/owner/stats/learners/{Nora}", cookie: owner));
        Assert.Empty((await Look())["learners"]!.AsArray());
    }
}

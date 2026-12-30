using System.Text.Json.Nodes;
using Card_Game_Engine.Models.Global;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Library;
using Microsoft.Data.Sqlite;

namespace Card_Game_Engine.Tests.Library;

/// <summary>v0.62: what goes into the Library, its versions, and what a new version of the app may touch.</summary>
public class LibraryStoreTests : IDisposable
{
    private readonly LibraryBench _bench = new("war", "old-maid");
    private LibraryStore _library;

    public LibraryStoreTests() => _library = _bench.Open();

    private void StartAgain()
    {
        _library.Dispose();
        _library = _bench.Open();
    }

    private LibraryGame Game(string id) => _library.Now.Games[id];
    private string Text(string id, int number) => _library.Text(id, number)!;

    private LibraryGame Save(string? id, string title, bool everyone = true, JsonObject? game = null, params string[] pictures)
    {
        var answer = _library.Save(id, id == null ? null : Game(id).Current.Number, LibraryBench.Draft(title, game, pictures), everyone);
        Assert.True(answer.Kind == LibraryAnswerEnum.Done, answer.Text);
        return answer.Game!;
    }

    private string Refused(LibraryDraft draft)
    {
        var before = _library.Now.Mark;
        var answer = _library.Save(null, null, draft, true);
        Assert.Equal(LibraryAnswerEnum.Refused, answer.Kind);
        Assert.Equal(before, _library.Now.Mark);
        return answer.Text!;
    }

    private string Keep(byte[] bytes)
    {
        Assert.Equal(LibraryAnswerEnum.Done, _library.Keep(LibraryBench.Hash(bytes), bytes).Kind);
        return LibraryBench.Hash(bytes);
    }

    [Fact]
    public void Every_save_is_a_version_and_an_earlier_one_can_be_put_back()
    {
        var changed = LibraryBench.Game();
        changed["description"] = "Changed online.";
        Save("war", "War", game: changed);
        Assert.Equal((2, 2), (Game("war").Current.Number, Game("war").Versions.Count));
        Assert.Contains("Changed online.", Text("war", 2));
        StartAgain();
        Assert.Equal(2, Game("war").Current.Number);
        Assert.Equal(LibraryAnswerEnum.ChangedMeanwhile, _library.Use("war", 1, 1).Kind);
        Assert.Equal(LibraryAnswerEnum.Done, _library.Use("war", 1, 2).Kind);
        Assert.Equal((1, 2), (Game("war").Current.Number, Game("war").Versions.Count));
        Assert.Equal(LibraryAnswerEnum.NotFound, _library.Use("war", 9, 1).Kind);
        StartAgain();
        Assert.Equal((1, (int?)null), (Game("war").Current.Number, Game("war").Offered)); // what he put back stays
    }

    [Fact]
    public void A_push_never_replaces_what_was_changed_online()
    {
        _bench.Push("war", g => g["description"] = "Pushed 1.");
        StartAgain();
        Assert.Equal(2, Game("war").Current.Number); // nobody had touched it
        Save("war", "War");
        _bench.Push("war", g => g["description"] = "Pushed 2.");
        StartAgain();
        Assert.Equal((3, 4), (Game("war").Current.Number, Game("war").Offered));
        StartAgain();
        Assert.Equal((3, 4), (Game("war").Current.Number, Game("war").Offered)); // asked until there is an answer
        Assert.Equal(LibraryAnswerEnum.Done, _library.KeepMine("war").Kind);
        StartAgain();
        Assert.Equal((3, (int?)null), (Game("war").Current.Number, Game("war").Offered));
        _bench.Push("war", g => g["description"] = "Pushed 3.");
        StartAgain();
        Assert.Equal(LibraryAnswerEnum.Done, _library.Use("war", Game("war").Offered!.Value, 3).Kind);
        Assert.Contains("Pushed 3.", Text("war", Game("war").Current.Number));
        Assert.Null(Game("war").Offered);
        _bench.Push("war", g => g["description"] = "Pushed 4.");
        StartAgain();
        Assert.Contains("Pushed 4.", Text("war", Game("war").Current.Number)); // the app's own again
    }

    [Fact]
    public void Only_a_hidden_game_can_be_deleted_and_a_push_does_not_bring_it_back()
    {
        Assert.Equal(LibraryAnswerEnum.Refused, _library.Remove("war").Kind);
        Assert.Equal(LibraryAnswerEnum.Done, _library.Show("war", false).Kind);
        StartAgain();
        Assert.False(Game("war").Everyone); // hidden stays hidden
        Assert.Equal(LibraryAnswerEnum.Done, _library.Remove("war").Kind);
        StartAgain();
        Assert.DoesNotContain("war", _library.Now.Games.Keys);
        Assert.Equal("war", Save(null, "War").Id);
    }

    [Fact]
    public void Pictures_and_sounds_of_a_deleted_game_go_too_but_not_those_another_game_uses()
    {
        var (shared, own) = (Keep(LibraryBench.Picture(1)), Keep(LibraryBench.Picture(2)));
        Save(null, "One", false, null, shared, own);
        Save(null, "Two", false, null, shared);
        Assert.False(_library.FileOf(own)!.Value.Everyone);
        _library.Remove("one");
        Assert.Null(_library.FileOf(own));
        Assert.False(_library.FileOf(shared)!.Value.Everyone);
        _library.Show("two", true);
        Assert.True(_library.FileOf(shared)!.Value.Everyone);
        _library.Show("two", false); // (an open room may still use it)
        Assert.True(_library.FileOf(shared)!.Value.Everyone);
    }

    [Fact]
    public void A_room_that_plays_a_deleted_game_still_gets_its_pictures()
    {
        var (open, only) = (Keep(LibraryBench.Picture(1)), Keep(LibraryBench.Picture(2)));
        Save(null, "One", true, null, open);
        _library.Show("one", false);
        Save("one", "One", false, null, only);
        Assert.Equal(LibraryAnswerEnum.Done, _library.Remove("one").Kind);
        Assert.NotNull(_library.FileOf(open));
        Assert.Equal(new[] { open }, _library.Has(new[] { open, only }));
        Assert.Null(_library.FileOf(only)); // (nobody but the owner ever had it from here)

        Keep(LibraryBench.Picture(3));
        StartAgain();
        Assert.Equal(new[] { open }, _library.Has(new[] { open }));

        // Hours later it goes, with the next file that is sent, and no room counts on it any more
        using (var file = new SqliteConnection($"Data Source={_bench.File};Pooling=False"))
        {
            file.Open();
            using var command = file.CreateCommand();
            command.CommandText = "UPDATE file SET at = '2026-01-01T00:00:00Z'";
            command.ExecuteNonQuery();
        }

        Keep(LibraryBench.Picture(4));
        Assert.Null(_library.FileOf(open));
        Assert.Empty(_library.Has(new[] { open }));
    }

    [Fact]
    public void An_earlier_versions_file_is_not_open_to_everyone()
    {
        var (was, now) = (Keep(LibraryBench.Picture(3)), Keep(LibraryBench.Picture(4)));
        Save(null, "One", false, null, was);
        Save("one", "One", true, null, now);
        Assert.Equal((false, true), (_library.FileOf(was)!.Value.Everyone, _library.FileOf(now)!.Value.Everyone));
    }

    [Fact]
    public void Wrong_words_are_told_and_nothing_goes_in()
    {
        var good = LibraryBench.Draft("Good");
        Assert.Contains("title", Refused(good with { Title = " \n " }));
        Assert.Contains("60", Refused(good with { Title = new string('x', 61) }));
        Assert.Contains("1500", Refused(good with { Description = new string('x', 1501) }));
        Assert.Contains("200", Refused(good with { Note = new string('x', 201) }));
        Assert.Contains("8 kinds", Refused(good with { Tags = Enumerable.Range(0, 9).Select(i => $"k{i}").ToList() }));
        Assert.Contains("24", Refused(good with { Tags = new[] { new string('x', 25) } }));
        Assert.Contains("called War already", Refused(good with { Title = " wAR " }));
        Assert.Contains("4 pictures", Refused(good with { Pictures = Enumerable.Range(0, 5).Select(i => LibraryBench.Hash(LibraryBench.Picture(i))).ToList() }));
        // Nothing is made of what looks like a page: it is text and stays text
        Assert.Equal("<script>alert(1)</script>", Save(null, "<script>alert(1)</script>").Current.Title);
        Assert.Matches("^[a-z0-9-]+$", _library.Now.Games.Values.Single(g => g.Current.Title.Contains("script")).Id);
        Assert.Equal("game", Save(null, "ドミノ").Id);
    }

    [Fact]
    public void A_game_this_app_does_not_know_all_of_is_refused_with_the_place()
    {
        JsonObject With(Action<JsonObject> change)
        {
            var game = LibraryBench.Game();
            change(game);
            return game;
        }

        Assert.Contains($"v9.1, and this app is v{AppVersion.Now}", Refused(LibraryBench.Draft("New") with { MadeWith = "9.1" }));
        Assert.Contains("\"weatherNotes\"", Refused(LibraryBench.Draft("New", With(g => g["weatherNotes"] = true))));
        var rule = Refused(LibraryBench.Draft("New", With(g => g["rules"]![0]!["glow"] = true)));
        Assert.Contains("\"glow\"", rule);
        Assert.Contains($"\"{LibraryBench.Game()["rules"]![0]!["description"]}\"", rule);
        Assert.NotEqual("", Refused(LibraryBench.Draft("New", With(g => g["rules"]![0]!["actions"]![0]!["id"] = 9999))));
        Assert.Contains("isn't in this version", Refused(LibraryBench.Draft("New", With(g => g["files"] = JsonNode.Parse("""{"boom":{"name":"Boom","kind":"sound","src":"assets/game-files/no/such.mp3"}}""")))));
        Assert.Contains("isn't in this version", Refused(LibraryBench.Draft("New", With(g => g["files"] = JsonNode.Parse("""{"boom":{"name":"Boom","kind":"sound","src":"../../data/library.db"}}""")))));
    }

    [Fact]
    public void Files_are_taken_for_what_they_are()
    {
        LibraryAnswer Send(byte[] bytes, string? hash = null) => _library.Keep(hash ?? LibraryBench.Hash(bytes), bytes);
        Assert.Contains("no picture or sound", Send("<html><script>alert(1)</script></html>"u8.ToArray()).Text);
        Assert.Contains("no picture or sound", Send("<svg xmlns=\"http://www.w3.org/2000/svg\"/>"u8.ToArray()).Text);
        Assert.Contains("no picture or sound", Send(Array.Empty<byte>()).Text);
        Assert.Contains("damaged", Send(LibraryBench.Picture(1), new string('0', 64)).Text);

        var sound = LibraryBench.Picture(9);
        "WAVE"u8.CopyTo(sound.AsSpan(8));
        Assert.Contains("is no picture", Refused(LibraryBench.Draft("Wrong", null, Keep(sound))));
        Assert.Contains("too big", Refused(LibraryBench.Draft("Big", null, Keep(LibraryBench.Picture(10, LibraryGate.MaxPictureBytes + 1)))));
        var game = LibraryBench.Game();
        game["files"] = JsonNode.Parse($$$"""{"boom":{"name":"Boom","kind":"sound","hash":"{{{Keep(LibraryBench.Picture(11))}}}","size":400}}""");
        Assert.Contains("\"Boom\" is no sound", Refused(LibraryBench.Draft("Wrong", game)));

        // Files for a game that never comes can't fill the disk
        LibraryAnswer last = Send(LibraryBench.Picture(100, 4_900_000));
        for (var i = 101; i < 120 && last.Kind == LibraryAnswerEnum.Done; i++) last = Send(LibraryBench.Picture(i, 4_900_000));
        Assert.Contains("Too many files", last.Text);
        Assert.True(new FileInfo(_bench.File).Length < 45_000_000);
    }

    /// <summary>Whatever stands in a game's place: it is refused or goes in, but nothing breaks.</summary>
    [Fact]
    public void Nonsense_in_a_game_never_breaks_the_server()
    {
        var names = LibraryBench.Game().Select(p => p.Key).Union(new[] { "variants", "files", "look", "teams", "effects", "timers", "cardShows" }).ToList();
        var nonsense = new[]
        {
            "null", "5", "\"x\"", "[]", "{}", "[null]", "[5]", "[[]]", "{\"a\":null}", "{\"a\":{\"src\":5,\"hash\":[],\"name\":{},\"kind\":null}}", "[{\"id\":5,\"name\":[],\"changes\":[]}]",
            "[{\"id\":\"a\",\"changes\":{\"files\":{\"b\":null,\"c\":{\"src\":null}}}}]", "[{\"id\":\"a\"},{\"id\":\"a\",\"changes\":{\"rules\":5}}]", "-1", "1e300", "true",
        };
        var wentIn = 0;
        foreach (var name in names)
        foreach (var value in nonsense)
        {
            var game = LibraryBench.Game();
            game[name] = JsonNode.Parse(value);
            LibraryAnswer answer;
            try
            {
                answer = _library.Save(null, null, LibraryBench.Draft("Nonsense", game), true);
            }
            catch (Exception e)
            {
                throw new Exception($"{name} = {value}: {e.GetType().Name} {e.Message}", e);
            }

            Assert.True(answer.Kind is LibraryAnswerEnum.Done or LibraryAnswerEnum.Refused or LibraryAnswerEnum.FilesMissing, $"{name} = {value}: {answer.Kind}");
            if (answer.Kind != LibraryAnswerEnum.Done) continue;
            wentIn++;
            Assert.Empty(new LibraryHealth(_library).Problems());
            _library.Show(answer.Game!.Id, false);
            Assert.Equal(LibraryAnswerEnum.Done, _library.Remove(answer.Game.Id).Kind);
        }

        Assert.InRange(wentIn, 1, names.Count * nonsense.Length / 2);
        Assert.Equal(new[] { "old-maid", "war" }, _library.Now.Games.Keys.Order());
    }

    [Fact]
    public async Task Of_two_changes_at_the_same_moment_one_wins_and_the_other_is_told()
    {
        async Task<LibraryAnswer[]> AtOnce(int count, Func<int, LibraryAnswer> change)
        {
            using var start = new Barrier(count);
            return await Task.WhenAll(Enumerable.Range(0, count).Select(i => Task.Factory.StartNew(() =>
            {
                start.SignalAndWait();
                return change(i);
            }, TaskCreationOptions.LongRunning)));
        }

        var reading = true;
        var reader = Task.Run(() =>
        {
            var seen = 0;
            while (reading)
            {
                foreach (var game in _library.Now.Games.Values.Where(g => g.Id == "war")) Assert.Contains("\"name\"", Text("war", game.Current.Number));
                seen++;
            }

            return seen;
        });
        var updates = await AtOnce(8, i => _library.Save("war", 1, LibraryBench.Draft("War") with { Description = $"By {i}" }, true));
        Assert.Single(updates, a => a.Kind == LibraryAnswerEnum.Done);
        Assert.Equal(7, updates.Count(a => a.Kind == LibraryAnswerEnum.ChangedMeanwhile && a.Game!.Current.Number == 2));
        var added = await AtOnce(8, _ => _library.Save(null, null, LibraryBench.Draft("Same Title"), true));
        Assert.Single(added, a => a.Kind == LibraryAnswerEnum.Done);
        Assert.Equal(7, added.Count(a => a.Kind == LibraryAnswerEnum.Refused));
        var many = await AtOnce(8, i => _library.Save(null, null, LibraryBench.Draft($"Game {i}"), false));
        Assert.All(many, a => Assert.Equal(LibraryAnswerEnum.Done, a.Kind));
        var gone = await AtOnce(8, i => i % 2 == 0 ? _library.Remove("game-1") : _library.Show("game-1", false));
        Assert.Single(gone.Where((_, i) => i % 2 == 0), a => a.Kind == LibraryAnswerEnum.Done);
        reading = false;
        Assert.True(await reader > 0);
        StartAgain();
        Assert.Equal((2, 10), (Game("war").Versions.Count, _library.Now.Games.Count));
    }

    public void Dispose()
    {
        _library.Dispose();
        _bench.Dispose();
    }
}

using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Card_Game_Engine.Models.Global;
using Card_Game_Engine.Services.Library;

namespace Card_Game_Engine.Tests.Library;

/// <summary>v0.62: "Download everything" and putting such a file back.</summary>
public class LibraryEverythingTests : IDisposable
{
    private readonly LibraryBench _bench = new("war", "old-maid", "hearts");
    private readonly LibraryBench _other = new("war", "old-maid", "hearts");
    private LibraryStore _library;
    private LibraryStore _new;

    public LibraryEverythingTests() => (_library, _new) = (_bench.Open(), _other.Open());

    private static JsonObject Game(string description)
    {
        var game = LibraryBench.Game();
        game["description"] = description;
        return game;
    }

    private static LibraryGame Save(LibraryStore library, string? id, string title, string description, bool everyone = true, params string[] pictures)
    {
        var answer = library.Save(id, id == null ? null : library.Now.Games[id].Current.Number, LibraryBench.Draft(title, Game(description), pictures), everyone);
        Assert.True(answer.Kind == LibraryAnswerEnum.Done, answer.Text);
        return library.Now.Games.Values.Single(g => g.Current.Title == title);
    }

    private static void Done(LibraryAnswer answer) => Assert.True(answer.Kind == LibraryAnswerEnum.Done, $"{answer.Kind} {answer.Text}");

    private static byte[] Everything(LibraryStore library)
    {
        using var to = new MemoryStream();
        Assert.Null(library.WriteEverything(to));
        return to.ToArray();
    }

    private static LibraryZip Open(byte[] zip)
    {
        var (open, why) = LibraryZip.Read(new MemoryStream(zip));
        Assert.True(open != null, why);
        return open!;
    }

    private static Dictionary<string, int?> Ticked(IEnumerable<ReturnGame> games) => games.Where(g => g.ByItself).ToDictionary(g => g.Id, g => g.BasedOn);
    private static Dictionary<string, int?> All(IEnumerable<ReturnGame> games) => games.ToDictionary(g => g.Id, g => g.BasedOn);

    /// <summary>What somebody sees of a Library: every game, who sees it, and all its versions with their words, dates and texts.</summary>
    private static string Shown(LibraryStore library) => string.Join("\n", library.Now.Games.Values.OrderBy(g => g.Id).Select(g =>
        $"{g.Id} {g.Everyone} {g.Added} now {g.Current.Content}: " + string.Join(" | ", g.Versions.Select(v =>
            $"{v.At:O} {v.Source} {v.App} {v.Note} {v.Title} {string.Join(",", v.Tags)} {v.Players}-{v.PlayersMax} {string.Join(",", v.Pictures)} {v.Content} {LibraryBench.Hash(Encoding.UTF8.GetBytes(library.Text(g.Id, v.Number)!))}").Order())));

    /// <summary>A Library somebody worked with: changed, hidden, deleted and new games, a picture.</summary>
    private void Work()
    {
        var picture = LibraryBench.Picture(5);
        Done(_library.Keep(LibraryBench.Hash(picture), picture));
        Save(_library, "war", "War", "changed online");
        Save(_library, "war", "War", "changed twice");
        Save(_library, null, "Mine", "only mine", false, LibraryBench.Hash(picture));
        Done(_library.Show("old-maid", false));
        Done(_library.Show("hearts", false));
        Done(_library.Remove("hearts"));
    }

    [Fact]
    public void A_lost_Library_comes_back_as_it_was()
    {
        Work();
        using var zip = Open(Everything(_library));
        var plan = _new.Compare(zip);
        Assert.Equal(new[] { "Hearts Hide", "Mine New", "Old Maid Hide", "War Changed" }, plan.Select(g => $"{g.Title} {g.Kind}"));
        Assert.All(plan, g => Assert.True(g.ByItself, g.Title));
        Done(_new.PutBack(zip, Ticked(plan)));

        // (a game that was deleted is only hidden: putting back takes nothing away)
        Assert.False(_new.Now.Games["hearts"].Everyone);
        var expected = Shown(_library).Split('\n');
        var there = Shown(_new).Split('\n').Where(l => !l.StartsWith("hearts ")).ToArray();
        // The app's version of War was there already, with the time it came in here
        Assert.Equal(expected.Select(Undated), there.Select(Undated));
        Assert.Contains(_new.Now.Games["war"].Versions, v => v.At == _library.Now.Games["war"].Current.At);
        Assert.NotNull(_new.FileOf(LibraryBench.Hash(LibraryBench.Picture(5))));
        Assert.False(_new.FileOf(LibraryBench.Hash(LibraryBench.Picture(5)))!.Value.Everyone);
        Assert.Empty(_new.Compare(zip).Where(g => g.Kind != ReturnKindEnum.Hide));

        // and it is on the disk
        _new.Dispose();
        _new = _other.Open();
        Assert.Equal(there, Shown(_new).Split('\n').Where(l => !l.StartsWith("hearts ")));
    }

    /// <summary>The real games of the app: whatever is in the Library has to come back out of its own file.</summary>
    [Fact]
    public void Every_game_of_the_app_goes_out_and_comes_back()
    {
        var ids = JsonNode.Parse(File.ReadAllText(Path.Combine(Simulation.LibraryGamesTests.Folder(), "index.json")))!.AsArray().Select(g => $"{g!["id"]}").ToArray();
        using var whole = new LibraryBench(ids);
        using var library = whole.Open();
        Assert.Equal(ids.Length, library.Now.Games.Count);
        using var zip = Open(Everything(library));
        using var none = new LibraryBench();
        foreach (var picture in Directory.GetFiles(Path.Combine(whole.Assets, "cards"), "*", SearchOption.AllDirectories))
        {
            var to = Path.Combine(none.Assets, Path.GetRelativePath(whole.Assets, picture));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(picture, to, true);
        }

        using var empty = none.Open();
        var plan = empty.Compare(zip);
        Assert.All(plan, g => Assert.Equal((g.Id, ReturnKindEnum.New, true, (string?)null, (string?)null), (g.Id, g.Kind, g.ByItself, g.Problem, g.Blocked)));
        Done(empty.PutBack(zip, Ticked(plan)));
        Assert.Equal(Shown(library), Shown(empty));
        Assert.Equal(library.Now.Mark, empty.Now.Mark);
        Assert.Equal(library.Now.OpenFiles.Order(), empty.Now.OpenFiles.Order());

        // The owner can change each of them: nothing the app brings is longer than what may go in
        foreach (var game in library.Now.Games.Values)
        {
            var json = JsonNode.Parse(library.Text(game.Id, game.Current.Number)!)!.AsObject();
            var draft = new LibraryDraft(game.Current.Title, game.Current.Description, game.Current.Tags, json, game.Current.Pictures) { Note = "Changed" };
            Assert.True(LibraryGate.WrongWords(draft) == null, $"{game.Id}: {LibraryGate.WrongWords(draft)}");
        }
    }

    private static string Undated(string line) => System.Text.RegularExpressions.Regex.Replace(line, @"\d{4}-\d\d-\d\dT[\d:.]+Z", "at");

    [Fact]
    public void Putting_back_loses_nothing_of_what_is_there()
    {
        Work();
        using var zip = Open(Everything(_library));
        // Here somebody went on with it after the file was made, and somebody else has a War of their own
        Save(_library, "war", "War", "after the file");
        var newer = _library.Now.Games["war"];
        var plan = _library.Compare(zip);
        Assert.Equal((ReturnKindEnum.Changed, false), (plan.Single().Kind, plan.Single().ByItself));
        var before = Shown(_library);
        Assert.Equal(LibraryAnswerEnum.Refused, _library.PutBack(zip, Ticked(plan)).Kind); // (nothing is ticked)
        Assert.Equal(before, Shown(_library));

        Done(_library.PutBack(zip, All(plan)));
        var war = _library.Now.Games["war"];
        Assert.Equal("changed twice", Description(_library, war));
        Assert.Equal(newer.Versions.Select(v => (v.Number, v.Content)), war.Versions.Select(v => (v.Number, v.Content)));
        Done(_library.Use("war", newer.Current.Number, war.Current.Number));
        Assert.Equal("after the file", Description(_library, _library.Now.Games["war"]));

        Save(_new, "war", "War", "mine here");
        Done(_new.Show("war", false));
        var here = _new.Now.Games["war"];
        plan = _new.Compare(zip);
        Assert.False(plan.Single(g => g.Id == "war").ByItself);
        Done(_new.PutBack(zip, All(plan.Where(g => g.Id == "war"))));
        war = _new.Now.Games["war"];
        Assert.Equal("changed twice", Description(_new, war));
        Assert.All(here.Versions, v => Assert.Contains(war.Versions, w => (w.Number, w.Content) == (v.Number, v.Content)));
        // What is hidden here is never shown to everyone by a file
        Assert.False(war.Everyone);
    }

    private static string Description(LibraryStore library, LibraryGame game) => $"{JsonNode.Parse(library.Text(game.Id, game.Current.Number)!)!["description"]}";

    [Fact]
    public void A_copy_of_the_state_before_is_kept()
    {
        Work();
        using var zip = Open(Everything(_library));
        var before = Shown(_new);
        Done(_new.PutBack(zip, Ticked(_new.Compare(zip))));
        _new.Dispose();
        // The copy made first is the one before the newest
        var copies = _other.Copies;
        File.Copy(copies[^2], _other.File, true);
        _new = _other.Open();
        Assert.Equal(before, Shown(_new));
    }

    [Fact]
    public void A_game_deleted_here_comes_back_only_when_it_is_chosen()
    {
        Save(_library, null, "Mine", "only mine", false);
        using var zip = Open(Everything(_library));
        Done(_library.Remove("mine"));
        var game = _library.Compare(zip).Single();
        Assert.Equal((ReturnKindEnum.Deleted, false, false), (game.Kind, game.ByItself, game.Everyone));
        Done(_library.PutBack(zip, All(new[] { game })));
        Assert.Equal("only mine", Description(_library, _library.Now.Games["mine"]));
        Assert.Empty(_library.Compare(zip));
    }

    [Fact]
    public void Two_games_never_get_the_same_name()
    {
        Save(_library, null, "Mine", "from the file");
        using var zip = Open(Everything(_library));
        Save(_new, null, "Another", "here");
        Save(_new, "another", "mine", "here");
        var plan = _new.Compare(zip);
        Assert.Contains("Another game is called mine", plan.Single().Blocked);
        Assert.False(plan.Single().ByItself);
        var before = Shown(_new);
        Assert.Equal(LibraryAnswerEnum.Refused, _new.PutBack(zip, All(plan)).Kind);
        Assert.Equal(before, Shown(_new));
    }

    [Fact]
    public void After_a_new_start_the_apps_newer_game_is_offered_and_the_owners_stays()
    {
        Save(_library, "war", "War", "changed online");
        using var zip = Open(Everything(_library));
        _new.Dispose();
        using var third = new LibraryBench("war");
        third.Push("war", g => g["description"] = "a newer one of the app");
        using var fresh = third.Open();
        Done(fresh.PutBack(zip, Ticked(fresh.Compare(zip))));
        var war = fresh.Now.Games["war"];
        Assert.Equal("changed online", Description(fresh, war));
        Assert.Equal("a newer one of the app", $"{JsonNode.Parse(fresh.Text("war", war.Offered!.Value)!)!["description"]}");
        _new = _other.Open();
    }

    [Fact]
    public void When_the_Library_changes_in_between_nothing_is_put_back()
    {
        Work();
        using var zip = Open(Everything(_library));
        var plan = _new.Compare(zip);
        Save(_new, "war", "War", "just now");
        var before = Shown(_new);
        var answer = _new.PutBack(zip, Ticked(plan));
        Assert.Equal(LibraryAnswerEnum.Refused, answer.Kind);
        Assert.Contains("in the meantime", answer.Text);
        // not even the games before it in the list
        Assert.Equal(before, Shown(_new));
        Assert.False(_new.Now.Games.ContainsKey("mine"));
    }

    // ---- Files that can't be used ----

    /// <summary>The same zip with something done to its entries.</summary>
    private static byte[] Changed(byte[] zip, Func<string, byte[], byte[]?> change, bool sealAgain = false)
    {
        using var to = new MemoryStream();
        using (var from = new ZipArchive(new MemoryStream(zip)))
        using (var made = new ZipArchive(to, ZipArchiveMode.Create, true))
        {
            var pieces = from.Entries.Select(e =>
            {
                using var read = e.Open();
                using var all = new MemoryStream();
                read.CopyTo(all);
                return (e.FullName, Bytes: change(e.FullName, all.ToArray()));
            }).Where(p => p.Bytes != null).ToDictionary(p => p.FullName, p => p.Bytes!);
            if (sealAgain) pieces["check.txt"] = Encoding.UTF8.GetBytes(LibraryBench.Hash(pieces["library.json"]));
            foreach (var (name, bytes) in pieces)
            {
                using var entry = made.CreateEntry(name).Open();
                entry.Write(bytes);
            }
        }

        return to.ToArray();
    }

    private static byte[] Listed(byte[] zip, Action<JsonObject> change) => Changed(zip, (name, bytes) =>
    {
        if (name != "library.json") return bytes;
        var list = JsonNode.Parse(bytes)!.AsObject();
        change(list);
        return Encoding.UTF8.GetBytes(list.ToJsonString());
    }, true);

    private static string Why(byte[] zip)
    {
        var (open, why) = LibraryZip.Read(new MemoryStream(zip));
        open?.Dispose();
        return why ?? "it can be used";
    }

    [Fact]
    public void A_file_of_a_newer_app_is_refused_as_a_whole()
    {
        var zip = Everything(_library);
        Assert.Equal("it can be used", Why(Listed(zip, _ => { })));
        Assert.Contains("was made with v9.1", Why(Listed(zip, l => l["app"] = "9.1")));
        Assert.Contains("was made with v", Why(Listed(zip, l => l["format"] = 2)));
    }

    [Fact]
    public void A_damaged_or_foreign_file_is_refused_as_a_whole()
    {
        var picture = LibraryBench.Picture(5);
        Done(_library.Keep(LibraryBench.Hash(picture), picture));
        Save(_library, null, "Mine", "x", true, LibraryBench.Hash(picture));
        var zip = Everything(_library);

        Assert.Contains("no zip file", Why(Array.Empty<byte>()));
        Assert.Contains("no zip file", Why(Encoding.UTF8.GetBytes("{\"name\":\"War\"}")));
        Assert.Contains("no zip file", Why(zip[..(zip.Length / 2)]));
        Assert.Contains("wasn't made with", Why(Changed(zip, (n, b) => n.StartsWith("games/") ? b : null)));
        Assert.Contains("wasn't made with", Why(Changed(zip, (n, b) => n == "library.json" ? "[]"u8.ToArray() : b)));
        Assert.Contains("wasn't made with", Why(Changed(zip, (n, b) => n == "library.json" ? "{\"games\":[]}"u8.ToArray() : b)));

        // One piece missing or another than the list says
        foreach (var what in new[] { "games/mine/1.json", "files/" + LibraryBench.Hash(picture), "check.txt" })
        {
            Assert.Contains("damaged", Why(Changed(zip, (n, b) => n.StartsWith(what) ? null : b)));
            Assert.Contains("damaged", Why(Changed(zip, (n, b) => n.StartsWith(what) ? b.Reverse().ToArray() : b)));
        }

        Assert.Contains("damaged", Why(Changed(zip, (n, b) => n == "library.json" ? Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(b).Replace("\"Mine\"", "\"Mime\"")) : b)));
        // A list that says nonsense
        foreach (var change in new Action<JsonObject>[]
                 {
                     l => l["games"]![0]!["current"] = 99, l => l["games"]![0]!["id"] = "../../etc", l => l["games"]![0]!["versions"] = new JsonArray(),
                     l => l["games"]!.AsArray().Add(l["games"]![0]!.DeepClone()), l => l["games"]![0]!["versions"]![0]!["source"] = 7, l => l["games"]![0] = null,
                     l => l["games"]![0]!["versions"]![0]!["title"] = new string('x', 500), l => l["games"]![0]!["versions"] = null, l => l["removed"] = null,
                     l => l["games"]![0]!["versions"]![0]!["app"] = "soon", l => l["games"]![0]!["versions"]![0]!["pictures"] = new JsonArray("nonsense"),
                 })
            Assert.Contains("damaged", Why(Listed(zip, change)));
    }

    /// <summary>Any one byte of the zip turned over: the file is refused, or it says the very same.</summary>
    [Fact]
    public void A_file_with_one_wrong_byte_is_refused_or_says_the_same()
    {
        using var small = new LibraryBench("war");
        using var library = small.Open();
        var zip = Everything(library);
        using var right = Open(zip);
        var random = new Random(4);
        var refused = 0;
        for (var i = 0; i < 300; i++)
        {
            var broken = (byte[])zip.Clone();
            broken[i < 40 ? zip.Length - 1 - i * 7 : random.Next(zip.Length)] ^= (byte)(1 << random.Next(8));
            var (open, why) = LibraryZip.Read(new MemoryStream(broken));
            if (open == null)
            {
                refused++;
                Assert.False(string.IsNullOrEmpty(why));
                continue;
            }

            using (open) Assert.Equal((right.Contents.Single(), right.Said.Games[0].Current, right.Said.Games[0].Everyone), (open.Contents.Single(), open.Said.Games[0].Current, open.Said.Games[0].Everyone));
        }

        Assert.True(refused > 150, $"only {refused} of 300 were refused");
    }

    [Fact]
    public void A_game_that_does_not_work_any_more_comes_back_hidden_or_only_as_a_version()
    {
        Save(_library, null, "Mine", "everyone sees it");
        Save(_library, "war", "War", "changed online");
        // As if this app didn't know an action any more that both use
        byte[] Broken(byte[] game)
        {
            var json = JsonNode.Parse(game)!.AsObject();
            json["rules"]![0]!["actions"]![0]!["id"] = 9999;
            return Encoding.UTF8.GetBytes(json.ToJsonString());
        }

        var shas = new Dictionary<string, string>();
        var zip = Changed(Everything(_library), (name, bytes) =>
        {
            if (name is not ("games/mine/1.json" or "games/war/2.json")) return bytes;
            var broken = Broken(bytes);
            shas[LibraryBench.Hash(bytes)] = LibraryBench.Hash(broken);
            return broken;
        });
        zip = Changed(zip, (name, bytes) => name != "library.json" ? bytes : Encoding.UTF8.GetBytes(shas.Aggregate(Encoding.UTF8.GetString(bytes), (t, s) => t.Replace(s.Key, s.Value))), true);
        using var open = Open(zip);
        var plan = _new.Compare(open);
        Assert.Equal(new[] { "Mine New False", "War Versions True" }, plan.Select(g => $"{g.Title} {g.Kind} {g.Everyone}"));
        Assert.All(plan, g => Assert.Contains("9999", g.Problem));
        var war = _new.Now.Games["war"].Current;
        Done(_new.PutBack(open, All(plan)));
        Assert.False(_new.Now.Games["mine"].Everyone);
        Assert.Equal(war.Number, _new.Now.Games["war"].Current.Number);
        Assert.Equal(2, _new.Now.Games["war"].Versions.Count);
    }

    /// <summary>
    /// A later app may read a setting another way, so an old version in the file is no game for it any more. The file has to
    /// come back all the same: with that version, so nothing is lost, and with everything else.
    /// </summary>
    [Fact]
    public void An_old_version_this_app_cannot_even_read_does_not_spoil_the_file()
    {
        var picture = LibraryBench.Picture(5);
        Done(_library.Keep(LibraryBench.Hash(picture), picture));
        Save(_library, null, "Mine", "the first", true, LibraryBench.Hash(picture));
        Save(_library, "mine", "Mine", "the second");
        Save(_library, null, "Other", "the only one");
        var shas = new Dictionary<string, string>();
        var zip = Changed(Everything(_library), (name, bytes) =>
        {
            if (name is not ("games/mine/1.json" or "games/other/1.json")) return bytes;
            var json = JsonNode.Parse(bytes)!.AsObject();
            json["players"] = "from two to four";
            var strange = Encoding.UTF8.GetBytes(json.ToJsonString());
            shas[LibraryBench.Hash(bytes)] = LibraryBench.Hash(strange);
            return strange;
        });
        zip = Changed(zip, (name, bytes) => name != "library.json" ? bytes : Encoding.UTF8.GetBytes(shas.Aggregate(Encoding.UTF8.GetString(bytes), (t, s) => t.Replace(s.Key, s.Value))), true);

        using var open = Open(zip);
        var plan = _new.Compare(open);
        Assert.Equal(new[] { "Mine New True", "Other New False" }, plan.Select(g => $"{g.Title} {g.Kind} {g.Everyone}"));
        Assert.Null(plan[0].Problem);
        Assert.NotNull(plan[1].Problem);
        Done(_new.PutBack(open, Ticked(plan)));
        var mine = _new.Now.Games["mine"];
        Assert.Equal("the second", Description(_new, mine));
        Assert.Contains("from two to four", _new.Text("mine", mine.Versions.Single(v => v.Number != mine.Current.Number).Number));
        Assert.Equal(2, mine.Versions.First(v => v.Number != mine.Current.Number).Players);
        Assert.NotNull(_new.FileOf(LibraryBench.Hash(picture)));

        // and it goes out and in once more, to the byte
        using var again = Open(Everything(_new));
        Assert.Empty(_new.Compare(again));
        // Putting the old one back in its place is refused with a reason, as for any version the app can't play
        Assert.Equal(LibraryAnswerEnum.Refused, _new.Use("mine", mine.Versions.Single(v => v.Number != mine.Current.Number).Number, mine.Current.Number).Kind);
    }

    // ---- Over the web ----

    [Fact]
    public async Task The_owner_downloads_everything_and_puts_it_back_over_the_web()
    {
        Work();
        _library.Dispose();
        _new.Dispose();
        var password = OwnerAccessTests.NewPassword();
        byte[] zip;
        using (var app = RunningApp.Start(_bench, password))
        {
            var cookie = await app.SignIn(password);
            Assert.Equal((null, 4), Reminder(await Json(app, "/api/owner/library", cookie)));
            using (var answer = await app.Call("GET", "/api/owner/library/everything", cookie: cookie))
            {
                Assert.Equal((HttpStatusCode.OK, "application/zip"), (answer.StatusCode, answer.Content.Headers.ContentType!.MediaType));
                Assert.True(answer.Headers.CacheControl!.NoStore);
                zip = await answer.Content.ReadAsByteArrayAsync();
                Assert.Equal(answer.Content.Headers.ContentLength, zip.Length);
            }

            // No password, and nothing of a sign-in
            using (var pieces = new ZipArchive(new MemoryStream(zip)))
                foreach (var entry in pieces.Entries.Where(e => !e.FullName.StartsWith("files/")))
                {
                    var text = await new StreamReader(entry.Open()).ReadToEndAsync();
                    Assert.DoesNotContain(password, text);
                    Assert.DoesNotContain(cookie.Split('=')[1], text);
                    Assert.DoesNotContain("sign_in", text);
                }

            for (var i = 0; i < 50 && Reminder(await Json(app, "/api/owner/library", cookie)).Last == null; i++) await Task.Delay(100);
            var (last, changed) = Reminder(await Json(app, "/api/owner/library", cookie));
            Assert.NotNull(last);
            Assert.Equal(0, changed);
            _library = _bench.Open();
        }

        using (var app = RunningApp.Start(_other, password))
        {
            var cookie = await app.SignIn(password);
            var before = app.Library.Now.Mark;
            using (var wrong = await app.Call("POST", "/api/owner/library/everything", new ByteArrayContent(zip[..^500]), cookie))
            {
                Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
                Assert.Contains("Nothing was changed", await wrong.Content.ReadAsStringAsync());
            }

            async Task<JsonNode> Look()
            {
                using var answer = await app.Call("POST", "/api/owner/library/everything", new ByteArrayContent(zip), cookie);
                Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
                return JsonNode.Parse(await answer.Content.ReadAsStringAsync())!;
            }

            var first = await Look();
            var plan = await Look();
            Assert.Equal(before, app.Library.Now.Mark);
            var games = plan["games"]!.AsArray().ToDictionary(g => $"{g!["id"]}", g => (int?)g!["basedOn"]);
            Task<HttpStatusCode> Put(string key) => app.Status("POST", "/api/owner/library/everything/put-back", JsonContent.Create(new { key, games }), cookie);
            Assert.Equal(HttpStatusCode.BadRequest, await Put($"{first["key"]}")); // (only the file sent last waits)
            Assert.Equal(HttpStatusCode.BadRequest, await Put("nonsense"));
            Assert.Equal(before, app.Library.Now.Mark);
            Assert.Equal(HttpStatusCode.NoContent, await Put($"{plan["key"]}"));
            Assert.Equal(HttpStatusCode.BadRequest, await Put($"{plan["key"]}")); // (once is enough)
            Assert.True(app.Library.Now.Games.ContainsKey("mine"));
            Assert.Equal(new[] { "war" }, JsonNode.Parse(await app.Web.GetStringAsync("/api/library"))!.AsArray().Select(g => $"{g!["id"]}"));
            _new = _other.Open();
        }
    }

    private static async Task<JsonNode> Json(RunningApp app, string path, string cookie)
    {
        using var answer = await app.Call("GET", path, cookie: cookie);
        return JsonNode.Parse(await answer.Content.ReadAsStringAsync())!;
    }

    private static (string? Last, int Changed) Reminder(JsonNode all) => ((string?)all["downloads"]!["last"], (int)all["downloads"]!["changed"]!);

    [Fact]
    public void The_reminder_comes_30_days_after_the_last_file_when_something_changed()
    {
        var now = DateTime.UtcNow;
        bool Remind(double days) => _library.Downloads(now.AddDays(days)).Remind;
        Assert.False(Remind(400)); // nothing was ever changed
        Save(_library, "war", "War", "changed online");
        Done(_library.Show("old-maid", false));
        Assert.Equal((null, 2, false), _library.Downloads(now));
        Assert.False(Remind(29));
        Assert.True(Remind(31));
        _library.Downloaded(DateTime.UtcNow.AddSeconds(1));
        Assert.False(Remind(400));
        Assert.Equal(0, _library.Downloads(now).Changed);
        // (kept over a new start, and a change after it counts again)
        _library.Dispose();
        _library = _bench.Open();
        Assert.NotNull(_library.Downloads(now).Last);
        Thread.Sleep(1100);
        Done(_library.Show("old-maid", true));
        Assert.Equal(1, _library.Downloads(now).Changed);
        Assert.False(Remind(29));
        Assert.True(Remind(31));
    }

    public void Dispose()
    {
        _library.Dispose();
        _new.Dispose();
        _bench.Dispose();
        _other.Dispose();
    }
}

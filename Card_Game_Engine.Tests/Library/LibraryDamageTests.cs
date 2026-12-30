using System.Net;
using Card_Game_Engine.Services.Library;
using Microsoft.Data.Sqlite;

namespace Card_Game_Engine.Tests.Library;

/// <summary>v0.62: whatever happens to the Library's file, the app starts and shows games, and nothing of the owner's is thrown away.</summary>
public class LibraryDamageTests : IDisposable
{
    private readonly LibraryBench _bench = new("war");

    /// <summary>A Library with a game of the owner's, and at least one copy that has it.</summary>
    private void Fill()
    {
        using var library = _bench.Open();
        Assert.Equal(LibraryAnswerEnum.Done, library.Save(null, null, LibraryBench.Draft("Mine"), false).Kind);
        Assert.Equal(LibraryAnswerEnum.Done, library.Show("mine", true).Kind);
        Assert.NotEmpty(_bench.Copies);
    }

    private static void Overwrite(string file, Action<byte[]> damage)
    {
        var bytes = File.ReadAllBytes(file);
        damage(bytes);
        File.WriteAllBytes(file, bytes);
    }

    public static TheoryData<string> Damages => new() { "no database", "half of it", "holes", "head" };

    private static void Damage(string file, string how)
    {
        switch (how)
        {
            case "no database": File.WriteAllText(file, new string('x', 5000)); break;
            case "half of it": File.WriteAllBytes(file, File.ReadAllBytes(file)[..((int)new FileInfo(file).Length / 2)]); break;
            case "holes": Overwrite(file, b => { for (var at = 4096; at < b.Length; at += 4096) Array.Fill(b, (byte)0xEE, at, 64); }); break;
            case "head": Overwrite(file, b => Array.Clear(b, 0, 100)); break;
        }
    }

    [Theory]
    [MemberData(nameof(Damages))]
    public void A_damaged_file_is_put_aside_and_the_newest_copy_takes_its_place(string how)
    {
        Fill();
        Damage(_bench.File, how);
        var damaged = File.ReadAllBytes(_bench.File);
        using (var library = _bench.Open())
        {
            Assert.Null(library.Closed);
            Assert.Contains("damaged", library.Notice);
            Assert.True(library.Now.Games["mine"].Everyone);
            Assert.Equal(damaged, File.ReadAllBytes(Assert.Single(Directory.GetFiles(_bench.Folder, "library-damaged-*.db"))));
            Assert.Equal(LibraryAnswerEnum.Done, library.Show("mine", false).Kind);
        }

        using (var again = _bench.Open()) Assert.Contains("damaged", again.Notice); // until he has read it
        using (var again = _bench.Open()) Assert.Equal(LibraryAnswerEnum.Done, again.NoticeRead().Kind);
        using (var again = _bench.Open())
        {
            Assert.Null(again.Notice);
            Assert.False(again.Now.Games["mine"].Everyone);
        }
    }

    [Fact]
    public void A_damaged_copy_is_passed_over()
    {
        Fill();
        Assert.True(_bench.Copies.Length >= 2);
        Damage(_bench.File, "half of it");
        Damage(_bench.Copies[^1], "holes");
        using var library = _bench.Open();
        Assert.Null(library.Closed);
        Assert.False(library.Now.Games["mine"].Everyone); // the copy before the last change
    }

    [Fact]
    public void Without_any_whole_copy_the_Library_starts_again_from_the_apps_games()
    {
        Fill();
        foreach (var file in _bench.Copies.Append(_bench.File)) Damage(file, "no database");
        using var library = _bench.Open();
        Assert.Null(library.Closed);
        Assert.Contains("starts again", library.Notice);
        Assert.Equal(new[] { "war" }, library.Now.Games.Keys);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_missing_or_empty_file_comes_back_from_its_copy(bool empty)
    {
        Fill();
        File.Delete(_bench.File);
        if (empty) File.WriteAllBytes(_bench.File, Array.Empty<byte>());
        using var library = _bench.Open();
        Assert.Contains("missing", library.Notice);
        Assert.True(library.Now.Games["mine"].Everyone);
    }

    [Fact]
    public void A_file_of_a_newer_app_is_left_as_it_is()
    {
        Fill();
        using (var file = new SqliteConnection($"Data Source={_bench.File};Pooling=False"))
        {
            file.Open();
            using var command = file.CreateCommand();
            command.CommandText = "PRAGMA user_version = 99; UPDATE meta SET value = '99' WHERE key = 'readable-from';";
            command.ExecuteNonQuery();
        }

        var before = File.ReadAllBytes(_bench.File);
        using (var library = _bench.Open())
        {
            Assert.Contains("newer version", library.Closed);
            Assert.Equal(new[] { "war" }, library.Now.Games.Keys);
            Assert.Equal(LibraryAnswerEnum.Closed, library.Save(null, null, LibraryBench.Draft("Lost"), true).Kind);
        }

        Assert.Equal(before, File.ReadAllBytes(_bench.File));
    }

    [Fact]
    public void A_file_that_can_only_be_read_is_still_shown()
    {
        Fill();
        File.SetAttributes(_bench.File, FileAttributes.ReadOnly);
        using var library = _bench.Open();
        Assert.NotNull(library.Closed);
        Assert.True(library.Now.Games["mine"].Everyone);
        Assert.NotNull(library.Json("mine", 1));
        Assert.Equal(LibraryAnswerEnum.Closed, library.Show("mine", false).Kind);
    }

    [Fact]
    public void Without_a_place_for_a_file_the_apps_games_are_shown()
    {
        File.WriteAllText(_bench.Folder, "a file where the folder should be");
        using var library = _bench.Open();
        Assert.NotNull(library.Closed);
        Assert.Equal(new[] { "war" }, library.Now.Games.Keys);
        Assert.NotNull(library.Json("war", 1));
    }

    /// <summary>The whole app, with a file nobody can write (a full disk does the same): it starts, plays, and its owner can sign in to see why.</summary>
    [Fact]
    public async Task The_app_starts_and_its_owner_can_sign_in_when_the_file_can_not_be_written()
    {
        Fill();
        File.SetAttributes(_bench.File, FileAttributes.ReadOnly);
        var password = OwnerAccessTests.NewPassword();
        using var app = RunningApp.Start(_bench, password);
        Assert.Equal(HttpStatusCode.OK, await app.Status("GET", "/health"));
        Assert.Contains("Mine", await app.Web.GetStringAsync("/api/library"));
        var cookie = await app.SignIn(password);
        using (var list = await app.Call("GET", "/api/owner/library", cookie: cookie)) Assert.Contains("can't be written", await list.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await app.Status("POST", "/api/owner/library/games/mine/show", System.Net.Http.Json.JsonContent.Create(new { everyone = false }), cookie));
        Assert.Equal(HttpStatusCode.NoContent, await app.Status("POST", "/api/owner/sign-out", cookie: cookie));
        Assert.Equal(HttpStatusCode.Unauthorized, await app.Status("GET", "/api/owner/library", cookie: cookie));
    }

    /// <summary>The file breaks while the app runs: visitors go on, nothing answers with an error page, changing is off.</summary>
    [Fact]
    public async Task A_file_that_breaks_while_the_app_runs_does_not_take_it_down()
    {
        Fill();
        var password = OwnerAccessTests.NewPassword();
        using (var app = RunningApp.Start(_bench, password))
        {
            var cookie = await app.SignIn(password);
            using (var file = new FileStream(_bench.File, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
            {
                var hole = Enumerable.Repeat((byte)0xEE, 4096).ToArray();
                for (var at = 0L; at < file.Length; at += hole.Length) file.Write(hole);
            }

            Assert.Contains("Mine", await app.Web.GetStringAsync("/api/library"));
            foreach (var path in new[] { "/api/library/games/mine", "/api/library/problems", "/api/owner/me", "/health", $"/api/library/files/{new string('0', 64)}" })
                Assert.True((int)await app.Status("GET", path, cookie: cookie) < 500, path);
            Assert.Equal(HttpStatusCode.OK, await app.Status("GET", "/api/owner/library", cookie: cookie));
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await app.Status("POST", "/api/owner/library/games/mine/show", System.Net.Http.Json.JsonContent.Create(new { everyone = false }), cookie));
        }

        using var library = _bench.Open();
        Assert.Null(library.Closed);
        Assert.True(library.Now.Games["mine"].Everyone);
    }

    public void Dispose() => _bench.Dispose();
}

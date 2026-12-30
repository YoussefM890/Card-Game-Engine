using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Controllers;
using Card_Game_Engine.Services.Library;
using Card_Game_Engine.Services.Stats;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;

namespace Card_Game_Engine.Tests.Library;

/// <summary>The app with one game for everyone from its own files (War), one the owner hid (Old Maid), and one only the owner has.</summary>
public sealed class OwnerAppFixture : IDisposable
{
    public LibraryBench Bench { get; } = new("war", "old-maid");
    public string Password { get; } = OwnerAccessTests.NewPassword();
    public RunningApp App { get; }
    public byte[] SecretPicture { get; } = LibraryBench.Picture(77);
    public string SecretHash => LibraryBench.Hash(SecretPicture);

    public OwnerAppFixture()
    {
        App = RunningApp.Start(Bench, Password);
        Assert.Equal(LibraryAnswerEnum.Done, App.Library.Keep(SecretHash, SecretPicture).Kind);
        Assert.Equal(LibraryAnswerEnum.Done, App.Library.Save(null, null, LibraryBench.Draft("Secret Game", null, SecretHash), false).Kind);
        Assert.Equal(LibraryAnswerEnum.Done, App.Library.Show("old-maid", false).Kind);
    }

    public void Dispose()
    {
        App.Dispose();
        Bench.Dispose();
    }
}

/// <summary>v0.62: what visitors can call. Every address of the running app is looked at, so a new one can't be forgotten.</summary>
public class OwnerAddressTests(OwnerAppFixture at) : IClassFixture<OwnerAppFixture>
{
    private RunningApp App => at.App;

    private static string Path(RouteEndpoint endpoint) => "/" + endpoint.RoutePattern.RawText!.TrimStart('/');
    private static bool Owners(RouteEndpoint endpoint) => Path(endpoint).StartsWith(OwnerGate.Path, StringComparison.OrdinalIgnoreCase);
    private static IEnumerable<string> Methods(RouteEndpoint endpoint) => endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? new[] { "GET", "POST" };

    private string Filled(RouteEndpoint endpoint) => Regex.Replace(Path(endpoint), @"\{([a-zA-Z]+)[^}]*\}", part => part.Groups[1].Value switch
    {
        "id" => "secret-game", "number" => "1", "hash" => at.SecretHash,
        _ => throw new InvalidOperationException($"This test needs to know what {part.Value} is in {endpoint.RoutePattern.RawText}."),
    });

    [Fact]
    public async Task Without_signing_in_no_address_of_the_owner_answers()
    {
        var before = App.Library.Now.Mark;
        var closed = App.Addresses.Where(e => Owners(e) && e.Metadata.GetMetadata<OpenToVisitorsAttribute>() == null).ToList();
        Assert.True(closed.Count >= 12, $"only {closed.Count} addresses were found");
        var ended = await App.SignIn(at.Password);
        Assert.Equal(HttpStatusCode.NoContent, await App.Status("POST", "/api/owner/sign-out", cookie: ended));
        foreach (var endpoint in closed)
        foreach (var method in Methods(endpoint))
        foreach (var cookie in new[] { null, "cge-owner=", "cge-owner=" + new string('a', 64), ended })
        {
            using var answer = await App.Call(method, Filled(endpoint), JsonContent.Create(new { everyone = true, number = 1, title = "x" }), cookie);
            Assert.True(answer.StatusCode == HttpStatusCode.Unauthorized, $"{method} {Filled(endpoint)}: {answer.StatusCode}");
            Assert.Equal("", await answer.Content.ReadAsStringAsync());
        }

        Assert.Equal(before, App.Library.Now.Mark);
    }

    [Fact]
    public async Task Another_website_can_not_use_the_owners_sign_in()
    {
        var before = App.Library.Now.Mark;
        var cookie = await App.SignIn(at.Password);
        foreach (var endpoint in App.Addresses.Where(Owners))
        foreach (var method in Methods(endpoint).Where(m => m != "GET"))
        {
            var path = Filled(endpoint);
            HttpContent Body() => JsonContent.Create(new { everyone = true, number = 1 });
            Assert.Equal(HttpStatusCode.Forbidden, await App.Status(method, path, Body(), cookie, header: false));
            Assert.Equal(HttpStatusCode.Forbidden, await App.Status(method, path, Body(), cookie, true, ("Sec-Fetch-Site", "cross-site")));
            Assert.Equal(HttpStatusCode.Forbidden, await App.Status(method, path, Body(), cookie, true, ("Sec-Fetch-Site", "same-site")));
            Assert.Equal(HttpStatusCode.Forbidden, await App.Status(method, path, Body(), cookie, true, ("Origin", "https://evil.example")));
            Assert.Equal(HttpStatusCode.Forbidden, await App.Status(method, path, Body(), cookie, true, ("Origin", "null")));
        }

        Assert.Equal(before, App.Library.Now.Mark);
    }

    private static readonly Type[] Gated = { typeof(OwnerController), typeof(OwnerLibraryController), typeof(OwnerStatsController) };

    /// <summary>What is counted is the owner's: no other address reaches the file of the numbers.</summary>
    [Fact]
    public void Nothing_outside_the_gate_reaches_the_numbers() =>
        Assert.All(App.Addresses.Where(e => !Owners(e) && e.Metadata.GetMetadata<ControllerActionDescriptor>() != null), e =>
            Assert.DoesNotContain(e.Metadata.GetMetadata<ControllerActionDescriptor>()!.ControllerTypeInfo.GetConstructors().SelectMany(c => c.GetParameters()),
                p => p.ParameterType == typeof(StatsStore)));

    /// <summary>Whoever adds an address that can reach the Library and isn't only for reading has to put it under api/owner.</summary>
    [Fact]
    public void Nothing_outside_the_gate_can_change_the_Library()
    {
        bool Reaches(ControllerActionDescriptor action) =>
            action.ControllerTypeInfo.GetConstructors().SelectMany(c => c.GetParameters()).Concat(action.MethodInfo.GetParameters())
                .Any(p => p.ParameterType == typeof(LibraryStore) || p.ParameterType == typeof(OwnerAccess));
        var reaching = App.Addresses.Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is { } action && Reaches(action)).ToList();
        Assert.Contains(reaching, Owners);
        var open = reaching.Where(e => !Owners(e)).ToList();
        Assert.NotEmpty(open);
        Assert.All(open, e => Assert.Equal(new[] { "GET" }, Methods(e)));
        Assert.All(App.Addresses.Where(Owners), e =>
            Assert.True(e.Metadata.GetMetadata<ControllerActionDescriptor>()!.ControllerTypeInfo.AsType() is { } type && Gated.Contains(type)));
        Assert.Equal(new[] { "me", "sign-in" }, App.Addresses.Where(e => e.Metadata.GetMetadata<OpenToVisitorsAttribute>() != null).Select(e => Path(e).Split('/')[^1]).Order());
    }

    [Fact]
    public async Task A_visitor_finds_a_hidden_game_nowhere()
    {
        var list = await App.Web.GetStringAsync("/api/library");
        Assert.Equal(new[] { "war" }, JsonNode.Parse(list)!.AsArray().Select(g => $"{g!["id"]}"));
        Assert.DoesNotContain("ecret", list);
        foreach (var path in new[]
                 {
                     "/api/library/games/secret-game", "/api/library/games/SECRET-GAME", "/api/library/games/old-maid", $"/api/library/files/{at.SecretHash}",
                     // the app's own files must not tell of a game the owner hid
                     "/assets/library/old-maid.json", "/assets/library/index.json", "/ASSETS/Library/old-maid.json", "/assets//library/old-maid.json", "/assets/library%2Fold-maid.json",
                 })
        foreach (var method in new[] { "GET", "HEAD" })
        {
            using var answer = await App.Call(method, path);
            Assert.True(answer.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed, $"{method} {path}: {answer.StatusCode}");
        }

        // A hidden game answers as one that was never there
        async Task<string> All(string path)
        {
            using var answer = await App.Call("GET", path);
            var body = Regex.Replace(await answer.Content.ReadAsStringAsync(), "\"traceId\":\"[^\"]*\"", "");
            return $"{answer.StatusCode} {string.Join(", ", answer.Headers.Where(h => h.Key != "Date").Select(h => $"{h.Key}={string.Join(",", h.Value)}"))} {body}";
        }

        Assert.Equal(await All("/api/library/games/never-was"), await All("/api/library/games/secret-game"));
        Assert.Equal(await All($"/api/library/files/{new string('0', 64)}"), await All($"/api/library/files/{at.SecretHash}"));
        // What a hidden game would need said is not said to visitors
        Assert.Equal("{}", await App.Web.GetStringAsync("/api/library/problems"));

        var cookie = await App.SignIn(at.Password);
        Assert.Equal(HttpStatusCode.OK, await App.Status("GET", $"/api/library/files/{at.SecretHash}", cookie: cookie));
        Assert.Equal(HttpStatusCode.OK, await App.Status("GET", "/api/owner/library/games/secret-game/1", cookie: cookie));
    }

    [Fact]
    public async Task Other_ways_to_write_the_address_find_no_way_around_the_gate()
    {
        foreach (var path in new[]
                 {
                     "/API/OWNER/library", "/api/owner/library/", "/api/Owner/Library", "//api/owner/library", "/api//owner/library", "/api/%6Fwner/library", "/api/owner%2Flibrary",
                     "/x/../api/owner/library", "/api/owner/library?x=1", "/api/owner;/library", "/OwnerLibrary", "/OwnerLibrary/All", "/Owner/Me", "/Library/List",
                 })
        {
            var answer = await Raw($"GET {path} HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n");
            Assert.DoesNotContain("ecret", answer);
            Assert.DoesNotContain("wrongTries", answer);
        }
    }

    /// <summary>A call exactly as written here (a client would tidy the address first).</summary>
    private async Task<string> Raw(string text)
    {
        using var socket = new System.Net.Sockets.TcpClient();
        await socket.ConnectAsync(App.Web.BaseAddress!.Host, App.Web.BaseAddress.Port);
        var stream = socket.GetStream();
        await stream.WriteAsync(System.Text.Encoding.ASCII.GetBytes(text));
        return await new StreamReader(stream).ReadToEndAsync();
    }

    [Fact]
    public async Task The_cookie_is_out_of_reach_of_scripts_and_other_sites()
    {
        async Task<string> Cookie(object body, params (string, string)[] more)
        {
            using var answer = await App.Call("POST", "/api/owner/sign-in", JsonContent.Create(body), null, true, more);
            Assert.Equal(HttpStatusCode.NoContent, answer.StatusCode);
            return answer.Headers.GetValues("Set-Cookie").Single().ToLowerInvariant();
        }

        var online = await Cookie(new { password = at.Password, stay = true }, ("X-Forwarded-Proto", "https"));
        Assert.StartsWith("__host-cge-owner=", online);
        foreach (var part in new[] { "; secure", "; httponly", "; samesite=strict", "; path=/", "; max-age=2592000" }) Assert.Contains(part, online);
        Assert.DoesNotContain("domain", online);
        Assert.DoesNotContain("max-age", await Cookie(new { password = at.Password, stay = false })); // gone with the browser
        // The cookie of a page without https is worth nothing on one with it
        var here = await App.SignIn(at.Password);
        Assert.Equal(HttpStatusCode.OK, await App.Status("GET", "/api/owner/library", cookie: here));
        Assert.Equal(HttpStatusCode.Unauthorized, await App.Status("GET", "/api/owner/library", null, here, true, ("X-Forwarded-Proto", "https")));
    }

    [Fact]
    public async Task What_is_too_big_or_no_call_at_all_is_turned_away()
    {
        // A visitor's upload isn't even read: the answer comes before the first byte
        var endless = new Unread(200_000_000);
        using (var call = new HttpRequestMessage(HttpMethod.Put, $"/api/owner/library/files/{at.SecretHash}") { Content = new StreamContent(endless) })
        {
            call.Headers.Add(OwnerGate.Header, "1");
            call.Headers.ExpectContinue = true;
            Assert.Equal(HttpStatusCode.Unauthorized, (await App.Web.SendAsync(call)).StatusCode);
            Assert.Equal(0, endless.Position);
        }

        var cookie = await App.SignIn(at.Password);
        var before = App.Library.Now.Mark;
        var big = LibraryBench.Picture(1, 5_000_001);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await App.Status("PUT", $"/api/owner/library/files/{LibraryBench.Hash(big)}", new ByteArrayContent(big), cookie));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await App.Status("POST", "/api/owner/library/games",
            JsonContent.Create(new { title = "Big", game = new { name = new string('x', 5_000_000) } }), cookie));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await App.Status("POST", "/api/owner/sign-in", JsonContent.Create(new { password = new string('x', 5000) })));
        StringContent Json(string text) => new(text, System.Text.Encoding.UTF8, "application/json");
        foreach (var body in new[]
                 {
                     "", "null", "[]", "{", "{}", """{"title":"x"}""", """{"title":"x","game":null}""", """{"title":"x","game":[]}""", """{"title":5,"game":{}}""", """{"title":"x","game":{}}""",
                     """{"title":"x","tags":[null],"pictures":[null],"game":{"name":"a","name":"b"}}""", """{"title":"x","pictures":["../library.db"],"game":{}}""",
                     "{\"title\":\"x\",\"game\":{\"rules\":" + new string('[', 500) + new string(']', 500) + "}}",
                 })
            Assert.True(await App.Status("POST", "/api/owner/library/games", Json(body), cookie) is HttpStatusCode.BadRequest or HttpStatusCode.Conflict, body[..Math.Min(80, body.Length)]);
        foreach (var hash in new[] { "x", new string('g', 64), "..%2F..%2Flibrary.db", at.SecretHash.ToUpperInvariant() })
            Assert.Equal(HttpStatusCode.BadRequest, await App.Status("PUT", $"/api/owner/library/files/{hash}", new ByteArrayContent(at.SecretPicture), cookie));
        foreach (var (method, path, body) in new[]
                 {
                     ("POST", "/api/owner/library/games/secret-game/show", "null"), ("POST", "/api/owner/library/games/secret-game/use", "{}"), ("POST", "/api/owner/sign-in", "null"),
                     ("POST", "/api/owner/sign-in", """{"password":null}"""), ("POST", "/api/owner/library/games/never-was/show", """{"everyone":true}"""), ("DELETE", "/api/owner/library/games/war", ""),
                 })
            Assert.InRange((int)await App.Status(method, path, Json(body), cookie), 400, 499);
        Assert.Equal(before, App.Library.Now.Mark);
        Assert.Equal(HttpStatusCode.OK, await App.Status("GET", "/health"));
    }

    private sealed class Unread(long length) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => true;
        public override bool CanWrite => false;
        public override long Length => length;
        public override long Position { get; set; }
        public override int Read(byte[] buffer, int offset, int count) { Position += count; return count; }
        public override long Seek(long offset, SeekOrigin origin) => Position;
        public override void Flush() { }
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    [Fact]
    public async Task The_owner_adds_changes_and_is_told_when_somebody_was_faster()
    {
        var cookie = await App.SignIn(at.Password);
        var picture = LibraryBench.Picture(5);
        var hash = LibraryBench.Hash(picture);
        object Game(string title, string text, string? id = null, int? basedOn = null) =>
            new { id, basedOn, title, description = text, tags = new[] { "Luck" }, everyone = false, game = LibraryBench.Game(), pictures = new[] { hash } };
        async Task<(HttpStatusCode, JsonNode)> Save(object game)
        {
            using var answer = await App.Call("POST", "/api/owner/library/games", JsonContent.Create(game), cookie);
            return (answer.StatusCode, JsonNode.Parse(await answer.Content.ReadAsStringAsync())!);
        }

        // The picture isn't here yet: the page is told which one to send
        var (status, said) = await Save(Game("By Hand", "One"));
        Assert.Equal((HttpStatusCode.Conflict, hash), (status, $"{said["missing"]![0]}"));
        Assert.Equal(HttpStatusCode.NoContent, await App.Status("PUT", $"/api/owner/library/files/{hash}", new ByteArrayContent(picture), cookie));
        (status, said) = await Save(Game("By Hand", "One"));
        Assert.Equal((HttpStatusCode.OK, "by-hand", 1), (status, $"{said["id"]}", (int)said["current"]!));
        (status, said) = await Save(Game("By Hand", "Two", "by-hand", 1));
        Assert.Equal((HttpStatusCode.OK, 2), (status, (int)said["current"]!));
        (status, said) = await Save(Game("By Hand", "Three", "by-hand", 1));
        Assert.Equal((HttpStatusCode.Conflict, 2), (status, (int)said["current"]!));
        Assert.Contains("changed in the meantime", $"{said["error"]}");
        Assert.Equal(HttpStatusCode.NoContent, await App.Status("DELETE", "/api/owner/library/games/by-hand", cookie: cookie));
        Assert.Equal(HttpStatusCode.NotFound, await App.Status("GET", "/api/owner/library/games/by-hand/1", cookie: cookie));
    }
}

/// <summary>v0.62: servers of another kind: hosted without a password, and one whose password is changed.</summary>
public class OwnerServerTests
{
    [Fact]
    public async Task Hosted_without_a_password_nobody_can_change_anything()
    {
        using var bench = new LibraryBench("war");
        using var app = RunningApp.Start(bench, null);
        var me = JsonNode.Parse(await app.Web.GetStringAsync("/api/owner/me"))!;
        Assert.Equal((false, false, false), ((bool)me["signedIn"]!, (bool)me["canSignIn"]!, (bool)me["local"]!));
        Assert.Equal(HttpStatusCode.Unauthorized, await app.Status("POST", "/api/owner/sign-in", JsonContent.Create(new { password = "" })));
        Assert.Equal(HttpStatusCode.Unauthorized, await app.Status("GET", "/api/owner/library"));
        Assert.Equal(HttpStatusCode.OK, await app.Status("GET", "/api/library/games/war"));
    }

    [Fact]
    public async Task A_new_password_ends_every_sign_in_and_a_new_start_does_not()
    {
        using var bench = new LibraryBench("war");
        var password = OwnerAccessTests.NewPassword();
        string cookie;
        using (var app = RunningApp.Start(bench, password)) cookie = await app.SignIn(password);
        using (var app = RunningApp.Start(bench, password)) Assert.Equal(HttpStatusCode.OK, await app.Status("GET", "/api/owner/library", cookie: cookie));
        using (var app = RunningApp.Start(bench, OwnerAccessTests.NewPassword())) Assert.Equal(HttpStatusCode.Unauthorized, await app.Status("GET", "/api/owner/library", cookie: cookie));
    }

    /// <summary>The owner's switches that stay: also for the first visitor after a new start of the whole app.</summary>
    [Fact]
    public async Task What_the_owner_switched_off_is_off_after_a_new_start()
    {
        using var bench = new LibraryBench("war");
        var password = OwnerAccessTests.NewPassword();
        static async Task<(bool Ai, bool Chats)> State(RunningApp app, string cookie)
        {
            using var answer = await app.Call("GET", "/api/owner/stats/now", cookie: cookie);
            var state = JsonNode.Parse(await answer.Content.ReadAsStringAsync())!["state"]!;
            return ((bool)state["ai"]!, (bool)state["savesChats"]!);
        }

        using (var app = RunningApp.Start(bench, password))
        {
            var cookie = await app.SignIn(password);
            Assert.Equal((true, true), await State(app, cookie));
            foreach (var what in new[] { "ai", "save-chats" }) Assert.Equal(HttpStatusCode.OK, await app.Status("PUT", $"/api/owner/stats/{what}", JsonContent.Create(new { on = false }), cookie));
        }

        using (var app = RunningApp.Start(bench, password)) Assert.Equal((false, false), await State(app, await app.SignIn(password)));
    }

    [Fact]
    public async Task A_visitor_can_send_a_note_only_while_the_owner_takes_them()
    {
        using var bench = new LibraryBench("war");
        var password = OwnerAccessTests.NewPassword();
        using var app = RunningApp.Start(bench, password);
        Task<HttpStatusCode> Send(string text) => app.Status("POST", "/api/notes", JsonContent.Create(new { text, page = "home", phone = false }), header: false);
        Task<HttpStatusCode> Take(bool on, string? cookie) => app.Status("PUT", "/api/owner/stats/take-notes", JsonContent.Create(new { on }), cookie);
        Assert.Equal(HttpStatusCode.NotFound, await Send("Hello"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Take(true, null));
        var owner = await app.SignIn(password);
        Assert.Equal(HttpStatusCode.OK, await Take(true, owner));
        // (as long as JSON can write 2,000 letters)
        foreach (var text in new[] { "Hello", new string('é', SentNotes.LongestNote) }) Assert.Equal(HttpStatusCode.NoContent, await Send(text));
        Assert.Equal(HttpStatusCode.BadRequest, await Send(" "));
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, await Send(new string('x', 20_000)));
        Assert.Equal(HttpStatusCode.OK, await Take(false, owner));
        Assert.Equal(HttpStatusCode.NotFound, await Send("Hello again"));
        Assert.Equal(2, app.Get<StatsStore>().Read(d => d.OpenNotes()));
    }

    [Fact]
    public async Task Five_wrong_passwords_shut_the_door()
    {
        using var bench = new LibraryBench("war");
        var password = OwnerAccessTests.NewPassword();
        using var app = RunningApp.Start(bench, password);
        var answers = await Task.WhenAll(Enumerable.Range(0, OwnerAccess.WrongTries).Select(i => app.Status("POST", "/api/owner/sign-in", JsonContent.Create(new { password = $"wrong {i}" }))));
        Assert.Equal(OwnerAccess.WrongTries - 1, answers.Count(a => a == HttpStatusCode.Unauthorized));
        using var shut = await app.Call("POST", "/api/owner/sign-in", JsonContent.Create(new { password }));
        Assert.Equal(HttpStatusCode.TooManyRequests, shut.StatusCode);
        Assert.InRange(shut.Headers.RetryAfter!.Delta!.Value.TotalMinutes, 14, 15);
        Assert.Contains("15 minutes", await shut.Content.ReadAsStringAsync());
        // Another header doesn't make a visitor somebody else
        Assert.Equal(HttpStatusCode.TooManyRequests, await app.Status("POST", "/api/owner/sign-in", JsonContent.Create(new { password }), null, true, ("X-Real-IP", "9.9.9.9")));
    }
}

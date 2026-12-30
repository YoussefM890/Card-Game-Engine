using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Card_Game_Engine.Controllers;
using Card_Game_Engine.Models.Ai;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Providers;
using Card_Game_Engine.Services.Stats;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>v0.62: the chats with the AI, saved for the owner: only when the page says so, and nothing of who wrote them.</summary>
public class ChatTests : IDisposable
{
    private const string Key = "sk-ant-api03-Made_up-0123456789abcdef";
    private const string AGame = "Here it is.\n\n```python\ngame = Game(\"Dragons\")\n```";

    private readonly StatsBench _bench = new();
    private readonly Made _web = new();

    public ChatTests() => _bench.Stats.Read(_ => 0); // (the file is open, as it is a moment after the start)
    public void Dispose() => _bench.Dispose();

    /// <summary>In place of the internet: answers with what the test wrote.</summary>
    private sealed class Made : HttpMessageHandler, IHttpClientFactory
    {
        public string Answer = "";
        public HttpStatusCode Status = HttpStatusCode.OK;
        public int Asked;
        public Action? WhileItAnswers;
        public HttpClient CreateClient(string name) => new(this, false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken stop)
        {
            Asked++;
            WhileItAnswers?.Invoke();
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Answer, Encoding.UTF8, "text/event-stream") });
        }
    }

    private sealed class Env : IWebHostEnvironment
    {
        private static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "Card_Game_Engine");
        public string ContentRootPath { get; set; } = Path.GetFullPath(Root());
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Card_Game_Engine";
        public string EnvironmentName { get; set; } = "Development";
    }

    private static string Event(string json) => $"event: {JsonNode.Parse(json)!["type"]}\ndata: {json}\n\n";

    /// <summary>A stream as the Claude docs show it (build-with-claude/streaming), with this text.</summary>
    private static string Streamed(string text) =>
        Event("""{"type":"message_start","message":{"id":"msg_1","type":"message","role":"assistant","content":[],"model":"claude-sonnet-5-5","stop_reason":null,"usage":{"input_tokens":25,"cache_creation_input_tokens":300,"cache_read_input_tokens":41000,"output_tokens":1}}}""")
        + Event("""{"type":"content_block_start","index":0,"content_block":{"type":"text","text":""}}""") + Event("""{"type":"ping"}""")
        + string.Concat(text.Chunk(7).Select(part => Event(new JsonObject { ["type"] = "content_block_delta", ["index"] = 0, ["delta"] = new JsonObject { ["type"] = "text_delta", ["text"] = new string(part) } }.ToJsonString())))
        + Event("""{"type":"content_block_stop","index":0}""") + Event("""{"type":"message_delta","delta":{"stop_reason":null},"usage":{"output_tokens":9}}""")
        + Event("""{"type":"message_delta","delta":{"stop_reason":"end_turn","stop_sequence":null},"usage":{"output_tokens":15}}""") + Event("""{"type":"message_stop"}""");

    /// <summary>Asks as the page does, from this address. Returns what the page gets.</summary>
    private async Task<string> Ask(long chat, string? said = "A game with dragons", bool noted = true, string? key = Key, string provider = "claude", string? sent = null, string phase = "generating",
        string address = "10.1.2.3", CancellationToken stop = default, string? ours = null)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Ai:AnthropicApiKey"] = ours }).Build();
        var proxy = new AiProxyService(new IAiProvider[] { new ClaudeProvider(_web, config) }, new Env());
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse(address);
        http.Request.Headers.Cookie = "cge-browser=u-0123456789abcdef";
        var page = new MemoryStream();
        http.Response.Body = page;
        var controller = new AiController(proxy, _bench.Counts, _bench.Switches, _bench.Problems, _bench.Chats, CallerAddress.Of(config)) { ControllerContext = new ControllerContext { HttpContext = http } };
        await controller.Chat(new AiChatRequest
        {
            Provider = provider, Phase = phase, ApiKey = key, Messages = new() { new() { Role = "user", Content = sent ?? said ?? "Go on." } }, Chat = new() { Id = chat, Said = said, Noted = noted },
        }, stop);
        return Encoding.UTF8.GetString(page.ToArray());
    }

    private List<SavedChat> Chats(string? ended = null) => _bench.Stats.Read(d => d.SavedChats(100, ended))!;
    private List<AnswerRow> Answers(long chat) => _bench.Stats.Read(d => d.Chat(chat))!;

    [Fact]
    public async Task A_chat_is_saved_with_its_words_and_what_it_took()
    {
        _web.Answer = Streamed("Do dragons fly?");
        var page = await Ask(7, sent: "# The game in the builder\n\nA game with dragons", phase: "gathering");
        Assert.DoesNotContain("41000", page); // (what it took is not the page's business)
        Assert.EndsWith("data: [DONE]\n\n", page);
        _bench.Clock.Goes(TimeSpan.FromMinutes(4));
        _web.Answer = Streamed(AGame);
        await Ask(7, "Yes");
        await Ask(7, null, key: null, ours: "sk-ant-ours-000000"); // (the app asks once more by itself, with the server's own key)

        var chat = Assert.Single(Chats());
        Assert.Equal((7, 2, 3, 0, "claude", "claude-sonnet-5-5", "ours"), (chat.Id, chat.Said, chat.Answers, chat.Failures, chat.Provider, chat.Model, chat.Payer));
        Assert.Equal((75, 45, 900, 123000), (chat.In, chat.Out, chat.CacheWritten, chat.CacheRead));
        Assert.Equal((true, false, "A game with dragons"), (chat.Game, chat.Failed, chat.First));
        Assert.Equal(240, chat.At - _bench.Clock.Unix + 480);

        var answers = Answers(7);
        Assert.Equal(new[] { "A game with dragons", "Yes", null }, answers.Select(a => a.Said));
        Assert.Equal(new[] { "own", "own", "ours" }, answers.Select(a => a.Payer));
        Assert.Equal(new[] { false, true, true }, answers.Select(a => a.Game));
        Assert.Equal(new AiUsage("claude-sonnet-5-5", 25, 15, 300, 41000), answers[0].Usage);
        Assert.Equal("Do dragons fly?", SqliteFile.Unpack(answers[0].Reply!));
        Assert.Equal("# The game in the builder\n\nA game with dragons", SqliteFile.Unpack(_bench.Stats.Read(d => d.SentFor(7, answers[0].Id))!));
        Assert.Null(_bench.Stats.Read(d => d.SentFor(8, answers[0].Id)));
        Assert.All(answers, a => Assert.Equal(AnswerEndEnum.Whole, a.End));
    }

    /// <summary>What the page tells the person: the chat, not their name, their key or anything about them.</summary>
    [Fact]
    public async Task Nothing_says_who_wrote_it()
    {
        var room = await _bench.Table(origin: new("built", null, "a")); // (Hanna and Gustav are here while they write)
        _web.Answer = Streamed($"Your key {Key} looks fine. Write to me: anna@example.org.");
        await Ask(5, $"my key is {Key} and AIzaMadeUpKey0123456, browser u-0123456789abcdef", key: Key);
        await Ask(5, "no pattern: 1234-strange-key", key: "1234-strange-key");
        (_web.Status, _web.Answer) = (HttpStatusCode.Unauthorized, "{\"error\":{\"message\":\"invalid x-api-key " + Key + "\"}}");
        await Ask(5, "and again");
        Assert.Equal(3, Answers(5).Count);

        var written = new StringBuilder(_bench.Written());
        foreach (var answer in Answers(5))
            written.Append(answer.Reply == null ? "" : SqliteFile.Unpack(answer.Reply)).Append(_bench.Stats.Read(d => d.SentFor(5, answer.Id)) is { } sent ? SqliteFile.Unpack(sent) : "");
        foreach (var secret in new[] { Key, "Made_up", "AIza", "strange-key", "Secretname", "Hanna", "0123456789abcdef", "10.1.2.3", "cge-browser", "anna@", room.Id })
            Assert.DoesNotContain(secret, written.ToString());
        Assert.Contains("looks fine", written.ToString());
    }

    [Fact]
    public async Task Without_the_line_on_the_page_nothing_is_saved_also_later()
    {
        _web.Answer = Streamed("Fine.");
        await Ask(1, noted: false);
        await Ask(1, noted: true); // (what was written before must not come in later)
        await Ask(0);
        await Ask(-4);
        await Ask(1L << 53);
        Assert.Empty(Chats());
        Assert.Equal(5, _web.Asked);
    }

    [Fact]
    public async Task Switched_off_nothing_is_saved_from_then_on_also_not_of_a_running_chat()
    {
        _web.Answer = Streamed("Fine.");
        await Ask(1, "before");
        _web.WhileItAnswers = () => _bench.Switches.SwitchChats(false);
        await Ask(1, "while it is switched off");
        _web.WhileItAnswers = null;
        await Ask(1, "after");
        await Ask(2, "another");
        _bench.Switches.SwitchChats(true);
        await Ask(1, "on again");
        await Ask(2, "on again");
        await Ask(3, "a new one");
        _web.WhileItAnswers = () =>
        {
            _bench.Switches.SwitchChats(false);
            _bench.Switches.SwitchChats(true);
        };
        await Ask(3, "off and on while it answers");
        Assert.Equal(new[] { "before", "a new one" }, Chats().OrderBy(c => c.Id).Select(c => c.First));
        Assert.All(Chats(), c => Assert.Equal(1, c.Answers));
        Assert.DoesNotContain("switched off", _bench.Written());
    }

    /// <summary>The page shows the line and the server saves by the same switch.</summary>
    [Fact]
    public void The_switch_stays_and_every_page_is_told()
    {
        Assert.True(_bench.Switches.Now.SavesChats);
        _bench.Switches.SwitchChats(false);
        Assert.Contains(_bench.Hub.All, s => s.What is AppState { SavesChats: false });
        _bench.Stats.Dispose();

        using var again = new StatsStore(_bench.Folder, NullLogger<StatsStore>.Instance, _bench.Clock);
        var switches = new AppSwitches(again);
        Assert.False(switches.Now.SavesChats); // (before the file is read nobody knows, so nothing is saved)
        switches.SwitchAi(false);
        Assert.False(switches.Now.SavesChats);
        Assert.Equal("off", again.Read(d => d.Setting("chats")));
        switches.SwitchChats(true);
        Assert.Equal("on", again.Read(d => d.Setting("chats")));
    }

    [Fact]
    public async Task It_says_how_a_chat_ended()
    {
        _web.Answer = Streamed("What kind of dragons?");
        await Ask(1, phase: "gathering");
        await Ask(2, phase: "gathering");
        _web.Answer = Streamed(AGame);
        await Ask(3);
        await Ask(4, phase: "facts"); // (a step before the build only talks about a game)
        (_web.Status, _web.Answer) = (HttpStatusCode.TooManyRequests, "{}");
        Assert.Contains("error", await Ask(2));
        Assert.Contains("Unknown provider", await Ask(5, provider: "nobody"));

        Assert.Equal(new long[] { 3 }, Chats(StatsDatabase.WithGame).Select(c => c.Id));
        Assert.Equal(new long[] { 2, 5 }, Chats(StatsDatabase.WithError).Select(c => c.Id).Order());
        Assert.Equal(new long[] { 1, 4 }, Chats(StatsDatabase.WithNothing).Select(c => c.Id).Order());
        Assert.Equal(2, _bench.Stats.Read(d => d.CountChats(StatsDatabase.WithError)));
        Assert.Equal(AnswerEndEnum.Failed, Answers(2)[^1].End);
        Assert.NotNull(Answers(2)[^1].Error);
    }

    [Fact]
    public async Task Stop_is_no_error()
    {
        using var stop = new CancellationTokenSource();
        _web.Answer = Streamed("A long answer.");
        _web.WhileItAnswers = stop.Cancel;
        await Ask(1, stop: stop.Token);
        Assert.Equal((AnswerEndEnum.Stopped, null), (Answers(1).Single().End, Answers(1).Single().Error));
        Assert.Empty(_bench.Wrong());
    }

    [Fact]
    public async Task The_game_that_came_out_of_it_is_found_and_whether_it_was_played()
    {
        _web.Answer = Streamed(AGame);
        await Ask(11);
        await _bench.Playing(new("ai", null, "g", 11));
        var game = Assert.Single(_bench.Games());
        var chat = Assert.Single(Chats());
        Assert.Equal(("Quick One", 1), (chat.Title, chat.Played));
        Assert.Equal((chat.Hash, 11), (game.Hash, game.Chat));

        // The chat goes, the game stays
        Assert.True(_bench.Chats.Delete(11));
        Assert.Empty(Chats());
        Assert.Null(Assert.Single(_bench.Games()).Chat);
        await Ask(11, "and one more"); // (its page is still open)
        Assert.Empty(Chats());
        // A game says only of a saved chat that it comes from it
        await _bench.Table("other", "friend", new("ai", null, "h", 12), StatsBench.Quick.Replace("Quick One", "Quick Two"));
        Assert.All(_bench.Games(), g => Assert.Null(g.Chat));
    }

    [Fact]
    public async Task A_chat_is_gone_after_90_days_and_the_oldest_makes_room()
    {
        _web.Answer = Streamed("Fine.");
        await Ask(1);
        _bench.Clock.Goes(TimeSpan.FromDays(50));
        await Ask(1, "still at it");
        await Ask(2);
        void TidyUp() => Assert.True(_bench.Stats.Change(d => d.ForgetChats((_bench.Clock.At - StatsStore.ChatsFor).ToUnixTimeSeconds())));
        _bench.Clock.Goes(TimeSpan.FromDays(89));
        TidyUp();
        Assert.Equal(2, Chats().Count);
        await Ask(3);
        _bench.Clock.Goes(TimeSpan.FromDays(2));
        TidyUp();
        Assert.Equal(new long[] { 3 }, Chats().Select(c => c.Id));

        // Games and chats make room together, the oldest first
        await _bench.Table(origin: new("built", null, "a"));
        Assert.Single(_bench.Games());
        _bench.Clock.Goes(TimeSpan.FromDays(1));
        await Ask(4);
        Assert.Equal(2, Chats().Count);
        _bench.Stats.Change(d => d.MakeRoom(0));
        Assert.Empty(Chats());
        Assert.Empty(_bench.Games());
    }

    [Fact]
    public async Task Nobody_fills_the_disk()
    {
        _web.Answer = Streamed("Fine.");
        await Ask(1, new string('x', 50) + " " + string.Concat(Enumerable.Repeat("word ", 20_000)), sent: string.Concat(Enumerable.Repeat("more ", 100_000)));
        var big = Answers(1).Single();
        Assert.Equal(SavedChats.LongestSaid, big.Said!.Length);
        Assert.Equal(SavedChats.LongestSent, SqliteFile.Unpack(_bench.Stats.Read(d => d.SentFor(1, big.Id))!)!.Length);
        for (var i = 0; i < StatsDatabase.MostAnswers + 5; i++) Assert.True(_bench.Stats.Change(d => d.Add(big with { Chat = 2 })));
        Assert.Equal(StatsDatabase.MostAnswers, Answers(2).Count);

        _bench.Stats.FreeSpace = () => 1000; // (the disk is almost full)
        await Ask(3);
        Assert.Empty(Answers(3));
        _bench.Stats.FreeSpace = () => null;
        var request = new AiChatRequest { Chat = new() { Id = 9, Said = "x", Noted = true } };
        var kept = Enumerable.Range(0, SavedChats.MostADay + 20).Count(_ => _bench.Chats.Begin(request, null, "10.9.9.9") != null);
        Assert.Equal(SavedChats.MostADay, kept);
    }
}

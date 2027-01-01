using System.Net;
using System.Text.Json;
using Card_Game_Engine.Controllers;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Stats;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>v0.63: "Was this helpful?" under an answer of the AI.</summary>
public class ThumbTests : IDisposable
{
    private readonly StatsBench _bench = new();
    private readonly AiBench _ai;
    private readonly AnswerThumbs _thumbs;

    public ThumbTests()
    {
        _ai = new AiBench(_bench);
        _thumbs = new AnswerThumbs(_bench.Stats, _bench.Switches, _bench.Chats, _bench.Clock);
        _bench.Stats.Read(_ => 0);
    }

    public void Dispose() => _bench.Dispose();

    /// <summary>A whole answer in this chat; the number the page gets for it.</summary>
    private async Task<long> Answered(long chat, string provider = "claude", string text = "Dragons fly.")
    {
        _ai.Web.Answer = provider == "claude" ? AiBench.Claude(text) : AiBench.Gemini(text);
        return AiBench.NumberOf(await _ai.Ask(chat, provider: provider)) ?? throw new InvalidOperationException("no number");
    }

    private ThumbAnswerEnum Press(long chat, long answer, bool? up, string? note = null, string address = "10.1.2.3", params string[] reasons) =>
        _thumbs.Set(address, new SentThumb(chat, answer, up, reasons, note));

    private ThumbRow? ThumbOf(long chat, int answer = 0) => _bench.Stats.Read(d => d.Chat(chat))![answer].Thumb;
    private List<SavedChat> Chats(string? ended = null) => _bench.Stats.Read(d => d.SavedChats(100, ended))!;

    [Fact]
    public async Task A_thumb_hangs_on_its_answer_and_can_be_changed_and_taken_back()
    {
        var (first, second) = (await Answered(1), await Answered(1));
        Assert.NotEqual(first, second);
        Assert.InRange(first, 1, (1L << 53) - 1); // (exact in a page)
        Assert.Equal(ThumbAnswerEnum.Kept, Press(1, second, true));
        Assert.Null(ThumbOf(1));
        Assert.Equal((true, 0, null), (ThumbOf(1, 1)!.Up, ThumbOf(1, 1)!.Reasons.Count, ThumbOf(1, 1)!.Note));

        // Down is kept at once, before a reason is given, and the reasons take its place
        _bench.Clock.Goes(TimeSpan.FromMinutes(3));
        Assert.Equal(ThumbAnswerEnum.Kept, Press(1, second, false));
        Assert.Equal(ThumbAnswerEnum.Kept, Press(1, second, false, "  The dragons\ndon't fly.  ", reasons: new[] { "notfound", "wrong", "<b>", "wrong" }));
        var thumb = ThumbOf(1, 1)!;
        Assert.Equal((_bench.Clock.Unix, false, "The dragons\ndon't fly."), (thumb.At, thumb.Up, thumb.Note));
        Assert.Equal(new[] { "wrong", "notfound" }, thumb.Reasons);

        // Up says nothing more, also when the page still sends the words
        Press(1, second, true, "old words", reasons: "wrong");
        Assert.Equal((true, 0, null), (ThumbOf(1, 1)!.Up, ThumbOf(1, 1)!.Reasons.Count, ThumbOf(1, 1)!.Note));
        Press(1, second, false, "A secret about dragons");
        Assert.Equal(ThumbAnswerEnum.Kept, Press(1, second, null));
        Assert.Null(ThumbOf(1, 1));
        Assert.Equal(ThumbAnswerEnum.Kept, Press(1, second, null)); // (twice is no harm)
        Assert.DoesNotContain("A secret about dragons", _bench.Written());
        Assert.Equal(2, _bench.Stats.Read(d => d.Chat(1))!.Count);
    }

    [Fact]
    public async Task Only_the_page_that_had_the_chat_can_press_it()
    {
        var (mine, theirs) = (await Answered(1), await Answered(2));
        Assert.Equal(ThumbAnswerEnum.Gone, Press(2, mine, false, "not mine"));
        Assert.Equal(ThumbAnswerEnum.Gone, Press(1, theirs, false));
        foreach (var guess in new[] { 0, 1, -1, mine + 1, long.MaxValue }) Assert.Equal(ThumbAnswerEnum.Gone, Press(1, guess, false));
        Assert.All(new[] { ThumbOf(1), ThumbOf(2) }, Assert.Null);
        // The owner's page gets the chat's number, never the answer's
        var owner = new OwnerStatsController(_bench.Stats, _bench.Counts, _bench.Switches);
        Press(1, mine, false, "wrong colour", reasons: "wrong");
        var seen = JsonSerializer.Serialize(((ObjectResult)owner.Chat(1)).Value) + JsonSerializer.Serialize(owner.Chats());
        Assert.Contains("wrong colour", seen);
        Assert.DoesNotContain(mine.ToString(), seen);
    }

    [Fact]
    public async Task The_owner_finds_what_did_not_help_and_how_each_AI_does()
    {
        Press(1, await Answered(1), true);
        Press(1, await Answered(1), false);
        Press(2, await Answered(2, "gemini"), true);
        Press(3, await Answered(3, text: "Here it is.\n\n```python\ngame = Game(\"Dragons\")\n```"), true);
        await Answered(4);
        Assert.Equal(new[] { new HelpfulCount("claude", "claude-sonnet-5-5", 2, 1), new HelpfulCount("gemini", "gemini-3.8-flash", 1, 0) }, _bench.Stats.Read(d => d.Helpful())!);
        Assert.Equal(new long[] { 1 }, Chats(StatsDatabase.Unhelpful).Select(c => c.Id));
        Assert.Equal(1, _bench.Stats.Read(d => d.CountChats(StatsDatabase.Unhelpful)));
        Assert.Equal(new[] { (1, 1, 1), (2, 1, 0), (3, 1, 0), (4, 0, 0) }, Chats().OrderBy(c => c.Id).Select(c => ((int)c.Id, c.Up, c.Down)));
        // How a chat ended is another thing
        Assert.Equal(new long[] { 3 }, Chats(StatsDatabase.WithGame).Select(c => c.Id));
        Assert.Equal(new long[] { 1, 2, 4 }, Chats(StatsDatabase.WithNothing).Select(c => c.Id).Order());
        Assert.Equal((2, 50, 30), (Chats().Single(c => c.Id == 1).Answers, Chats().Single(c => c.Id == 1).In, Chats().Single(c => c.Id == 1).Out)); // (counted once each, thumb or not)
    }

    /// <summary>Without a number the page shows no thumbs.</summary>
    [Fact]
    public async Task Only_an_answer_that_is_saved_and_whole_gets_a_number()
    {
        _ai.Web.Answer = AiBench.Claude("Fine.");
        Assert.NotNull(AiBench.NumberOf(await _ai.Ask(1)));
        Assert.Null(AiBench.NumberOf(await _ai.Ask(2, noted: false)));
        Assert.Null(AiBench.NumberOf(await _ai.Ask(0)));
        _bench.Stats.FreeSpace = () => 1000; // (the disk is almost full)
        Assert.Null(AiBench.NumberOf(await _ai.Ask(3)));
        _bench.Stats.FreeSpace = () => null;
        _ai.Web.Answer = AiBench.ClaudeBegins("Half of");
        Assert.Null(AiBench.NumberOf(await _ai.Ask(1)));
        (_ai.Web.Answer, _ai.Web.Status) = ("{}", HttpStatusCode.TooManyRequests);
        Assert.Null(AiBench.NumberOf(await _ai.Ask(1)));
        (_ai.Web.Answer, _ai.Web.Status, _ai.Web.WhileItAnswers) = (AiBench.Claude("Fine."), HttpStatusCode.OK, () => _bench.Switches.SwitchChats(false));
        Assert.Null(AiBench.NumberOf(await _ai.Ask(1)));
    }

    [Fact]
    public async Task Switched_off_nothing_is_kept()
    {
        var answer = await Answered(1);
        _bench.Switches.SwitchChats(false);
        Assert.Equal(ThumbAnswerEnum.Off, Press(1, answer, false, "too late"));
        _bench.Switches.SwitchChats(true);
        Assert.Null(ThumbOf(1));
        Assert.DoesNotContain("too late", _bench.Written());
    }

    [Fact]
    public async Task It_goes_with_its_chat()
    {
        var all = new List<(long Chat, long Answer)>();
        for (var chat = 1; chat <= 4; chat++)
        {
            all.Add((chat, await Answered(chat)));
            Press(chat, all[^1].Answer, false, $"note number {chat}.");
            _bench.Clock.Goes(TimeSpan.FromDays(40));
        }

        Assert.True(_bench.Chats.Delete(4)); // deleted by the owner
        Assert.Equal(ThumbAnswerEnum.Gone, Press(4, all[3].Answer, false, "once more")); // (its page is still open)
        _bench.Stats.Change(d => d.ForgetChats((_bench.Clock.At - StatsStore.ChatsFor).ToUnixTimeSeconds())); // 90 days
        Assert.Equal(new long[] { 3 }, Chats().Select(c => c.Id));
        Assert.Single(_bench.Stats.Read(d => d.Helpful())!);
        var written = _bench.Written();
        Assert.Contains("note number 3.", written);
        foreach (var gone in new[] { "note number 1.", "note number 2.", "note number 4.", "once more" }) Assert.DoesNotContain(gone, written);
        _bench.Stats.Change(d => d.MakeRoom(0)); // the file is too big
        Assert.Empty(_bench.Stats.Read(d => d.Helpful())!);
        Assert.DoesNotContain("note number 3.", _bench.Written());
    }

    [Fact]
    public async Task Nothing_says_who_pressed_it()
    {
        var answer = await Answered(1);
        Press(1, answer, false, $"My key {AiBench.Key} and AIzaMadeUpKey0123456, write to anna@example.org, browser u-0123456789abcdef", "198.51.100.77");
        Assert.Equal("My key [left out] and [left out], write to [left out], browser [left out]", ThumbOf(1)!.Note);
        foreach (var secret in new[] { "Made_up", "AIza", "anna@", "0123456789abcdef", "198.51.100.77" }) Assert.DoesNotContain(secret, _bench.Written());
    }

    [Fact]
    public async Task There_is_a_limit_to_length_and_number()
    {
        var answer = await Answered(1);
        Assert.Equal(ThumbAnswerEnum.TooLong, Press(1, answer, false, new string('x', AnswerThumbs.LongestNote + 1)));
        Assert.Null(ThumbOf(1));
        Assert.Equal(ThumbAnswerEnum.Kept, Press(1, answer, false, new string('x', AnswerThumbs.LongestNote)));
        for (var i = 1; i < AnswerThumbs.MostADay; i++) Assert.NotEqual(ThumbAnswerEnum.TooMany, Press(1, i, true)); // (also numbers somebody tries)
        Assert.Equal(ThumbAnswerEnum.TooMany, Press(1, answer, true));
        Assert.Equal(ThumbAnswerEnum.Kept, Press(1, answer, true, address: "10.9.9.9"));
        _bench.Clock.Goes(TimeSpan.FromDays(1));
        Assert.Equal(ThumbAnswerEnum.Kept, Press(1, answer, true));
    }

    /// <summary>The file as v0.62 left it: without what came after it.</summary>
    [Fact]
    public async Task A_file_of_v062_opens_and_keeps_everything()
    {
        await Answered(1, text: "Old words.");
        await Answered(1);
        var before = _bench.Stats.Read(d => d.Chat(1))!;
        _bench.Stats.Dispose();
        using (var old = new SqliteConnection($"Data Source={_bench.File};Pooling=False"))
        {
            old.Open();
            using var command = old.CreateCommand();
            command.CommandText = "DROP TABLE learner; DROP TABLE thumb; DROP INDEX answer_mark; ALTER TABLE answer DROP COLUMN mark; PRAGMA user_version = 5;";
            command.ExecuteNonQuery();
        }

        using var file = StatsDatabase.At(_bench.File);
        Assert.Equal(new[] { "Old words.", "Dragons fly." }, file.Chat(1).Select(a => SqliteFile.Unpack(a.Reply!)));
        Assert.Equal(before.Select(a => (a.Id, a.At, a.Said, a.Usage)), file.Chat(1).Select(a => (a.Id, a.At, a.Said, a.Usage)));
        Assert.All(file.Chat(1), a => Assert.Null(a.Thumb));
        Assert.Equal(0, file.CountChats(StatsDatabase.Unhelpful));
        Assert.False(file.Set(1, 0, new ThumbRow(1, true, Array.Empty<string>(), null))); // (an old answer has no number)
    }
}

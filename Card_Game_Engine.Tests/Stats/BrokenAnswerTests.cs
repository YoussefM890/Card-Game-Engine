using System.Text.Json.Nodes;
using Card_Game_Engine.Services;
using Card_Game_Engine.Services.Stats;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>v0.63: an answer that breaks off says so, keeps what was written, and is saved as failed.</summary>
public class BrokenAnswerTests : IDisposable
{
    private const string Half = "Dragons fly over the table, and then";
    private const string Overloaded = """{"type":"error","error":{"type":"overloaded_error","message":"Overloaded"}}""";
    private const string GeminiBusy = """{"error":{"code":503,"message":"The model is overloaded. Please try again later.","status":"UNAVAILABLE"}}""";

    private readonly StatsBench _bench = new();
    private readonly AiBench _ai;

    public BrokenAnswerTests()
    {
        _ai = new AiBench(_bench);
        _bench.Stats.Read(_ => 0);
    }

    public void Dispose() => _bench.Dispose();

    /// <summary>What the page gets for a stream: its text, and what it says went wrong (null: nothing).</summary>
    private async Task<(string Text, string? Error)> Asks(string provider, string stream, bool breaks = false)
    {
        (_ai.Web.Answer, _ai.Web.Breaks) = (stream, breaks);
        var page = await _ai.Ask(1, provider: provider);
        var events = AiBench.Events(page);
        Assert.True(events[^1].ContainsKey("done"));
        var error = events.SingleOrDefault(e => e.ContainsKey("error"));
        if (error != null) Assert.Same(error, events[^2]); // (nothing follows it, no number for a thumb either)
        return (AiBench.TextOf(page), (string?)error?["error"]);
    }

    private AnswerRow Saved() => _bench.Stats.Read(d => d.Chat(1))![^1];

    public static TheoryData<string, string, bool, string> Broken() => new()
    {
        { "claude", AiBench.ClaudeBegins(Half) + AiBench.Event(Overloaded), false, "Claude API: it is too busy at the moment. Overloaded" },
        { "claude", AiBench.ClaudeBegins(Half) + AiBench.Event("""{"type":"error","error":{"type":"api_error","message":"Internal server error"}}"""), false, "Claude API: the service is having problems. Internal server error" },
        { "claude", AiBench.ClaudeBegins(Half) + AiBench.Event("""{"type":"error","error":{"type":"rate_limit_error","message":"Slow down"}}"""), false, "Claude API: quota or rate limit reached. Slow down" },
        { "claude", AiBench.ClaudeBegins(Half) + AiBench.Event("""{"type":"error"}"""), false, "Claude API: the service is having problems." },
        { "claude", AiBench.ClaudeBegins(Half), false, "Claude API: the connection ended before the answer was whole." },
        { "claude", AiBench.ClaudeBegins(Half), true, "Claude API: the connection ended before the answer was whole." },
        { "claude", AiBench.Claude(Half, "refusal"), false, "Claude API: the AI stopped, because it may not write about something in this chat (refusal). Try it in other words." },
        { "gemini", AiBench.Gemini(Half, null) + "data: " + GeminiBusy + "\r\n\r\n", false, "Gemini: it is too busy at the moment. The model is overloaded. Please try again later." },
        { "gemini", AiBench.Gemini(Half, null) + JsonNode.Parse(GeminiBusy)!.ToJsonString(new() { WriteIndented = true }), false, "Gemini: it is too busy at the moment. The model is overloaded. Please try again later." },
        { "gemini", AiBench.Gemini(Half, null) + "[" + GeminiBusy + "]", false, "Gemini: it is too busy at the moment. The model is overloaded. Please try again later." },
        { "gemini", AiBench.Gemini(Half, null), false, "Gemini: the connection ended before the answer was whole." },
        { "gemini", AiBench.Gemini(Half, null), true, "Gemini: the connection ended before the answer was whole." },
        { "gemini", AiBench.Gemini(Half, "SAFETY"), false, "Gemini: the AI stopped, because it may not write about something in this chat (SAFETY). Try it in other words." },
        { "gemini", AiBench.Gemini(Half, "MALFORMED_RESPONSE"), false, "Gemini: the AI stopped before its answer was whole (MALFORMED_RESPONSE)." },
    };

    [Theory]
    [InlineData("end_turn", false, true)]
    [InlineData("end_turn", true, false)]
    [InlineData("max_tokens", false, false)]
    public async Task Half_a_game_is_no_game(string stop, bool breaks, bool isGame)
    {
        const string text = "Here it is.\n\n```python\ngame = Game(\"War\")\n";
        await Asks("claude", breaks ? AiBench.ClaudeBegins(text) : AiBench.Claude(text, stop), breaks);
        Assert.Equal(isGame, Saved().Game);
        Assert.Equal(isGame ? 1 : 0, _bench.Stats.Read(d => d.SavedChats(9, StatsDatabase.WithGame))!.Count);
    }

    [Theory]
    [MemberData(nameof(Broken))]
    public async Task It_says_so_and_keeps_what_was_written(string provider, string stream, bool breaks, string error)
    {
        Assert.Equal((Half, error), await Asks(provider, stream, breaks));
        var saved = Saved();
        Assert.Equal((AnswerEndEnum.Failed, error, Half), (saved.End, saved.Error, SqliteFile.Unpack(saved.Reply!)));
        Assert.Contains(_bench.Wrong(), p => p.Kind == AppProblems.Ai && p.Text.Contains(error));
        Assert.Single(_bench.Stats.Read(d => d.SavedChats(9, StatsDatabase.WithError))!);
    }

    [Theory]
    [InlineData("claude", "max_tokens")]
    [InlineData("claude", "model_context_window_exceeded")]
    [InlineData("gemini", "MAX_TOKENS")]
    public async Task An_answer_that_got_too_long_is_no_error(string provider, string stop)
    {
        _ai.Web.Answer = provider == "claude" ? AiBench.Claude(Half, stop) : AiBench.Gemini(Half, stop);
        var page = await _ai.Ask(1, provider: provider);
        Assert.Equal(Half, AiBench.TextOf(page));
        Assert.Contains(AiBench.Events(page), e => (string?)e["status"] == "length-limit");
        Assert.DoesNotContain("error", page);
        Assert.Equal(AnswerEndEnum.TooLong, Saved().End);
    }

    [Theory]
    [InlineData("claude", "claude-sonnet-5-5")]
    [InlineData("gemini", "gemini-3.8-flash")]
    public async Task A_whole_answer_is_whole(string provider, string model)
    {
        Assert.Equal(("Do dragons fly? \"Yes\", said Ødger.", null), await Asks(provider, provider == "claude" ? AiBench.Claude("Do dragons fly? \"Yes\", said Ødger.") : AiBench.Gemini("Do dragons fly? \"Yes\", said Ødger.")));
        Assert.Equal((AnswerEndEnum.Whole, model), (Saved().End, Saved().Usage.Model));
        Assert.Empty(_bench.Wrong());
    }

    [Fact]
    public async Task A_question_Gemini_does_not_take_says_why() =>
        Assert.Equal(("", "Gemini: the AI stopped, because it may not write about something in this chat (PROHIBITED_CONTENT). Try it in other words."),
            await Asks("gemini", """data: {"promptFeedback":{"blockReason":"PROHIBITED_CONTENT"},"modelVersion":"gemini-3.8-flash"}""" + "\n\n"));

    /// <summary>It was taken for somebody who left, so the page was told nothing.</summary>
    [Fact]
    public async Task An_AI_that_does_not_answer_in_time_is_an_error()
    {
        _ai.Web.WhileItAnswers = () => throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 100 seconds elapsing.");
        Assert.Equal(("", "Claude API: no answer came in time."), await Asks("claude", ""));
        Assert.Equal(AnswerEndEnum.Failed, Saved().End);
    }
}

using Card_Game_Engine.Services.Stats;
using Microsoft.Extensions.Logging;

namespace Card_Game_Engine.Tests.Stats;

/// <summary>v0.62: what goes wrong, each once, without anything of a person in it.</summary>
public class ProblemTests : IDisposable
{
    private readonly StatsBench _bench = new();
    public void Dispose() => _bench.Dispose();

    [Theory]
    [InlineData("invalid x-api-key: sk-ant-api03-Abc_def-123456789", "Abc_def")]
    [InlineData("Incorrect API key provided: AIzaSyA1234567890abcdefg", "AIza")]
    [InlineData("{\"x-api-key\":\"plainwords\"}", "plainwords")]
    [InlineData("Authorization: Bearer abcdef123456", "abcdef")]
    [InlineData("the api key 12ab34cd56ef is wrong", "12ab34")]
    [InlineData("mail anna.smith+cge@example.co.uk now", "anna")]
    [InlineData("no answer from 192.168.17.4:5000", "192.168")]
    [InlineData("no answer from 2a02:810d:4bc0:1234::17", "810d")]
    [InlineData("user u-0123456789abcdef0123456789abcdef is gone", "0123456789")]
    [InlineData("tab 3f2504e0-4f89-11d3-9a0c-0305e82c3301", "4f89")]
    [InlineData("at C:\\Users\\Hanna\\app\\x.cs:line 3", "Hanna")]
    [InlineData("at /home/hanna/app/x.cs", "hanna")]
    [InlineData("GET https://x.test/connect?pid=geheim123&id=9 failed", "geheim")]
    [InlineData("bad picture data:image/png;base64,iVBORw0KGgo/AAA+BBB", "iVBOR")]
    [InlineData("Mister Hanna Secretname pressed it", "Secretname")]
    [InlineData("hanna secretname pressed it", "secretname")]
    public void What_belongs_to_a_person_is_taken_out(string text, string secret) =>
        Assert.DoesNotContain(secret, AppProblems.Clean(text, new[] { "Hanna Secretname", "X" }), StringComparison.OrdinalIgnoreCase);

    [Theory]
    [InlineData("Rule \"Deal\": Move Cards doesn't work, so it was skipped: cell 12 isn't on the board.")]
    [InlineData("TypeError: Cannot read properties of undefined (reading 'token')")]
    [InlineData("SyntaxError: Unexpected token '<', \"<!DOCTYPE \"... is not valid JSON")]
    [InlineData("API key not valid. Please pass a valid API key.")]
    [InlineData("at Room.LoadGame (https://cards.test/chunk-AB12CD34.js:12:3456)")]
    [InlineData("The formula \"count(cards(me.Hand), c => c.Rank > 3)\" is too long")]
    public void The_rest_stays_readable(string text) => Assert.Equal(text, AppProblems.Clean(text, new[] { "X" }));

    [Fact]
    public void The_place_in_a_file_stays_when_its_address_is_cut() =>
        Assert.Equal("at x (http://a.test/zone.js[left out]:14:27)", AppProblems.Clean("at x (http://a.test/zone.js?v=82:14:27)", null));

    [Fact]
    public void The_same_one_is_there_once_and_comes_back_after_done()
    {
        _bench.Problems.Add(AppProblems.Server, "Cell 12 is missing");
        _bench.Problems.Add(AppProblems.Server, "Cell 13 is missing");
        _bench.Problems.Add(AppProblems.Page, "Cell 13 is missing");
        var rows = _bench.Wrong();
        Assert.Equal(new[] { 1, 2 }, rows.Select(r => r.Times).Order());

        var server = rows.Single(r => r.Kind == AppProblems.Server);
        _bench.Stats.Change(d => d.ProblemIsDone(server.Id, true));
        Assert.Equal(1, _bench.Stats.Read(d => d.OpenProblems()));

        _bench.Clock.Goes(TimeSpan.FromHours(1));
        _bench.Problems.Add(AppProblems.Server, "Cell 12 is missing");
        server = _bench.Wrong().Single(r => r.Kind == AppProblems.Server);
        Assert.Equal((3, false, _bench.Clock.Unix), (server.Times, server.Done, server.Last));
    }

    [Fact]
    public async Task A_rule_that_was_skipped_is_told_with_its_game_and_without_names()
    {
        var room = await _bench.Playing(new("ai", null, "a"));
        room.ReportRuleProblem("Rule \"Deal\"", "Hanna Secretname has no such cell");
        room.ReportTrap("this may never end"); // (a hint for who makes the game)
        _bench.Counts.Seen(room);
        _bench.Counts.Seen(room);

        var problem = Assert.Single(_bench.Wrong());
        Assert.Equal((AppProblems.Rule, "Quick One", 1), (problem.Kind, problem.Game, problem.Times));
        Assert.Contains("Rule \"Deal\"", problem.Text);
        Assert.DoesNotContain("Secretname", _bench.Written());
    }

    [Fact]
    public async Task What_fails_beside_the_games_is_told()
    {
        var room = await _bench.Table();
        _bench.Rooms.Report("A bot's turn failed", new InvalidOperationException("Gustav Secretname sits nowhere"), room);
        Assert.StartsWith("A bot's turn failed: InvalidOperationException: [name] sits", Assert.Single(_bench.Wrong()).Text);
    }

    [Fact]
    public void An_error_in_the_log_is_told_but_not_one_about_the_numbers()
    {
        using var log = new ProblemLog(() => _bench.Problems);
        log.CreateLogger("Microsoft.AspNetCore.SignalR.Internal.DefaultHubDispatcher").LogError(new InvalidOperationException("no such seat"), "Failed to invoke hub method '{Name}'.", "PlayAs");
        log.CreateLogger("Microsoft.AspNetCore.SignalR.Internal.DefaultHubDispatcher").LogWarning("something small");
        log.CreateLogger(typeof(StatsStore).FullName!).LogError("the disk is full");
        log.CreateLogger("Kestrel").LogError(new OperationCanceledException(), "gone");

        var problem = Assert.Single(_bench.Wrong());
        Assert.Equal("InvalidOperationException: no such seat", problem.Text);
        Assert.Contains("'PlayAs'", problem.Detail);
    }

    [Fact]
    public void A_page_can_only_send_a_few_and_short_ones()
    {
        for (var i = 0; i < 50; i++) _bench.Problems.FromPage("10.0.0.1", $"Error {(char)('A' + i % 26)}{(char)('A' + i / 26)}: {new string('y', 9000)}", new string('z', 9000), "<script>");
        _bench.Problems.FromPage("10.0.0.2", " ", null, "play");
        var rows = _bench.Wrong();
        Assert.Equal(20, rows.Count);
        Assert.All(rows, r => Assert.True(r.Text.Length <= AppProblems.LongestText && r.Detail!.Length <= AppProblems.LongestDetail));
        Assert.All(rows, r => Assert.Contains("page \"?\"", r.Detail));
        Assert.DoesNotContain("10.0.0.1", _bench.Written());
    }

    [Fact]
    public void Only_so_many_different_ones_are_kept()
    {
        for (var i = 0; i < 700; i++)
        {
            _bench.Problems.Add(AppProblems.Server, "Broken " + (char)('a' + i % 26) + (char)('a' + i / 26 % 26) + (char)('a' + i / 676));
            if (i % 100 == 0) _bench.Wrong();
        }

        Assert.Equal(StatsDatabase.MostProblems, _bench.Wrong().Count);
    }
}

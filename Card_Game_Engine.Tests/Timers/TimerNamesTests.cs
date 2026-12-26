using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Names;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.60: a timer's name is a name as a variable's: one thing, renamed everywhere, offered where it can be written.</summary>
public class TimerNamesTests
{
    private static JsonObject Game() => JsonNode.Parse(TimerTests.Game)!.AsObject();

    [Fact]
    public void Each_timer_lists_what_uses_it()
    {
        var game = Game();
        game["rules"]![0]!["actions"]!.AsArray().Add(JsonNode.Parse("""{"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "game.Turn_Clock.left + me.Clock.left"}]}"""));
        var things = NameUses.Of(game);
        var turn = things.Single(t => t is { Kind: NameKinds.Timer, Name: "Turn_Clock" });
        // Go, its formula, Pause, On, More, Stop (by its name), Ask one's limit, the rule that runs at its end and its Start Timer
        Assert.Equal(9, turn.Places.Count);
        Assert.Equal("/timers/0", turn.At);
        Assert.Contains(things.Single(t => t is { Kind: NameKinds.Timer, Name: "Clock" }).Places, p => p.Pointer.StartsWith("/rules/0/", StringComparison.Ordinal));
        Assert.Single(things.Single(t => t is { Kind: NameKinds.Timer, Name: "Think" }).Places);
        // ...and the variable its length reads is used by the timer
        Assert.Contains(things.Single(t => t is { Kind: NameKinds.Variable, Name: "Rounds" }).Places, p => p.Pointer.StartsWith("/timers/1", StringComparison.Ordinal));
    }

    [Fact]
    public void Renaming_a_timer_follows_it_everywhere()
    {
        var game = Game();
        game["rules"]![0]!["actions"]!.AsArray().Add(JsonNode.Parse("""{"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "game.Turn_Clock.left + me.Clock.left"}]}"""));
        var renamed = NameChanges.Rename(game, NameKinds.Timer, "Turn_Clock", "Hour_Glass");
        Assert.Empty(renamed.Problems);
        var text = renamed.Game!.ToJsonString();
        Assert.DoesNotContain("Turn_Clock", text);
        Assert.Contains("\"game.Hour_Glass.left ", text);
        Assert.Contains(" me.Clock.left", text);
        Assert.Equal("Hour_Glass", renamed.Game["timers"]![0]!["name"]!.GetValue<string>());

        var each = NameChanges.Rename(game, NameKinds.Timer, "Clock", "Bank");
        Assert.Contains("\"game.Turn_Clock.left ", each.Game!.ToJsonString());
        Assert.Contains(" me.Bank.left", each.Game.ToJsonString());
        Assert.Equal("Turn_Clock", each.Game["timers"]![0]!["name"]!.GetValue<string>());
    }

    /// <summary>A rule for a moment of a timer uses it too, by its id or its name, and what its amount reads.</summary>
    [Fact]
    public void A_rule_for_a_moment_of_a_timer_follows_its_names()
    {
        JsonObject Moments() => JsonNode.Parse(TimeLeftTests.With(TimerTests.Game,
            """{"description": "Soon", "triggers": [{"id": 13, "parameters": [{"id": 70, "value": "1"}, {"id": 87, "value": "game.Rounds * 2 + game.Turn_Clock.left"}]}], "actions": []}""",
            """{"description": "Half", "triggers": [{"id": 13, "parameters": [{"id": 70, "value": "Turn_Clock"}, {"id": 87, "value": "50"}, {"id": 88, "value": "percent"}]}], "actions": []}"""))!.AsObject();

        var rules = Moments()["rules"]!.AsArray().Count;
        var uses = NameUses.Of(Moments());
        List<string> Places(string kind, string name) => uses.Single(t => t.Kind == kind && t.Name == name).Places.Select(p => p.Pointer)
            .Where(p => p.StartsWith($"/rules/{rules - 2}/", StringComparison.Ordinal) || p.StartsWith($"/rules/{rules - 1}/", StringComparison.Ordinal)).ToList();
        Assert.Equal(3, Places(NameKinds.Timer, "Turn_Clock").Count); // (which timer, twice, and the formula)
        Assert.Single(Places(NameKinds.Variable, "Rounds"));

        var renamed = NameChanges.Rename(Moments(), NameKinds.Timer, "Turn_Clock", "Hour_Glass");
        Assert.Empty(renamed.Problems);
        Assert.DoesNotContain("Turn_Clock", renamed.Game!.ToJsonString());
        string Setting(int rule, int setting) => renamed.Game!["rules"]![rule]!["triggers"]![0]!["parameters"]![setting]!["value"]!.GetValue<string>();
        Assert.Equal(("1", "game.Rounds * 2 + game.Hour_Glass.left", "Hour_Glass"), (Setting(rules - 2, 0), Setting(rules - 2, 1), Setting(rules - 1, 0)));
    }

    [Fact]
    public void A_copy_gets_an_id_of_its_own()
    {
        var copied = NameChanges.Duplicate(Game(), NameKinds.Timer, "Turn_Clock", "Second_Clock");
        Assert.Empty(copied.Problems);
        var timers = copied.Game!["timers"]!.AsArray();
        Assert.Equal(new[] { 1, 5, 2, 3, 4 }, timers.Select(t => t!["id"]!.GetValue<int>()));
        Assert.Equal("Second_Clock", timers[1]!["name"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("Turn", false)]      // a variable's
    [InlineData("turn clock", false)] // another timer's
    [InlineData("Sand", true)]
    public void A_timer_has_a_name_of_its_own(string name, bool free) =>
        Assert.Equal(free, OneName.Free(Game(), name, NameKinds.Timer, exceptAt: "/timers/-").Free);

    [Fact]
    public void A_variable_cant_take_a_timers_name()
    {
        var taken = OneName.Free(Game(), "Turn_Clock", NameKinds.Variable, exceptAt: "/variables/-");
        Assert.False(taken.Free);
        Assert.Contains("timer Turn_Clock", taken.TakenBy);
    }

    [Theory]
    [InlineData("game.Tur", "Turn_Clock")]
    [InlineData("game.Turn_Clock.", "left")]
    [InlineData("me.Clo", "Clock")]
    [InlineData("game.Turn.Clock.", "running")]
    public void Timers_are_offered_as_someone_types(string text, string offered) =>
        Assert.Contains(offered, NameCompletion.At(Game(), text, text.Length).Items.Select(i => i.Text));

    [Fact]
    public void Only_timers_of_the_game_come_after_game()
    {
        Assert.DoesNotContain("Clock", NameCompletion.At(Game(), "game.C", 6).Items.Select(i => i.Text));
        Assert.DoesNotContain("Turn_Clock", NameCompletion.At(Game(), "me.T", 4).Items.Select(i => i.Text));
    }

    [Fact]
    public void A_timer_is_no_missing_name()
    {
        Assert.Empty(NameGuess.Missing(Game(), "game.Turn_Clock.left + me.Clock.left", "number"));
        var missing = Assert.Single(NameGuess.Missing(Game(), "game.Turn_Clok.left > 3", "condition"));
        Assert.Contains(missing.Close, c => c.Name == "Turn_Clock");
    }

    [Fact]
    public void The_map_shows_what_a_timer_has()
    {
        var map = GameMap.Of(Game());
        var timer = map.Single(n => n.Id == "timer");
        Assert.Equal(new[] { "left", "running" }, timer.Values.Select(v => v.Word).Order());
        Assert.Equal("player", Assert.Single(timer.Ways).Word);
        Assert.Contains(timer.From, f => f is { From: "game", Word: "Turn_Clock" });
        Assert.Contains(timer.From, f => f is { From: "player", Word: "Clock" });
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.60: what the checker says about timers, time limits and votes, each in plain words.</summary>
public class TimerCheckTests
{
    private static List<GameCheck> Check(System.Action<JsonObject>? change = null)
    {
        var game = JsonNode.Parse(TimerTests.Game)!.AsObject();
        change?.Invoke(game);
        return GameChecker.Check(game.Deserialize<CreateGame>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!).ToList();
    }

    private static JsonObject Timer(JsonObject game, int i) => game["timers"]![i]!.AsObject();
    private static JsonObject Setting(JsonObject game, int rule, int step, int setting) =>
        game["rules"]![rule]!["actions"]![step]!["parameters"]!.AsArray().Select(p => p!.AsObject()).Single(p => p["id"]!.GetValue<int>() == setting);

    private static void Says(CheckSeverityEnum severity, string words, System.Action<JsonObject> change)
    {
        Assert.DoesNotContain(Check(), c => c.Message.Contains(words));
        Assert.Contains(Check(change), c => c.Severity == severity && c.Message.Contains(words));
    }

    [Fact]
    public void A_game_with_timers_that_are_used_right_has_no_errors() =>
        Assert.DoesNotContain(Check(), c => c.Severity == CheckSeverityEnum.Error);

    [Fact]
    public void A_name_that_is_no_timer_is_an_error()
    {
        Says(CheckSeverityEnum.Error, "Start Timer's \"Timer\" is 9, which is no timer of the game", g => Setting(g, 0, 0, 70)["value"] = "9");
        Says(CheckSeverityEnum.Error, "is Turn_Clok, which is no timer of the game. Timers: Turn_Clock, Clock, Break, Think. Did you mean Turn_Clock",
            g => Setting(g, 8, 0, 72)["value"] = "Turn_Clok");
        Says(CheckSeverityEnum.Error, "the timer it waits for is 9", g => g["rules"]![12]!["triggers"]![0]!["parameters"]![0]!["value"] = "9");
        Says(CheckSeverityEnum.Error, "Make it on the Timers page first", g => g["timers"] = new JsonArray());
    }

    [Fact]
    public void How_long_must_be_a_number_of_seconds()
    {
        Says(CheckSeverityEnum.Error, "it runs 0 seconds", g => { Timer(g, 0)["time"] = 0; Timer(g, 0)["hostSets"] = false; });
        Says(CheckSeverityEnum.Error, "it runs less than 0 seconds", g => Timer(g, 0)["time"] = -5);
        // No limit, until the host switches it on
        Assert.DoesNotContain(Check(g => Timer(g, 0)["time"] = 0), c => c.Severity == CheckSeverityEnum.Error);
        // The step that starts it says how long: its own time is not used (as the limit of a question it is)
        void Unused(JsonObject g) { Timer(g, 2)["time"] = 0; Timer(g, 2)["hostSets"] = false; }
        Says(CheckSeverityEnum.Error, "Timer Break: it runs 0 seconds", Unused);
        Assert.DoesNotContain(Check(g => { Unused(g); Setting(g, 9, 0, 72)["value"] = "Think"; }), c => c.Severity == CheckSeverityEnum.Error);
        Says(CheckSeverityEnum.Error, "how long it runs isn't said", g => Timer(g, 0)["time"] = "");
        Says(CheckSeverityEnum.Error, "game.Turn gives a player", g => Timer(g, 0)["time"] = "game.Turn");
        Says(CheckSeverityEnum.Error, "Nothing_Here", g => Timer(g, 0)["time"] = "game.Nothing_Here * 2");
        Says(CheckSeverityEnum.Warning, "the host can't change it", g => Timer(g, 1)["hostSets"] = true);
    }

    /// <summary>v0.61. (The builder says it beside the box: short-timers.test.mjs.)</summary>
    [Fact]
    public void What_is_too_short_is_said()
    {
        Says(CheckSeverityEnum.Warning, "Timer Break: 0.1 seconds are too short, so it runs 0.2: a tap takes", g => Timer(g, 2)["time"] = "0.1");
        Says(CheckSeverityEnum.Warning, "Start Timer, Break: 0.05 seconds are too short, so it runs 0.2", g => Setting(g, 10, 0, 20)["value"] = "0.05");
        Says(CheckSeverityEnum.Warning, "Timer Think: nobody can answer in 0.5 seconds, and it limits a question", g => Timer(g, 3)["time"] = "0.5");
        void Beat(JsonObject g) { Timer(g, 2)["time"] = "0.3"; Setting(g, 10, 0, 20)["value"] = ""; Setting(g, 9, 0, 72)["value"] = "Think"; }
        Says(CheckSeverityEnum.Tip, "Timer Break: a timer of less than a second is shown nowhere", g => { Beat(g); Timer(g, 2)["place"] = "middle"; });
        Says(CheckSeverityEnum.Warning, "Timer Break: the host isn't asked for the time", g => { Beat(g); Timer(g, 2)["hostSets"] = true; });
        foreach (var fine in new System.Action<JsonObject>[] { Beat, g => { Beat(g); Timer(g, 2)["place"] = "hidden"; }, g => { Beat(g); Timer(g, 2)["place"] = "middle"; Setting(g, 10, 0, 20)["value"] = "8"; } })
            Assert.DoesNotContain(Check(fine), c => c.Message.Contains("second") && c.Message.Contains("Break"));
        Assert.DoesNotContain(Check(g => Timer(g, 2)["time"] = "0.2"), c => c.Message.Contains("too short"));
    }

    [Fact]
    public void A_timer_needs_a_name_nothing_else_has()
    {
        Says(CheckSeverityEnum.Error, "it has no name", g => Timer(g, 0)["name"] = "");
        Says(CheckSeverityEnum.Error, "Rounds", g => { Timer(g, 0)["name"] = "Rounds"; Setting(g, 4, 0, 70)["value"] = "1"; });
        Says(CheckSeverityEnum.Error, "can't be a name", g => { Timer(g, 0)["name"] = "Turn Clock!"; Setting(g, 4, 0, 70)["value"] = "1"; });
        Says(CheckSeverityEnum.Error, "share the id 1", g => Timer(g, 2)["id"] = 1);
    }

    [Fact]
    public void Its_place_and_look_must_be_there()
    {
        Says(CheckSeverityEnum.Error, "shown at a cell, but which cell isn't said", g => Timer(g, 0)["place"] = "cell");
        Says(CheckSeverityEnum.Error, "cell 7, outside the board", g => { Timer(g, 0)["place"] = "cell"; Timer(g, 0)["cell"] = 7; });
        Says(CheckSeverityEnum.Warning, "there is no place \"roof\"", g => Timer(g, 0)["place"] = "roof");
        Says(CheckSeverityEnum.Warning, "there is no look \"frozen\" for a timer", g => Timer(g, 0)["look"] = "frozen");
        Says(CheckSeverityEnum.Warning, "no sound \"moo\"", g => Timer(g, 0)["lastSound"] = "moo");
        Says(CheckSeverityEnum.Warning, "three like #2fae62", g => Timer(g, 0)["colors"] = new JsonArray("red"));
    }

    [Fact]
    public void What_is_forgotten_around_a_timer_is_said()
    {
        Says(CheckSeverityEnum.Warning, "Timer Sand: nothing starts it", g => g["timers"]!.AsArray().Add(JsonNode.Parse("""{"id": 5, "name": "Sand", "time": 5}""")));
        Says(CheckSeverityEnum.Error, "Change Timer with \"Add time to\" needs \"Seconds\"", g => Setting(g, 3, 0, 20)["value"] = "");
        Says(CheckSeverityEnum.Warning, "starts it for nobody. Say for whom", g => Setting(g, 0, 0, 16)["value"] = "");
        Says(CheckSeverityEnum.Warning, "so it isn't shown then", g => Timer(g, 2)["place"] = "player");
        Says(CheckSeverityEnum.Tip, "it only shows the time", g =>
        {
            Setting(g, 9, 0, 72)["value"] = "";
        });
    }

    [Fact]
    public void Time_doesnt_make_a_condition_true_by_itself() =>
        Says(CheckSeverityEnum.Warning, "Let it run when Turn_Clock ends", g => g["rules"]!.AsArray().Add(JsonNode.Parse("""
            {"description": "Late", "triggers": [{"id": 1, "parameters": []}, {"id": 8, "parameters": [{"id": 13, "value": "game.Turn_Clock.left = 0"}]}], "rules": [],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]}]}
            """)));

    /// <summary>A rule for a moment the timer never comes to. (The builder says it beside the box, with the same words: time-left.test.mjs.)</summary>
    [Theory]
    [InlineData("1", "0", false, CheckSeverityEnum.Error, "with 0 seconds left its time is over, so this rule never runs. Let it run when Turn_Clock ends")]
    [InlineData("1", "-5", true, CheckSeverityEnum.Error, "with -5 percent left its time is over")]
    [InlineData("1", "100", true, CheckSeverityEnum.Error, "100 percent is all of its time, so Turn_Clock never comes down to it")]
    [InlineData("1", "150", true, CheckSeverityEnum.Error, "150 percent is more than all of its time")]
    [InlineData("3", "8", false, CheckSeverityEnum.Warning, "Break runs 8 seconds, so it never comes down to 8 and this rule never runs. Write less than 8")] // (5, once 8)
    [InlineData("4", "12.5", false, CheckSeverityEnum.Warning, "Think runs 10 seconds, so it never comes down to 12.5")]
    [InlineData("1", "game.Turn", false, CheckSeverityEnum.Error, "how much time is left is a number, and game.Turn gives a player")]
    [InlineData("1", "game.Nothing", false, CheckSeverityEnum.Error, "Nothing")]
    [InlineData("1", "", false, CheckSeverityEnum.Error, "Timer Has Time Left needs \"How much is left\"")]
    [InlineData("9", "5", false, CheckSeverityEnum.Error, "the timer it waits for is 9, which is no timer of the game")]
    [InlineData("1", "40", false, null, "")]                // it gets time added: nobody knows
    [InlineData("2", "500", false, null, "")]               // a formula says how long it runs
    [InlineData("1", "99.5", true, null, "")]
    [InlineData("2", "me.Bid + game.Rounds", false, null, "")] // me: the player it runs for
    public void A_moment_a_timer_never_comes_to_is_said(string timer, string left, bool percent, CheckSeverityEnum? severity, string words)
    {
        var said = Check(g => g["rules"]!.AsArray().Add(JsonNode.Parse($$"""
            {"description": "Moment", "triggers": [{"id": 13, "parameters": [{"id": 70, "value": "{{timer}}"}, {"id": 87, "value": "{{left}}"}, {"id": 88, "value": "{{(percent ? "percent" : "seconds")}}"}]}],
             "actions": [{"id": 10, "parameters": [{"id": 9, "value": "Hurry!"}]}]}
            """))).Where(c => c.Message.Contains("Rule 15", StringComparison.Ordinal)).ToList();
        if (severity == null) Assert.Empty(said);
        else Assert.Contains(said, c => c.Severity == severity && c.Message.Contains(words));
    }

    [Fact]
    public void Who_me_is_at_a_moment_is_checked_as_at_the_end()
    {
        void Moment(JsonObject g, string text, string left = "5") => g["rules"]!.AsArray().Add(JsonNode.Parse($$"""
            {"description": "Moment", "triggers": [{"id": 13, "parameters": [{"id": 70, "value": "3"}, {"id": 87, "value": "{{left}}"}]}],
             "actions": [{"id": 10, "parameters": [{"id": 9, "value": "{{text}}"}]}]}
            """));
        const string said = "it reads \"me\", the player Break runs for, but Rule 11 (Break) starts it for nobody";
        Says(CheckSeverityEnum.Warning, said, g => Moment(g, "Hurry, {me}!"));
        Says(CheckSeverityEnum.Warning, said, g => Moment(g, "Hurry!", "me.Bid"));
        Assert.DoesNotContain(Check(g => Moment(g, "Hurry!")), c => c.Message.Contains("starts it for nobody"));
        // ...and an inner rule never starts by a timer
        Says(CheckSeverityEnum.Error, "Timer Has Time Left can't start an inner rule", g => g["rules"]![0]!["actions"]!.AsArray().Add(JsonNode.Parse("""
            {"rule": {"triggers": [{"id": 13, "parameters": [{"id": 70, "value": "3"}, {"id": 87, "value": "3"}]}], "actions": [{"id": 10, "parameters": [{"id": 9, "value": "Hurry!"}]}]}}
            """)));
    }

    [Fact]
    public void A_question_without_a_limit_holds_the_clock_up() =>
        Says(CheckSeverityEnum.Tip, "the question has no time limit", g => Setting(g, 8, 0, 72)["value"] = "");

    [Fact]
    public void A_tie_of_its_own_needs_a_variable_that_holds_it()
    {
        void Vote(JsonObject g, string type, string more = "")
        {
            g["variables"]!.AsArray().Add(JsonNode.Parse($$"""{"id": 77, "name": "Agreed", {{type}}, "scope": 0}"""));
            g["rules"]![0]!["actions"]!.AsArray().Add(JsonNode.Parse($$"""{"id": 32, "parameters": [{"id": 27, "value": "New round?"}, {"id": 12, "value": "77"}, {"id": 78, "value": "tie"}{{more}}]}"""));
        }

        const string choice = "\"type\": 2, \"options\": [{\"id\": 1, \"name\": \"Passed\"}, {\"id\": 2, \"name\": \"Declined\"}";
        Says(CheckSeverityEnum.Error, "but Agreed is Yes/No and can't hold it", g => Vote(g, "\"type\": 1"));
        Says(CheckSeverityEnum.Error, "but Agreed has no choice Tie", g => Vote(g, choice + "]"));
        Assert.DoesNotContain(Check(g => Vote(g, choice + ", {\"id\": 3, \"name\": \"Tie\"}]")), c => c.Message.Contains("Call a Vote"));
        Says(CheckSeverityEnum.Tip, "there is no tie", g => Vote(g, choice + ", {\"id\": 3, \"name\": \"Tie\"}]", ", {\"id\": 73, \"value\": \"all\"}"));
    }

    [Fact]
    public void A_vote_needs_a_place_for_its_result() =>
        Says(CheckSeverityEnum.Error, "Call a Vote's result", g => g["rules"]![0]!["actions"]!.AsArray().Add(JsonNode.Parse("""
            {"id": 32, "parameters": [{"id": 27, "value": "New round?"}, {"id": 12, "value": "2"}]}
            """)));
}

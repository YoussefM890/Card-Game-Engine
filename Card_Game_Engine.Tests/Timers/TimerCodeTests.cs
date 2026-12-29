using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Models.CreateGame.Classes;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.60: timers and votes in the code form, both ways.</summary>
public class TimerCodeTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static JsonObject War() =>
        (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(Simulation.LibraryGamesTests.Folder(), "war.json")))!;

    private static JsonObject Changed(JsonObject game, string code)
    {
        var result = CodeChanges.Apply(game, code);
        Assert.True(result.Ok, string.Join("\n", result.Problems.Select(p => $"{p.Line}: {p.Message}")));
        return result.File!;
    }

    private static string Refused(string code) => string.Join("\n", CodeChanges.Apply(War(), code).Problems.Select(p => p.Message));

    private static CreateGame Game(JsonObject file) => file.Deserialize<CreateGame>(Web)!;

    private const string Clocks = """
        game.Turn_Clock = Timer(30, look=hourglass, colors="#2fae62", last=10, last_sound="bell")
        player.Time_Bank = Timer(120 if me == Player_1 else 60, shown_as="Time", host_sets=False)
        game.Cup = Timer(10, cell=P1_Deck)
        game.Go_On = YesNo(No)

        @when(timer_ends(game.Turn_Clock))
        def too_slow():
            start_timer(game.Turn_Clock, player=me, seconds=15)
            change_timer(player.Time_Bank, add, player=me, seconds=5)
            ask(game.Go_On, player=me, timer=game.Cup)
            vote(game.Go_On, "Stop here?", passes=every_vote, timer=game.Cup)
            if game.Turn_Clock.left < 5 and me.Time_Bank.running:
                change_timer(game.Cup, stop)
        """;

    [Fact]
    public void Timers_are_made_on_their_owner_and_named_by_the_steps_that_use_them()
    {
        var game = Game(Changed(War(), Clocks));

        var (turn, bank, cup) = (game.Timers![0], game.Timers[1], game.Timers[2]);
        Assert.Equal(("Turn_Clock", "30", false, "hourglass", 10.0, "bell"), (turn.Name, turn.Time, turn.Each, turn.Look, turn.Last, turn.LastSound));
        Assert.Equal(new[] { "#2fae62", "#2fae62", "#2fae62" }, turn.Colors);
        Assert.Equal(("Time_Bank", true, "Time", false), (bank.Name, bank.Each, bank.ShownAs, bank.HostSets));
        Assert.Contains("120", bank.Time);
        Assert.Contains("me", bank.Time);
        Assert.Equal("cell", cup.Place);
        Assert.NotNull(cup.Cell);

        var rule = game.Rules.Single(r => r.Name == "too_slow" || r.Triggers.Any(t => t.Id == (int)TriggerEnum.TimerEnds));
        Assert.Equal(turn.Id.ToString(), rule.Triggers[0].Parameters!.Single().Value);
        string? Given(int step, ActionParameterEnum setting) => rule.Steps.ElementAt(step).Parameters!.FirstOrDefault(p => p.Id == (int)setting)?.Value;
        Assert.Equal(turn.Id.ToString(), Given(0, ActionParameterEnum.Timer));
        Assert.Equal(("add", bank.Id.ToString(), "5"), (Given(1, ActionParameterEnum.TimerChange), Given(1, ActionParameterEnum.Timer), Given(1, ActionParameterEnum.Seconds)));
        Assert.Equal(cup.Id.ToString(), Given(2, ActionParameterEnum.TimeLimit));
        Assert.Equal(cup.Id.ToString(), Given(3, ActionParameterEnum.TimeLimit));
    }

    /// <summary>v0.61: tenths of a second, there and back.</summary>
    [Fact]
    public void A_short_timer_is_written_as_it_is()
    {
        const string code = """
            game.Step = Timer(0.3)

            @when(timer_ends(game.Step))
            def next_step():
                start_timer(game.Step, seconds=0.25)
            """;
        var file = Changed(War(), code);
        var game = Game(file);
        Assert.Equal("0.3", game.Timers!.Single().Time);
        Assert.Contains(game.Rules.SelectMany(r => r.Steps).SelectMany(s => s.Parameters ?? new()), p => p is { Id: (int)ActionParameterEnum.Seconds, Value: "0.25" });
        var written = CodeWriter.Write(file);
        Assert.Contains("game.Step = Timer(0.3)", written);
        Assert.Contains("seconds=0.25", written);
    }

    [Fact]
    public void A_rule_starts_when_a_timer_has_so_much_time_left()
    {
        const string moments = """
            game.Turn_Clock = Timer(30)
            player.Time_Bank = Timer(120)

            @when(time_left(game.Turn_Clock, 10))
            def hurry():
                play_sound("tick")
                show_message(f"Hurry, {me.name}!")

            @when(time_left(player.Time_Bank, 50, unit=percent), time_left(game.Turn_Clock, me.Time_Bank.left / 2))
            def half():
                show_message("Half of it is gone")
            """;
        var file = Changed(War(), moments);
        var game = Game(file);
        var starts = game.Rules.SelectMany(r => r.Triggers).Where(t => t.Id == (int)TriggerEnum.TimeLeft)
            .Select(t => string.Join(" ", t.Parameters!.OrderBy(p => p.Id).Select(p => p.Value))).ToList();
        Assert.Equal(new[] { "1 10", "2 50 percent", "1 me.Time_Bank.left / 2" }, starts);

        var code = CodeWriter.Write(file);
        Assert.Contains("@when(time_left(game.Turn_Clock, 10))", code);
        Assert.Contains("time_left(player.Time_Bank, 50, unit=percent)", code);
        Assert.Contains("time_left(game.Turn_Clock, me.Time_Bank.left / 2)", code);
        var back = CodeReader.Read(code);
        Assert.True(back.Ok, string.Join("\n", back.Problems.Select(p => $"{p.Line}: {p.Message}")));
        Assert.Equal(code, CodeWriter.Write(back.Game));

        Assert.Contains("seconds, percent", Refused("game.Clock = Timer(30)\n@when(time_left(game.Clock, 10, unit=minutes))\ndef soon():\n    pause()"));
        Assert.Contains("is no timer of the game: game.Clock", Refused("game.Clock = Timer(30)\n@when(time_left(game.Clok, 10))\ndef soon():\n    pause()"));
    }

    /// <summary>A vote's settings, and the steps for each result, as the builder's button adds them.</summary>
    [Fact]
    public void A_vote_says_who_sees_it_and_what_a_tie_is()
    {
        const string votes = """
            game.Result = Choice("Open", "Passed", "Declined", "Tie")

            @when(game_starts)
            def votes():
                vote(game.Result, "Stop here?", tie=tie, show_votes=after)
                if game.Result == Passed:
                    end_game()
                elif game.Result == Declined:
                    show_message("On we go")
                elif game.Result == Tie:
                    show_message("Nobody wins this one")
                vote(game.Result, "Once more?", tie=passed, show_votes=live)
            """;
        var file = Changed(War(), votes);
        var steps = Game(file).Rules.Single(r => r.Steps.Any(s => s.Id == (int)ActionEnum.CallVote)).Steps.Where(s => s.Id == (int)ActionEnum.CallVote).ToList();
        string? Given(int step, ActionParameterEnum setting) => steps[step].Parameters!.FirstOrDefault(p => p.Id == (int)setting)?.Value;
        Assert.Equal(("tie", "after", "passed", "live"), (Given(0, ActionParameterEnum.Tie), Given(0, ActionParameterEnum.ShowVotes),
            Given(1, ActionParameterEnum.Tie), Given(1, ActionParameterEnum.ShowVotes)));
        var code = CodeWriter.Write(file);
        Assert.Contains("tie=tie, show_votes=after)", code);
        Assert.Contains("elif game.Result == \"Tie\":", code);
        Assert.Contains("tie=passed, show_votes=live)", code);
    }

    /// <summary>Own choices and players: what is left out is a text, me, a formula, or a list of them.</summary>
    [Fact]
    public void A_vote_on_own_choices_or_a_player_is_written_and_read()
    {
        const string votes = """
            game.Plan = Choice("Open", "Attack", "Hide", "Tie", start="Open")
            game.Thief = Player()
            player.Out = YesNo(No)

            @when(game_starts)
            def votes():
                vote(game.Plan, "What do we do?", on=choices, leave_out="Open")
                if game.Plan == "Tie":
                    show_message("Nobody wins this one")
                vote(game.Thief, "Who is the thief?", leave_out=[me, game.players.where(lambda p: p.Out)], show_votes=after)
                if game.Thief == "":
                    show_message("Nobody is the thief")
                vote(game.Thief, "Who else?", on=player, leave_out=[Player_1, me])
                vote(game.Plan, "And now?", leave_out=["Open", "Attack"], on=yes_no)
            """;
        var file = Changed(War(), votes);
        var steps = Game(file).Rules.Single(r => r.Steps.Any(s => s.Id == (int)ActionEnum.CallVote)).Steps.Where(s => s.Id == (int)ActionEnum.CallVote).ToList();
        string? Given(int step, ActionParameterEnum setting) => steps[step].Parameters!.FirstOrDefault(p => p.Id == (int)setting)?.Value;
        Assert.Equal(("choices", "Open"), (Given(0, ActionParameterEnum.VoteOn), Given(0, ActionParameterEnum.LeaveOut)));
        Assert.Equal((null, "me, game.players.where(p => p.Out)"), (Given(1, ActionParameterEnum.VoteOn), Given(1, ActionParameterEnum.LeaveOut)));
        Assert.Equal("player", Given(2, ActionParameterEnum.VoteOn));
        Assert.Equal(("yesno", "Open, Attack"), (Given(3, ActionParameterEnum.VoteOn), Given(3, ActionParameterEnum.LeaveOut)));
        var code = CodeWriter.Write(file);
        foreach (var line in votes.Split('\n').Where(l => l.Contains("vote(") || l.Contains("if ")))
            Assert.Contains(line.Trim(), code);
        Assert.DoesNotContain("formula(", code);
    }

    [Fact]
    public void They_are_written_back_as_they_were_and_read_the_same()
    {
        var file = Changed(War(), Clocks);
        var code = CodeWriter.Write(file);
        Assert.Contains("game.Turn_Clock = Timer(30, look=hourglass, colors=\"#2fae62\", last=10, last_sound=\"bell\")", code);
        Assert.Contains("player.Time_Bank = Timer((120 if me == Player_1 else 60), shown_as=\"Time\", host_sets=False)", code);
        Assert.Contains("game.Cup = Timer(10, cell=P1_Deck)", code);
        Assert.Contains("@when(timer_ends(game.Turn_Clock))", code);
        Assert.Contains("start_timer(game.Turn_Clock, player=me, seconds=15)", code);
        Assert.Contains("change_timer(player.Time_Bank, add, player=me, seconds=5)", code);
        Assert.Contains("if game.Turn_Clock.left < 5 and me.Time_Bank.running:", code);
        Assert.Contains("timer=game.Cup", code);
        Assert.DoesNotContain("formula(", code);

        var back = CodeReader.Read(code);
        Assert.True(back.Ok, string.Join("\n", back.Problems.Select(p => $"{p.Line}: {p.Message}")));
        Assert.Equal(JsonSerializer.Serialize(Game(file).Timers, Web), JsonSerializer.Serialize(Game(back.Game).Timers, Web));
        Assert.Equal(code, CodeWriter.Write(back.Game));
    }

    [Fact]
    public void An_answer_changes_one_timer_and_renames_another()
    {
        var file = Changed(War(), Clocks);
        var changed = Game(Changed(file, "game.Cup = Timer(20, place=middle)\nrename(game.Turn_Clock, Hurry)"));
        Assert.Equal(new[] { "1 Hurry 30", "3 Cup 20" }, changed.Timers!.Where(t => !t.Each).Select(t => $"{t.Id} {t.Name} {t.Time}"));
        Assert.Contains("game.Hurry.left", JsonSerializer.Serialize(changed, Web));

        var gone = CodeChanges.Apply(file, "remove(game.Turn_Clock)");
        Assert.Contains("Turn_Clock", string.Join("\n", gone.Problems.Select(p => p.Message))); // rules still name it
    }

    /// <summary>The example of a guide's section: the text of its first block of code.</summary>
    private static string Example(string guide, string section, string language)
    {
        var text = File.ReadAllText(Path.Combine(Simulation.LibraryGamesTests.Folder(), "..", guide)).Replace("\r\n", "\n");
        text = text[text.IndexOf(section, StringComparison.Ordinal)..];
        text = text[(text.IndexOf("```" + language, StringComparison.Ordinal) + 3 + language.Length)..];
        return text[..text.IndexOf("```", StringComparison.Ordinal)];
    }

    /// <summary>What the checker says of the timers in a game (War has no timers of its own).</summary>
    private static List<string> SaidOfTime(CreateGame game) => Engine.Checks.GameChecker.Check(game)
        .Where(c => c.Severity != Engine.Checks.CheckSeverityEnum.Tip).Select(c => c.Message)
        .Where(m => m.Contains("Clock") || m.Contains("Bank") || m.Contains("timer", StringComparison.OrdinalIgnoreCase)).ToList();

    [Fact]
    public void The_guides_examples_are_games_that_work()
    {
        var code = Game(Changed(War(), "game.Turn = Player(Player_1)\n" + Example("Ai Guide Code.md", "## 2.17 ", "python")));
        Assert.Equal(new[] { "Turn_Clock", "Time_Bank" }, code.Timers!.Select(t => t.Name));
        Assert.Contains(code.Rules, r => r.Triggers.Any(t => t.Id == (int)TriggerEnum.TimerEnds));
        Assert.Contains(code.Rules, r => r.Triggers.Any(t => t.Id == (int)TriggerEnum.TimeLeft));
        Assert.Equal(new[] { "Timer Time_Bank: nothing starts it." }, SaidOfTime(code).Select(m => m[..35])); // (the chess clock's steps are told below it)

        var file = War();
        var turn = file["variables"]!.AsArray().Select(v => (int)v!["id"]!).Max() + 1;
        file["variables"]!.AsArray().Add(new JsonObject { ["id"] = turn, ["name"] = "Turn", ["type"] = 3, ["scope"] = 0, ["initialValue"] = "-1" });
        var example = (JsonObject)JsonNode.Parse("{" + Example("Ai Guide.md", "## 2.15 ", "json").Replace("\"19\": \"1\"", $"\"19\": \"{turn}\"").Replace("\"12\": \"1\"", $"\"12\": \"{turn}\"") + "}")!;
        file["timers"] = example["timers"]!.DeepClone();
        foreach (var rule in example["rules"]!.AsArray())
        {
            foreach (var part in rule!["triggers"]!.AsArray().Concat(rule["actions"]!.AsArray())) // (the short form, as Import takes it)
                if (part!["parameters"] is JsonObject by)
                    part["parameters"] = new JsonArray(by.Select(p => (JsonNode)new JsonObject { ["id"] = int.Parse(p.Key), ["value"] = p.Value!.DeepClone() }).ToArray());
                else part["parameters"] = new JsonArray();
            file["rules"]!.AsArray().Add(rule.DeepClone());
        }

        var json = Game(file);
        Assert.Equal(new[] { "Timer Time_Bank: nothing starts it." }, SaidOfTime(json).Select(m => m[..35]));
        Assert.Equal(JsonSerializer.Serialize(code.Timers, Web), JsonSerializer.Serialize(json.Timers, Web)); // both guides show the same game
        Assert.Contains(json.Rules, r => r.Triggers.Any(t => t.Id == (int)TriggerEnum.TimeLeft));
    }

    [Fact]
    public void A_wrong_line_says_what_to_write()
    {
        Assert.Contains("one each player has (player.Time_Bank = Timer(300))", Refused("team.Clock = Timer(30)"));
        Assert.Contains("say how many seconds", Refused("game.Clock = Timer(look=ring)"));
        Assert.Contains("turn_bar, middle, cell, player, hidden", Refused("game.Clock = Timer(30, place=corner)"));
        Assert.Contains("hourglass", Refused("game.Clock = Timer(30, look=rocket)"));
        Assert.Contains("made twice", Refused("game.Clock = Timer(30)\ngame.Clock = Timer(40)"));
        Assert.Contains("game.Clock is a timer", "game." + Refused("game.Clock = Timer(30)\n@when(game_starts)\ndef go():\n    game.Clock = 20"));
        Assert.Contains("start_timer(player.Bank, player=me)", Refused("player.Bank = Timer(30)\n@when(game_starts)\ndef go():\n    start_timer(me.Bank)"));
        Assert.Contains("is no timer of the game: game.Clock", Refused("game.Clock = Timer(30)\n@when(game_starts)\ndef go():\n    start_timer(game.Clok)"));
        Assert.Contains("make one at the top (game.Clock = Timer(30))", Refused("@when(game_starts)\ndef go():\n    start_timer(game.Clock)"));
    }
}

using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Engine.Variants;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Bots;

/// <summary>v0.58: several lines of what counts: practice finds how much each line counts, and says when it can't tell.</summary>
public class WhatCountsTests
{
    private const string Better = "game.players.where(p => p.Gold - p.Mud >= game.players.max(q => q.Gold - q.Mud))";

    /// <summary>Both press at any time; after 20 presses the one with the most Gold less Mud wins. Dust does nothing.</summary>
    private static string Dig(string? goal, string settings = $$""", {"id": 45, "value": "{{Better}}"}""", string more = "") => $$"""
        {
          "name": "Dig", "width": 1, "height": 1, "startingPosition": 0, "modules": ["variables"]{{(goal == null ? "" : $", \"botGoal\": {goal}")}}{{more}},
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "startingDeck": [{"value": 1, "suit": 1}],
          "variables": [{{Variable(1, "Gold")}}, {{Variable(2, "Mud")}}, {{Variable(3, "Dust")}}, {{Variable(4, "Presses", 0)}}],
          "manualTriggers": [{"id": -1, "name": "Gold", "visibleTo": [-1, -2]}, {"id": -2, "name": "Mud", "visibleTo": [-1, -2]}, {"id": -3, "name": "Dust", "visibleTo": [-1, -2]}],
          "rules": [{{Press(1, "Gold")}}, {{Press(2, "Mud")}}, {{Press(3, "Dust")}},
            {"description": "Over", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "game.Presses >= 20"}, {"id": 11, "value": "1"}]}], "rules": [],
             "actions": [{"id": 12, "parameters": [{"id": 9, "value": "Over"}{{settings}}]}]}]
        }
        """;

    private static string Variable(int id, string name, int scope = 1) =>
        $$"""{"id": {{id}}, "name": "{{name}}", "type": 0, "scope": {{scope}}, "initialValue": "0"}""";

    private static string Press(int variable, string name) => $$"""
        {"description": "{{name}}", "triggers": [{"id": {{-variable}}, "parameters": []}], "rules": [],
         "actions": [{"id": 7, "parameters": [{"id": 12, "value": "{{variable}}"}, {"id": 9, "value": "1"}, {"id": 10, "value": "me"}]},
                     {"id": 7, "parameters": [{"id": 12, "value": "4"}, {"id": 9, "value": "1"}]}]}
        """;

    private const string Lines = """["me.Gold", "me.Mud", "me.Dust"]""";

    private static global::CreateGame Game(string json) =>
        JsonSerializer.Deserialize<global::CreateGame>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    private static Judge Practised(string json)
    {
        var room = PracticeTable.Of(Game(json));
        return Judge.Practise(room, room.Opening, room.BotGoal, TimeSpan.FromMinutes(2), new Random(1), default);
    }

    [Fact]
    public void Practice_finds_what_helps_what_harms_and_what_makes_no_difference()
    {
        var judge = Practised(Dig(Lines));
        Assert.Equal(new[] { "more", "less", "none" }, judge.Findings!.Lines.Select(l => l.Effect));
        Assert.Null(judge.Findings.Problem);
        Assert.Equal(150, judge.Findings.Games);
        Assert.Contains("More is better, counts a lot", judge.Findings.Lines[0].Says);
        Assert.Equal("Makes almost no difference", judge.Findings.Lines[2].Says);
        Assert.True(judge.ByWhatCounts);

        // What it shows is what bots go by: here all act at once, and Medium presses Gold every time
        Assert.True(judge.NoTurns);
        var room = PracticeTable.Of(Game(Dig(Lines)));
        Assert.All(Enumerable.Range(0, 5), i => Assert.Equal(-1, BotLevels.Medium.For(judge).InSimulate
            .Choose(room, GameState.Capture(room), -1, judge, 1, new Random(i), default).Choice!.Intention!.ButtonId));
    }

    [Fact]
    public async Task The_builders_button_finds_what_a_room_finds()
    {
        var found = await BotThinking.Practise(Game(Dig(Lines)), default);
        var room = new TestGame(Dig(Lines)).Room;
        foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id));
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        var judge = Judge.Practise(room, room.Opening, room.BotGoal, TimeSpan.FromMinutes(2), new Random(1), default);
        Assert.Equal(judge.Findings!.Lines, found!.Lines);
        Assert.Equal((judge.Findings.Games, judge.Findings.Problem), (found.Games, found.Problem));
        // (and a room opened now starts with that very practice)
        Assert.Same(found, (await BotThinking.JudgeOf(room, GameState.Capture(room))).Findings);

        Assert.Null(await BotThinking.Practise(Game(Dig("\"me.Gold\"")), default));
        using var stopped = new CancellationTokenSource();
        stopped.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => BotThinking.Practise(Game(Dig(Lines)), stopped.Token));
    }

    [Theory]
    [InlineData("", "None of the 150 practice games said who won")]
    [InlineData(""", {"id": 47, "value": "nobody"}""", "Nobody won any of the 150 practice games")]
    [InlineData(""", {"id": 45, "value": "game.players"}""", "Everyone won all 150 practice games")]
    [InlineData(""", {"id": 47, "value": "draw"}""", "ended in a draw")]
    public void It_says_why_it_can_not_tell(string settings, string why)
    {
        var judge = Practised(Dig(Lines, settings));
        Assert.Contains(why, judge.Findings!.Problem);
        Assert.False(judge.Knows);
        Assert.False(judge.ByWhatCounts);
        Assert.All(judge.Findings.Lines, l => Assert.Equal(("unclear", 0.0), (l.Effect, l.Share)));
    }

    [Fact]
    public void Lines_that_say_nothing_about_winning_are_told_as_that_and_games_that_never_end_too()
    {
        Assert.Contains("nothing in these lines", Practised(Dig("""["me.Dust", "game.Presses"]""")).Findings!.Problem);
        Assert.Contains("Only 0 of", Practised(Dig(Lines).Replace(">= 20", ">= 9000000")).Findings!.Problem);
    }

    [Fact]
    public void A_line_that_does_not_work_is_left_out_and_the_others_still_count()
    {
        var found = Practised(Dig("""["me.Gold", "me.Nothing", "me.Mud"]""")).Findings!;
        Assert.Equal(new[] { "more", "broken", "less" }, found.Lines.Select(l => l.Effect));
        var game = Game(Dig("""["me.Gold", "me.Nothing", "me.Gold"]"""));
        var problems = GameChecker.WhatCountsProblems(game);
        Assert.Null(problems[0]);
        Assert.Contains("Nothing", problems[1]);
        var checks = GameChecker.Check(game).Where(c => c.Message.Contains("What counts")).ToList();
        Assert.Contains(checks, c => c.Severity == CheckSeverityEnum.Error && c.Message.StartsWith("What counts for bots, line 2: "));
        Assert.Contains(checks, c => c.Message.Contains("is there 2 times"));
        Assert.Contains(GameChecker.Check(Game(Dig(Lines, ""))), c => c.Message.Contains("several lines are weighed by who won"));
    }

    /// <summary>No line says it: the cards in hand still count (few are good in Crazy Eights). A line that says it isn't told twice.</summary>
    [Fact]
    public void The_cards_in_hand_always_count_beside_the_lines()
    {
        // (with time enough, also on a computer that is busy with other tests)
        WhatCountsFindings Of(params string[] lines)
        {
            var room = BotGames.Start("crazy-eights", 1);
            return Judge.Practise(room, room.Opening, lines, TimeSpan.FromMinutes(2), new Random(1), default).Findings!;
        }

        var without = Of("me.Drew", "abs(4 - game.Current_Suit)");
        Assert.Null(without.Problem);
        Assert.Equal(2, without.Lines.Count);
        Assert.Equal(("less", 1.0), (without.Hand!.Effect, without.Hand.Share));

        var with = Of("me.Drew", "cards(if(me = Seat 1, 43, if(me = Seat 2, 7, if(me = Seat 3, 1, 13))))");
        Assert.Null(with.Hand);
        Assert.Equal("less", with.Lines[1].Effect);
    }

    [Fact]
    public void One_line_is_a_text_and_several_are_a_list_in_the_file_and_in_code()
    {
        Assert.Equal(new[] { "me.Gold" }, Game(Dig("\"me.Gold\"")).BotGoal);
        Assert.Equal(new[] { "me.Gold", "me.Mud" }, Game(Dig("""["me.Gold", " ", "me.Mud"]""")).BotGoal);
        Assert.Null(Game(Dig("\" \"")).BotGoal);
        Assert.Null(Game(Dig("[]")).BotGoal);
        Assert.Contains("\"BotGoal\":\"me.Gold\"", JsonSerializer.Serialize(Game(Dig("""["me.Gold"]"""))));

        var code = CodeWriter.Write(Dig(Lines));
        Assert.Contains("bot_goal=[\"me.Gold\", \"me.Mud\", \"me.Dust\"]", code);
        Assert.Equal(3, Game(CodeReader.Read(code).Game!.ToJsonString()).BotGoal!.Count);
        var one = CodeReader.Read(code.Replace("[\"me.Gold\", \"me.Mud\", \"me.Dust\"]", "[\"me.Gold\"]")).Game!;
        Assert.Equal("me.Gold", (string?)one["botGoal"]);
    }

    /// <summary>A line is Python in quotes, as formulas are everywhere in code; the builder's own words are read too.</summary>
    [Theory]
    [InlineData("count(game.players.where(lambda p: p.Gold > me.Gold))", "count(game.players.where(p => p.Gold > me.Gold))")]
    [InlineData("count(game.players.where(p => p.Gold <> 2))", "count(game.players.where(p => p.Gold <> 2))")]
    [InlineData("me.Gold if me == North else 0 - me.Mud", "if(me = North, me.Gold, 0 - me.Mud)")]
    [InlineData("if(me = North, 1, 2)", "if(me = North, 1, 2)")]
    [InlineData("cards(Pile)", "cards(0)")]
    [InlineData("me.Gold  -  me.Mud", "me.Gold  -  me.Mud")]
    public void A_line_in_code_is_read_as_python_in_quotes(string written, string formula)
    {
        var code = CodeWriter.Write(Dig(Lines)).Replace("\"me.Mud\"", $"\"{written}\"");
        var cell = System.Text.RegularExpressions.Regex.Match(code, @"(\w+) = Cell\(").Groups[1].Value;
        code = System.Text.RegularExpressions.Regex.Replace(code, $@"\b{cell}\b", "Pile");
        Assert.Contains(written, code);
        var read = CodeReader.Read(code);
        Assert.True(read.Ok, string.Join("\n", read.Problems));
        Assert.Equal(new[] { "me.Gold", formula, "me.Dust" }, Game(read.Game!.ToJsonString()).BotGoal);
        // the same without the quotes, and alone
        if (written.Contains("lambda"))
            Assert.Equal(new[] { formula }, Game(CodeReader.Read(code.Replace($"[\"me.Gold\", \"{written}\", \"me.Dust\"]", written)).Game!.ToJsonString()).BotGoal);
    }

    [Fact]
    public void A_line_is_written_as_python_and_reads_back_the_same()
    {
        var lines = new[] { "count(game.players.where(p => p.Gold <> me.Gold))", "if(me = North, 1, 2)", "cards(0) + abs(4 - me.Mud)" };
        var code = CodeWriter.Write(Dig(JsonSerializer.Serialize(lines)));
        Assert.Contains("lambda p: p.Gold != me.Gold", code);
        Assert.DoesNotContain("=>", code.Split('\n').First(l => l.StartsWith("game(")));
        Assert.Equal(lines, Game(CodeReader.Read(code).Game!.ToJsonString()).BotGoal!.Select(l => l.Replace("\"", "")));

        // not a formula at all: kept as it is, for the checker to say
        var odd = CodeWriter.Write(Dig("""["me.Gold", "me.Gold +", "me.Dust"]"""));
        Assert.Contains("formula(\"me.Gold +\")", odd);
        Assert.Equal("me.Gold +", Game(CodeReader.Read(odd).Game!.ToJsonString()).BotGoal![1]);
        // typed in code by hand: the line says what is wrong
        Assert.NotEmpty(CodeReader.Read(odd.Replace("formula(\"me.Gold +\")", "\"me.Gold +\"")).Problems);
    }

    [Fact]
    public void A_new_name_reaches_every_line_and_a_variant_may_have_its_own_lines()
    {
        var renamed = NameChanges.Rename(JsonNode.Parse(Dig(Lines))!.AsObject(), NameKinds.Variable, "Mud", "Dirt");
        Assert.Empty(renamed.Problems);
        Assert.Equal(new[] { "me.Gold", "me.Dirt", "me.Dust" }, Game(renamed.Game!.ToJsonString()).BotGoal);

        var file = Dig(Lines, more: """, "variants": [{"id": "short", "name": "Short", "changes": {"botGoal": "me.Gold"}}, {"id": "long", "name": "Long", "changes": {"botGoal": ["me.Mud", "me.Dust"]}}]""");
        Assert.Equal(new[] { "me.Gold" }, VariantGames.Of(Game(file), "short").Game!.BotGoal);
        Assert.Equal(new[] { "me.Mud", "me.Dust" }, VariantGames.Of(Game(file), "long").Game!.BotGoal);
    }
}

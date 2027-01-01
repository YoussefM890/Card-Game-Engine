using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Code;

namespace Card_Game_Engine.Tests.Code;

/// <summary>v0.54: code read back into the game. Every game comes through game -> code -> game unchanged.</summary>
public class CodeReaderTests
{
    public static IEnumerable<object[]> GameFiles() => CodeGames.All().Select(f => new object[] { f });

    [Theory]
    [MemberData(nameof(GameFiles))]
    public void Every_game_comes_back_from_its_code(string file)
    {
        var json = File.ReadAllText(CodeGames.PathOf(file));
        var code = CodeWriter.Write(json);
        var read = CodeReader.Read(code);
        if (Environment.GetEnvironmentVariable("CGE_CODE_OUT") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            var name = Path.Combine(folder, CodeGames.FlatName(file));
            File.WriteAllText(name + ".py", code);
            File.WriteAllText(name + ".back.py", read.Ok ? CodeWriter.Write(read.Game) : string.Join("\n", read.Problems));
            File.WriteAllText(name + ".back.json", Canonical(read.Game.ToJsonString()));
            File.WriteAllText(name + ".json", Canonical(json));
        }

        Assert.True(read.Ok, string.Join("\n", read.Problems));
        Assert.Equal(code, CodeWriter.Write(read.Game));
        var before = Checks(json);
        var after = Checks(read.Game.ToJsonString());
        var lost = Without(before, after);
        var added = Without(after, before);
        Assert.True(lost.Count + added.Count == 0, $"LOST:\n{string.Join("\n", lost)}\nADDED:\n{string.Join("\n", added)}");
    }

    private static string Canonical(string json)
    {
        var web = new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true };
        try
        {
            return JsonSerializer.Serialize(JsonSerializer.Deserialize<CreateGame>(json, web), web);
        }
        catch (JsonException e)
        {
            return e.Message;
        }
    }

    private static List<string> Without(List<string> these, List<string> those)
    {
        var left = those.ToList();
        return these.Where(x => !left.Remove(x)).ToList();
    }

    private static List<string> Checks(string json)
    {
        var game = JsonSerializer.Deserialize<CreateGame>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        // Spaces inside a formula are no matter (code writes "3 - 5" for "3-5"); a setting at its default is left out of
        // code by design, so the tip that counts those can only shrink
        return GameChecker.Check(game).Select(c => $"{c.Severity}: {c.Message}")
            .Where(m => !m.Contains("are set to their default value", StringComparison.Ordinal))
            .Select(m => System.Text.RegularExpressions.Regex.Replace(m, @"\s+", ""))
            .OrderBy(m => m, StringComparer.Ordinal).ToList();
    }

    // ---------------------------------------------------------------- refusals: each names its line and what to write instead

    private static string War => File.ReadAllText(Path.Combine(CodeGames.Source(), "war.golden.py")).Replace("\r\n", "\n");

    /// <summary>War with more code at its end; the line marked "# <-" is where the problem must be told.</summary>
    private static (CodeReadResult Read, int Line) WarWith(string more)
    {
        var code = War.TrimEnd('\n') + "\n\n" + more.Replace("\r\n", "\n") + "\n";
        var line = code.Split('\n').Select((text, i) => (text, i)).First(x => x.text.Contains("# <-")).i + 1;
        return (CodeReader.Read(code), line);
    }

    [Theory]
    [InlineData("@when(game_starts)\ndef again():\n    while True:  # <-\n        shuffle(P1_Deck)", "while is not part of a game")]
    [InlineData("@when(game_starts)\ndef again():\n    for c in cards(P1_Deck):  # <-\n        shuffle(P1_Deck)", "for goes over a table's rows")]
    [InlineData("@when(game_starts)\ndef again():\n    total = 3  # <-", "a rule keeps values in game variables: make game.total = Number(0)")]
    [InlineData("@when(game_starts)\ndef again():\n    battle()  # <-", "a rule can't be called")]
    [InlineData("@when(game_starts)\ndef again():\n    return 3  # <-", "a rule has no return")]
    [InlineData("import random  # <-", "import is not needed")]
    [InlineData("class Hand:  # <-\n    pass", "class is not part of a game")]
    [InlineData("@when(game_starts)\ndef again():\n    try:  # <-\n        shuffle(P1_Deck)\n    except:\n        pass", "try is not part of a game")]
    [InlineData("@when(game_starts)\ndef again():\n    print(\"dealt\")  # <-", "print shows nothing in a game: write show_message(text=")]
    [InlineData("@when(game_starts)\ndef again():\n    global count  # <-", "global is not needed")]
    [InlineData("def high(card: Card):\n    shuffle(P1_Deck)  # <-\n    return card.Rank", "a game function has local lines (x = ...) and one return")]
    [InlineData("@when(game_starts)\ndef again():\n    fly(P1_Deck)  # <-", "\"fly\" is not a step")]
    [InlineData("@when(game_starts)\ndef again():\n    shuffle(P1_Deck, speed=3)  # <-", "shuffle has no setting speed")]
    [InlineData("@when(game_starts)\ndef again():\n    shuffle(P1_Deck  # <-\n\n@when(game_starts)\ndef more():\n    pass", "this ( is never closed with )")]
    [InlineData("@when(game_starts)\ndef again():\n    game.Score = 1  # <-", "game.Score is not made: add game.Score = Number(0)")]
    [InlineData("@when(game_starts)\ndef again():\n    move_cards(P1_Deck, P9_Deck)  # <-", "P9_Deck")]
    [InlineData("Battle = Cell(row=2, column=1)  # <-", "the name Battle is already the player action made on line")]
    public void A_refusal_names_its_line_and_what_to_write(string more, string message)
    {
        var (read, line) = WarWith(more);
        Assert.False(read.Ok);
        Assert.Contains(read.Problems, p => p.Line == line && p.Message.Contains(message, StringComparison.Ordinal));
    }

    [Fact]
    public void Every_problem_is_told_at_once()
    {
        var (read, _) = WarWith("@when(game_starts)\ndef one():\n    fly(P1_Deck)  # <-\n\n@when(game_starts)\ndef two():\n    print(1)");
        Assert.Equal(2, read.Problems.Count);
    }

    // ---------------------------------------------------------------- forgiving where the meaning is not in doubt

    private static JsonNode Step(string line, int index = 0)
    {
        var read = CodeReader.Read(War.TrimEnd('\n') + "\n\n@when(game_starts)\ndef again():\n" + line + "\n");
        Assert.True(read.Ok, string.Join("\n", read.Problems));
        var rules = read.Game["rules"]!.AsArray();
        return rules[^1]!["actions"]![index]!;
    }

    private static string Value(JsonNode step, int setting) => step["parameters"]!.AsArray().First(p => (int)p!["id"]! == setting)!["value"]!.GetValue<string>();

    [Fact]
    public void A_lone_equals_in_a_condition_is_a_comparison()
    {
        var step = Step("    if game.Cards_up = Yes:\n        shuffle(P1_Deck)");
        var condition = step["rule"]!["triggers"]![0]!["parameters"]![0]!["value"]!.GetValue<string>();
        Assert.Equal("game.Cards_up = Yes", condition);
    }

    [Fact]
    public void True_is_Yes()
    {
        Assert.Equal("Yes", Value(Step("    game.Cards_up = True"), 9));
    }

    [Fact]
    public void A_message_without_its_f_still_reads_its_formulas()
    {
        var withF = Value(Step("    show_message(text=f\"{P1_Battle.top.Name} wins\")"), 9);
        var without = Value(Step("    show_message(text=\"{P1_Battle.top.Name} wins\")"), 9);
        Assert.Equal(withF, without);
        Assert.DoesNotContain("P1_Battle", without);
    }

    [Fact]
    public void A_cell_by_number_or_by_name_is_the_same_cell()
    {
        var byName = Value(Step("    shuffle(P1_Deck)"), 5);
        Assert.Equal(byName, Value(Step("    shuffle(cell(14))"), 5));
        Assert.Equal(byName, Value(Step("    shuffle(14)"), 5));
    }

    [Fact]
    public void Several_cells_need_no_brackets()
    {
        Assert.Equal(Value(Step("    shuffle([P1_Deck, P2_Deck])"), 5), Value(Step("    shuffle(P1_Deck, P2_Deck)"), 5));
        var turned = Step("    change_visibility(P1_Deck, P2_Deck, P1_Battle, visible_to=everyone)");
        Assert.True(JsonNode.DeepEquals(Step("    change_visibility([P1_Deck, P2_Deck, P1_Battle], visible_to=everyone)")["parameters"], turned["parameters"]));
        // what comes after the cells is still the next setting
        Assert.True(JsonNode.DeepEquals(Step("    change_visibility(at_positions=P1_Deck, which=this.Rank == 3)")["parameters"],
            Step("    change_visibility(P1_Deck, this.Rank == 3)")["parameters"]));
    }

    [Fact]
    public void Minus_equals_adds_less()
    {
        Assert.Equal("-1", Value(Step("    Player_1.Cards_Left -= 1"), 9));
    }

    // ---------------------------------------------------------------- Library games read from code still play

    public static IEnumerable<object[]> LibraryGames() => Simulation.LibraryGamesTests.Games();

    /// <summary>Each Library game, written as code and read back, finishes its bot games and its ways to play do too.</summary>
    [Theory]
    [MemberData(nameof(LibraryGames))]
    public void A_Library_game_read_from_code_finishes_its_bot_games(string name)
    {
        var json = File.ReadAllText(Path.Combine(Simulation.LibraryGamesTests.Folder(), name + ".json"));
        var read = CodeReader.Read(CodeWriter.Write(json));
        Assert.True(read.Ok, string.Join("\n", read.Problems));
        var game = JsonSerializer.Deserialize<CreateGame>(read.Game.ToJsonString(), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        var games = Simulation.LibraryGamesTests.GamesOf(name, 60); // a Rummy 51 bot game can take minutes when the whole suite runs
        var options = new Card_Game_Engine.Engine.Simulation.SimulationOptions(Games: games, MaxMoves: 20000, TimeLimitSeconds: 300, VaryOptions: true);
        var report = Card_Game_Engine.Engine.Simulation.Simulator.Run(game, options);
        // Rummy 51: a random bot game can run past the time limit, from its own file too (LibraryGamesTests and
        // CellMovesTests fail the same way now and then): none may get stuck or crash
        if (name == "rummy-51") Assert.Equal(0, report.Stuck + report.Crashed);
        else Assert.Equal(games, report.Finished);
        // (a game cut by the time limit says nothing of the game's own checks; "sometimes" says nothing after one game:
        // in about one Rummy 51 bot game in seven nobody opens)
        if (games > 1) Simulation.OwnTests.AssertHold(game, report, options);
        else if (report.Finished == games)
            Assert.All(report.Tests.Where(t => t.Kind != Card_Game_Engine.Engine.Simulation.GameTestKindEnum.Sometimes),
                t => Assert.True(t.Passed, $"test \"{t.Name}\" failed"));
        foreach (var variant in game.Variants ?? new())
        {
            var (played, problems, warnings) = Card_Game_Engine.Engine.Variants.VariantGames.Of(game, variant.Id);
            Assert.Empty(problems);
            Assert.Empty(warnings);
            var more = Card_Game_Engine.Engine.Simulation.Simulator.Run(played!,
                new Card_Game_Engine.Engine.Simulation.SimulationOptions(Games: Simulation.LibraryGamesTests.GamesOf(name, 30), MaxMoves: 20000, TimeLimitSeconds: 300, VaryOptions: true));
            if (name == "rummy-51") Assert.Equal(0, more.Stuck + more.Crashed);
            else Assert.Equal(more.Games, more.Finished);
        }
    }

    /// <summary>Dev check: CGE_CODE_IN names a code file; its problems (or "ok") are written beside it as .problems.txt.</summary>
    [Fact]
    public void A_code_file_given_by_CGE_CODE_IN_is_read()
    {
        if (Environment.GetEnvironmentVariable("CGE_CODE_IN") is not { Length: > 0 } file) return;
        // CGE_CODE_OVER=<Library game id>: the file is a change (or a way to play) laid over that game
        if (Environment.GetEnvironmentVariable("CGE_CODE_OVER") is { Length: > 0 } over)
        {
            var game = (JsonObject)JsonNode.Parse(File.ReadAllText(Path.Combine(Simulation.LibraryGamesTests.Folder(), over + ".json")))!;
            var changed = CodeChanges.Apply(game, File.ReadAllText(file));
            File.WriteAllText(file + ".problems.txt", changed.Ok
                ? $"ok ({changed.Kind}{(changed.WayId != null ? " " + changed.WayId : "")})\n" + CodeWriter.Write(changed.File!)
                : string.Join("\n", changed.Problems));
            return;
        }

        var read = CodeReader.Read(File.ReadAllText(file));
        File.WriteAllText(file + ".problems.txt", read.Ok ? "ok\n" + CodeWriter.Write(read.Game) : string.Join("\n", read.Problems));
    }
}

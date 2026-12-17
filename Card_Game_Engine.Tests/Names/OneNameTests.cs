using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Models.Global.Classes;
using Xunit.Abstractions;

namespace Card_Game_Engine.Tests.Names;

/// <summary>
/// v0.49 (the PO's Frontline findings): one name means one thing in the whole game; a step saved with nothing
/// chosen keeps the game readable; a card variable has its own place and scope for "Go to".
/// </summary>
public class OneNameTests(ITestOutputHelper output)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Two players; a player Score, a game Round, a card variable Side; a Seats table; a function.</summary>
    private const string Game = """
        {
          "width": 3, "height": 1, "startingPosition": 2,
          "modules": ["variables"],
          "players": [{"id": -1, "role": "North"}, {"id": -2, "role": "South"}],
          "grid": {"0": {"id": 0, "visibility": 4, "visibleTo": [-1]}, "1": {"id": 1, "visibility": 4, "visibleTo": [-2]}},
          "variables": [
            {"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 2, "name": "Round", "type": 0, "scope": 0, "initialValue": "1"},
            {"id": 3, "name": "Side", "type": 0, "scope": 3, "initialValue": "1"},
            {"id": 4, "name": "Phase", "type": 2, "scope": 0, "initialValue": "Bidding",
             "options": [{"id": 1, "name": "Bidding"}, {"id": 2, "name": "None"}]},
            {"id": 5, "name": "Mode", "type": 2, "scope": 0, "initialValue": "None",
             "options": [{"id": 1, "name": "None"}, {"id": 2, "name": "Fast"}]}
          ],
          "functions": [{"name": "best", "inputs": [{"name": "x", "type": "number"}], "formula": "x + 1"}],
          "tables": [{"name": "Seats", "key": "Player", "columns": [{"name": "Player", "type": "player"}, {"name": "Hand", "type": "cell"}],
                      "rows": [{"Player": "North", "Hand": "0"}, {"Player": "South", "Hand": "1"}]}],
          "rules": [
            {"description": "Deal", "triggers": [{"id": 0, "parameters": []}],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "2"}]},
                         {"id": null, "parameters": []}],
             "rules": [{"triggers": [{"id": null, "parameters": []}], "actions": []}]},
            {"description": "Count", "triggers": [{"id": 4, "parameters": [{"id": 13, "value": "[Round] = 99"}]}],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "[Hand:North].cards.where(c => c.Side = 1).count + [Side:here]"}]}]},
            {"description": "End", "triggers": [{"id": 4, "parameters": [{"id": 13, "value": "[Round] = 2"}]}],
             "actions": [{"id": 12, "parameters": [{"id": 18, "value": "Done"}, {"id": 9, "value": "Round 2 was reached."}]}]}
          ],
          "startingDeck": [{"name": "Ace of Hearts", "value": 1, "suit": 1}]
        }
        """;

    private static JsonObject Parsed(string json = Game) => JsonNode.Parse(json)!.AsObject();

    private static List<GameCheck> Check(JsonObject game) => GameChecker.Check(game.Deserialize<global::CreateGame>(Json)!);

    private static JsonObject With(Action<JsonObject> change)
    {
        var game = Parsed();
        change(game);
        return game;
    }

    private static void AddVariable(JsonObject game, int id, string name, int scope, int type = 0) =>
        game["variables"]!.AsArray().Add(new JsonObject { ["id"] = id, ["name"] = name, ["type"] = type, ["scope"] = scope, ["initialValue"] = "0" });

    // ------------------------------------------------------------------ a step with nothing chosen

    [Fact]
    public void A_step_with_nothing_chosen_keeps_the_game_readable_and_is_named_where_it_is()
    {
        var game = Parsed().Deserialize<global::CreateGame>(Json)!;
        Assert.Equal(NothingChosen.Id, game.Rules[0].Actions[1].Id);
        Assert.Equal(NothingChosen.Id, game.Rules[0].Rules[0].Triggers[0].Id);

        var checks = GameChecker.Check(game);
        var step = Assert.Single(checks, c => c.Message.Contains("step 2 has nothing chosen"));
        Assert.Equal(CheckSeverityEnum.Warning, step.Severity);
        Assert.Equal("Rule 1 (Deal), step 2 has nothing chosen: pick what it does or remove it.", step.Message);
        Assert.Equal("/rules/0/actions/1", step.At);
        var trigger = Assert.Single(checks, c => c.Message.Contains("\"when\" 1 has nothing chosen"));
        Assert.Equal("/rules/0/rules/0/triggers/0", trigger.At);
        Assert.DoesNotContain(checks, c => c.Message.Contains("unknown action") || c.Message.Contains("unknown trigger") ||
                                           c.Message.Contains("does not exist"));
    }

    [Fact]
    public void A_step_with_nothing_chosen_is_written_back_as_null()
    {
        var game = Parsed().Deserialize<global::CreateGame>(Json)!;
        var again = JsonSerializer.SerializeToNode(game, Json)!;
        Assert.Null(again["rules"]![0]!["actions"]![1]!["id"]);
        Assert.Equal(6, again["rules"]![0]!["actions"]![0]!["id"]!.GetValue<int>());
    }

    [Fact]
    public void A_step_with_nothing_chosen_does_nothing_when_playing()
    {
        // The Deal rule still sets Round to 2 at the start and the End rule ends the game; the empty step is passed
        // by, and the empty trigger never starts its rule
        var room = new Room("test");
        Assert.Empty(room.LoadGame(Parsed().Deserialize<global::CreateGame>(Json)!));
        var report = Simulator.Run(Parsed().Deserialize<global::CreateGame>(Json)!, new SimulationOptions(Games: 3, MaxMoves: 50, TimeLimitSeconds: 30));
        Assert.Equal(0, report.Crashed);
        Assert.Equal(report.Games, report.Finished);
        Assert.Empty(report.Problems);
    }

    // ------------------------------------------------------------------ card variables: place, scope, uses

    [Fact]
    public void A_card_variable_says_it_is_a_cards_and_is_found_after_a_dot_a_list_item_and_a_colon()
    {
        var things = NameUses.Of(Parsed());
        var side = things.Single(t => t.Kind == NameKinds.Variable && t.Name == "Side");
        Assert.Equal("card", side.Scope);
        Assert.Equal("/variables/2", side.At);
        Assert.Equal("player", things.Single(t => t.Name == "Score").Scope);
        Assert.Equal("game", things.Single(t => t.Name == "Round").Scope);
        Assert.Null(things.Single(t => t.Kind == NameKinds.Table).Scope);
        Assert.Contains(side.Places, p => p.Pointer == "/rules/1/actions/0/parameters/1/value");

        // this.Side (a card's own value in a filter) and c.Side (a list's item) and [Side:here]
        foreach (var formula in new[] { "this.Side = 1", "[Hand:North].cards.where(c => c.Side = 1).count", "[Side:here] = 1" })
        {
            var game = With(g => g["tests"] = new JsonArray(new JsonObject { ["name"] = "t", ["formula"] = formula }));
            Assert.Contains(NameUses.Of(game).Single(t => t.Name == "Side").Places, p => p.Pointer == "/tests/0/formula");
        }
    }

    // ------------------------------------------------------------------ one name, one thing

    [Theory]
    [InlineData("Score", 0, "The game variable Score has the name of the player variable Score.")] // two scopes
    [InlineData("Side", 0, "The game variable Side has the name of the card variable Side.")]
    [InlineData("best", 1, "The player variable best has the name of")] // function met later, so it is the second
    [InlineData("Round", 3, "The card variable Round has the name of the game variable Round.")]
    [InlineData("s c o r e", 0, "has the name of the player variable Score")] // case and spaces don't count
    public void Two_things_of_different_kinds_may_not_share_a_name(string name, int scope, string said)
    {
        var checks = Check(With(g => AddVariable(g, 9, name, scope)));
        var error = Assert.Single(checks, c => c.Message.Contains("A name means one thing in the whole game"));
        Assert.Equal(CheckSeverityEnum.Error, error.Severity);
        Assert.Contains(name == "best" ? "The function best has the name of the player variable best." : said, error.Message);
        Assert.Equal(name == "best" ? "/functions/0" : "/variables/5", error.At);
    }

    [Fact]
    public void A_table_and_a_variable_may_not_share_a_name_but_columns_of_two_tables_may()
    {
        var game = With(g =>
        {
            AddVariable(g, 9, "Seats", 0);
            g["tables"]!.AsArray().Add(JsonNode.Parse("""
                {"name": "Piles", "columns": [{"name": "Hand", "type": "cell"}], "rows": [{"Hand": "2"}]}
                """));
        });
        var checks = Check(game);
        var error = Assert.Single(checks, c => c.Message.Contains("A name means one thing"));
        Assert.StartsWith("The table Seats has the name of the game variable Seats.", error.Message);
        Assert.Equal("/tables/0", error.At);
    }

    [Fact]
    public void Clashes_older_checks_name_are_said_once_in_their_own_words()
    {
        var game = With(g =>
        {
            AddVariable(g, 9, "Hand", 0); // a column and a variable
            AddVariable(g, 10, "Suit", 3); // a card variable and Suit
            g["tables"]!.AsArray().Add(JsonNode.Parse("""{"name": "Seats", "columns": [{"name": "Spot", "type": "cell"}], "rows": []}"""));
        });
        var checks = Check(game);
        Assert.Contains(checks, c => c.Message.Contains("column Hand has the name of a game variable"));
        Assert.Contains(checks, c => c.Message.Contains("the name is taken by the card variable"));
        Assert.Contains(checks, c => c.Message.StartsWith("Two tables are named \"Seats\""));
        Assert.DoesNotContain(checks, c => c.Message.Contains("A name means one thing"));
    }

    // ------------------------------------------------------------------ a name in two scopes (PO, 2026-12-17)

    /// <summary>The test game with a column Side in Seats, and this formula in rule 2's step.</summary>
    private static JsonObject SideTwice(string formula) => With(g =>
    {
        g["tables"]![0]!["columns"]!.AsArray().Add(new JsonObject { ["name"] = "Side", ["type"] = "number" });
        g["rules"]![1]!["actions"]![0]!["parameters"]![1]!["value"] = formula;
    });

    [Fact]
    public void A_card_variable_and_a_column_may_share_a_name_when_every_use_says_whose()
    {
        foreach (var formula in new[] { "[Hand:North].cards.where(c => c.Side = [Seats.Side:North]).count", "[Side:1] + 1" })
        {
            var checks = Check(SideTwice(formula));
            if (checks.Any(c => c.Severity == CheckSeverityEnum.Error)) throw new Exception(string.Join(" | ", checks.Where(c => c.Severity == CheckSeverityEnum.Error).Select(c => c.Message)));
            Assert.Empty(UnclearNames.In(SideTwice(formula)));
        }
    }

    [Fact]
    public void A_shared_name_written_alone_is_an_error_where_it_is_written()
    {
        var game = SideTwice("[Side] + 1");
        var error = Assert.Single(Check(game), c => c.Message.Contains("could be"));
        Assert.Equal(CheckSeverityEnum.Error, error.Severity);
        Assert.Contains("[Side] could be the card variable Side or the column Side of Seats: write this.Side for the card variable Side; for the column Side of Seats, [Seats.Side:me], or [Seats.Side] in a rule for each row of Seats.", error.Message);
        Assert.Equal("/rules/1/actions/0/parameters/1/value", error.At);
        Assert.Single(UnclearNames.In(game));
        // A player variable says [Score:me]
        var score = With(g => g["tables"]![0]!["columns"]!.AsArray().Add(new JsonObject { ["name"] = "Score", ["type"] = "number" }));
        score["rules"]![1]!["actions"]![0]!["parameters"]![1]!["value"] = "[Score] + [Score:me]";
        Assert.Contains("write [Score:me] (or another player) for the player variable Score", Assert.Single(UnclearNames.In(score)) is { } use ? UnclearNames.Message(use) : "");
    }

    [Fact]
    public void A_dot_after_a_plain_word_is_an_error_where_it_is_written()
    {
        // row.Side, Seats.Side, North.Score: a plain word is text when playing, and text has nothing after a dot
        var error = Assert.Single(Check(SideTwice("row.Side + 1")), c => c.Message.Contains("plain word"));
        Assert.Equal(CheckSeverityEnum.Error, error.Severity);
        Assert.Contains("\"row.Side\": \"row\" is a plain word, and nothing is asked of it after a dot. For the column Side write [Seats.Side:me] (a player's row), or [Seats.Side] in a rule for each row of Seats.", error.Message);
        Assert.Contains(Check(SideTwice("Seats.Side + 1")), c => c.Message.Contains("\"Seats\" is a plain word"));
        Assert.Contains(Check(SideTwice("North.Round + 1")), c => c.Message.Contains("A value someone has is written [Round:North]"));
        // this., me. and a list's item are read: no such error
        Assert.DoesNotContain(Check(SideTwice("[Hand:North].cards.where(c => c.Side = 1).count")), c => c.Message.Contains("plain word"));
    }

    [Fact]
    public void A_player_variable_and_a_column_read_by_owner_may_not_share_a_name()
    {
        // Seats is found by its Player key, so its columns are read [Hand:me], as a player variable is: both would be
        // [Score:me], which says neither
        var game = Parsed();
        Assert.Contains(Check(With(g => g["tables"]![0]!["columns"]!.AsArray().Add(new JsonObject { ["name"] = "Score", ["type"] = "number" }))),
            c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("Score"));
        Assert.False(OneName.Free(game, "Score", NameKinds.Column, exceptAt: "/tables/0/columns/-").Free);
        Assert.False(OneName.Free(game, "Hand", NameKinds.Variable, scope: Card_Game_Engine.Engine.Variables.VariableScopeEnum.Player).Free);
        Assert.Null(NameChanges.Rename(game, NameKinds.Variable, "Score", "Hand").Game);
        Assert.Null(NameChanges.Rename(game, NameKinds.Column, "Hand", "Score", "Seats").Game);

        // A table with no key is read [Log.Note] or row by row, never [Note:me]: a player variable may share its column's name
        var log = With(g => g["tables"]!.AsArray().Add(JsonNode.Parse("""{"name": "Log", "columns": [{"name": "Note", "type": "number"}], "rows": []}""")));
        Assert.True(OneName.Free(log, "Note", NameKinds.Variable, scope: Card_Game_Engine.Engine.Variables.VariableScopeEnum.Player).Free);
        Assert.NotNull(NameChanges.Rename(log, NameKinds.Variable, "Score", "Note").Game);
    }

    [Fact]
    public void A_column_named_like_a_cards_own_name_makes_it_unclear_alone()
    {
        // The engine reads [Name] as the card's name: a column Name (every new table starts with one) shares it
        var game = SideTwice("[Name] = 1");
        game["tables"]![0]!["columns"]!.AsArray().Add(new JsonObject { ["name"] = "Name", ["type"] = "text" });
        Assert.Contains(Check(game), c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("[Name] could be the card's own Name or the column Name of Seats"));
        game["rules"]![1]!["actions"]![0]!["parameters"]![1]!["value"] = "this.Name = 1";
        Assert.Empty(UnclearNames.In(game));
    }

    [Fact]
    public void A_game_variable_and_a_column_may_not_share_a_name()
    {
        var game = With(g => g["tables"]![0]!["columns"]!.AsArray().Add(new JsonObject { ["name"] = "Round", ["type"] = "number" }));
        Assert.Contains(Check(game), c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("column Round has the name of a game variable"));
    }

    [Fact]
    public void A_game_with_a_shared_name_written_alone_is_not_simulated()
    {
        var game = SideTwice("[Side] + 1").Deserialize<global::CreateGame>(Json)!;
        Assert.Single(UnclearNames.In(game));
        Assert.Empty(UnclearNames.In(SideTwice("[Side:1] + 1").Deserialize<global::CreateGame>(Json)!));
    }

    [Fact]
    public void A_choice_may_repeat_across_choice_variables_and_a_word_like_a_variables_name_is_a_warning()
    {
        // None is a choice of Phase and of Mode: fine
        Assert.DoesNotContain(Check(Parsed()), c => c.Message.Contains("is also the name of") || c.Message.Contains("A name means one thing"));

        var checks = Check(With(g => AddVariable(g, 9, "Fast", 0)));
        var warning = Assert.Single(checks, c => c.Message.Contains("is also the name of"));
        Assert.Equal(CheckSeverityEnum.Warning, warning.Severity);
        Assert.StartsWith("The choice Fast of Mode is also the name of the game variable Fast", warning.Message);
        Assert.Equal("/variables/4/options/1", warning.At);

        var player = Assert.Single(Check(With(g => AddVariable(g, 9, "North", 1))), c => c.Message.Contains("is also the name of"));
        Assert.StartsWith("The player North is also the name of the player variable North", player.Message);
    }

    [Fact]
    public void A_rename_or_a_duplicate_is_refused_when_another_kind_has_the_name()
    {
        var game = Parsed();
        var rename = NameChanges.Rename(game, NameKinds.Function, "best", "score");
        Assert.Null(rename.Game);
        Assert.Equal("\"score\" is already the name of the player variable Score: a name means one thing in the whole game. Pick another name.",
            Assert.Single(rename.Problems));
        Assert.Null(NameChanges.Rename(game, NameKinds.Variable, "Round", "Side").Game);
        Assert.Null(NameChanges.Rename(game, NameKinds.Table, "Seats", "Round").Game);
        Assert.Null(NameChanges.Rename(game, NameKinds.Column, "Hand", "Round", "Seats").Game);
        // A column may take a card, player or side variable's name (this.Side and [Seats.Side] say which)
        Assert.NotNull(NameChanges.Rename(game, NameKinds.Column, "Hand", "Side", "Seats").Game);
        Assert.NotNull(NameChanges.Rename(game, NameKinds.Column, "Hand", "Rank", "Seats").Game);
        Assert.Null(NameChanges.Duplicate(game, NameKinds.Variable, "Round", "Seats").Game);

        // Its own name in other letters, and a choice's word: allowed
        Assert.NotNull(NameChanges.Rename(game, NameKinds.Variable, "Round", "ROUND").Game);
        Assert.NotNull(NameChanges.Rename(game, NameKinds.Variable, "Round", "Fast").Game);
    }

    [Fact]
    public void Free_says_what_has_a_name_and_where()
    {
        var game = Parsed();
        Assert.Equal(new NameFree(false, "the player variable Score", "/variables/0", null), OneName.Free(game, "score", NameKinds.Function));
        Assert.Equal(new NameFree(false, "the card's own Rank", "/cardColumns/rank", null), OneName.Free(game, "Rank", NameKinds.Variable));
        Assert.Equal("the column Hand of Seats", OneName.Free(game, "Hand", NameKinds.Variable).TakenBy);
        // A new card or player variable may have a column's name; an existing one is read where it is
        Assert.True(OneName.Free(game, "Hand", NameKinds.Variable, scope: Card_Game_Engine.Engine.Variables.VariableScopeEnum.Card).Free);
        Assert.True(OneName.Free(game, "Hand", NameKinds.Variable, exceptAt: "/variables/2").Free);
        Assert.False(OneName.Free(game, "Hand", NameKinds.Variable, exceptAt: "/variables/1").Free);
        Assert.True(OneName.Free(game, "Side", NameKinds.Column, "Seats").Free);
        Assert.False(OneName.Free(game, "Round", NameKinds.Column, "Seats").Free);
        Assert.False(OneName.Free(game, "max", NameKinds.Function).Free);
        // The thing being renamed itself doesn't count; a column of another table may share a column's name
        Assert.True(OneName.Free(game, "Score", NameKinds.Variable, exceptAt: "/variables/0").Free);
        Assert.True(OneName.Free(game, "Hand", NameKinds.Column, "Piles").Free);
        Assert.False(OneName.Free(game, "Hand", NameKinds.Column, "Seats").Free);
        // Words: a choice is free unless its own variable has it; a variable named like a choice gets a note
        Assert.True(OneName.Free(game, "None", NameKinds.Choice, "Mode", "/variables/4/options/0").Free);
        Assert.False(OneName.Free(game, "None", NameKinds.Choice, "Mode").Free);
        var note = OneName.Free(game, "Fast", NameKinds.Variable);
        Assert.True(note.Free);
        Assert.Contains("the choice Fast of Mode", note.Note);
        Assert.False(OneName.Free(game, "south", NameKinds.Player).Free);
        // The place alone says what is named, as the builder asks: a new column of Seats, a new one of another table
        Assert.Equal("the column Hand of Seats", OneName.Free(game, "hand", null, null, "/tables/0/columns/-").TakenBy);
        Assert.Equal("the column Hand of Seats", OneName.Free(game, "Hand", null, null, "/variables/-").TakenBy);
        Assert.Equal("the function best", OneName.Free(game, "Best", null, null, "/tables/-").TakenBy);
    }

    [Fact]
    public void A_missing_name_is_never_offered_as_a_name_another_thing_has()
    {
        // [Round score] names nothing; offered as a variable. With a column "RoundScore" (spaces don't count) it can't be.
        Assert.Contains(NameGuess.Missing(Parsed(), "[Round score] + 1", "number").Single().Candidates, c => c.Kind == NameKinds.Variable);
        var game = With(g => g["tables"]![0]!["columns"]!.AsArray().Add(new JsonObject { ["name"] = "RoundScore", ["type"] = "number" }));
        var missing = NameGuess.Missing(game, "[Round score] + 1", "number");
        Assert.DoesNotContain(missing.SelectMany(m => m.Candidates), c => c.Kind == NameKinds.Variable);
    }

    // ------------------------------------------------------------------ the Library

    private static string AssetsFolder([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "ClientApp")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "Card_Game_Engine", "ClientApp", "src", "assets");
    }

    [Fact]
    public void Library_and_sample_games_give_every_name_to_one_thing()
    {
        var files = new[] { "library", "sample-games" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(AssetsFolder(), folder), "*.json"))
            .Where(f => Path.GetFileName(f) != "index.json").OrderBy(f => f).ToList();
        var found = new List<string>();
        foreach (var file in files)
        {
            global::CreateGame game;
            try
            {
                game = JsonSerializer.Deserialize<global::CreateGame>(File.ReadAllText(file), Json)!;
            }
            catch (JsonException e)
            {
                // A sample written in the short forms the import page expands (parameters as an object): not read here
                output.WriteLine($"{Path.GetFileName(file)}: not read as it is ({e.Message[..Math.Min(80, e.Message.Length)]})");
                continue;
            }

            foreach (var check in GameChecker.Check(game).Where(c => c.Message.Contains("A name means one thing") ||
                                                                     c.Message.Contains("is also the name of") ||
                                                                     c.Message.Contains("has nothing chosen")))
            {
                output.WriteLine($"{Path.GetFileName(file)}: {check.Severity}: {check.Message} ({check.At})");
                if (check.Severity == CheckSeverityEnum.Error) found.Add($"{Path.GetFileName(file)}: {check.Message}");
            }
        }

        Assert.Empty(found);
    }
}

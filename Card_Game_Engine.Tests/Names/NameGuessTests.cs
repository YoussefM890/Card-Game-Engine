using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Controllers;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Engine.Variants;
using Microsoft.AspNetCore.Mvc;
using Xunit.Abstractions;

namespace Card_Game_Engine.Tests.Names;

/// <summary>
/// v0.49: a name written in a formula that names nothing is found, guessed (kind, type, whose, sure) and matched with
/// the names it may have meant; things made for the person are warned about until approved.
/// </summary>
public class NameGuessTests(ITestOutputHelper output)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>A small game: two players and a side, a few variables of each kind, a function, one table without a key.</summary>
    private const string Game = """
        {
          "width": 4, "height": 1, "startingPosition": 3,
          "modules": ["variables", "teams"],
          "players": [{"id": -1, "role": "North", "teamId": 1}, {"id": -2, "role": "South", "teamId": 1}],
          "teams": [{"id": 1, "name": "Gold"}],
          "variables": [
            {"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"},
            {"id": 2, "name": "Phase", "type": 2, "scope": 0, "initialValue": "1",
             "options": [{"id": 1, "name": "Bidding"}, {"id": 2, "name": "Playing"}]},
            {"id": 3, "name": "Turn", "type": 3, "scope": 0, "initialValue": "-1"},
            {"id": 4, "name": "Taken", "type": 5, "scope": 0, "initialValue": ""},
            {"id": 5, "name": "Lead_Suit", "type": 2, "scope": 0, "initialValue": "1",
             "options": [{"id": 1, "name": "None"}, {"id": 2, "name": "Hearts"}]},
            {"id": 6, "name": "Points", "type": 0, "scope": 3, "initialValue": "1"}
          ],
          "functions": [{"name": "best", "inputs": [{"name": "x", "type": "number"}], "formula": "x + 1"}],
          "tables": [{"name": "Piles", "columns": [{"name": "Spot", "type": "cell"}, {"name": "Size", "type": "number"}],
                      "rows": [{"Spot": "0", "Size": "1"}]}],
          "manualTriggers": [{"id": -1, "name": "Pass", "visibleTo": [], "availableWhen": ""}],
          "rules": [], "startingDeck": []
        }
        """;

    /// <summary>The same game where Piles has a row per player (keyed by a Player column).</summary>
    private static JsonObject KeyedGame()
    {
        var game = Parsed();
        game["tables"] = JsonNode.Parse("""
            [{"name": "Seats", "key": "Player", "columns": [{"name": "Player", "type": "player"}, {"name": "Hand", "type": "cell"}],
              "rows": [{"Player": "North", "Hand": "0"}, {"Player": "South", "Hand": "1"}]}]
            """);
        return game;
    }

    private static JsonObject Parsed(string json = Game) => JsonNode.Parse(json)!.AsObject();

    private static List<MissingName> Missing(string text, string? takes = null, JsonObject? game = null, string[]? locals = null, string? table = null) =>
        NameGuess.Missing(game ?? Parsed(), text, takes, locals, table);

    private static MissingName One(string text, string? takes = null, JsonObject? game = null, string? table = null) =>
        Assert.Single(Missing(text, takes, game, table: table));

    private static int Int(JsonNode? node) => node!.GetValue<int>();

    // ------------------------------------------------------------------ what is missing, and what is not

    [Fact]
    public void A_name_after_a_dot_that_names_nothing_is_found_with_its_place()
    {
        var missing = One("me.Bonus + 1");

        Assert.Equal(("Bonus", 3, 8, "member"), (missing.Name, missing.Start, missing.End, missing.WrittenAs));
        Assert.Null(missing.OtherKind);
    }

    [Fact]
    public void Engine_words_card_words_list_items_and_a_functions_inputs_are_not_missing()
    {
        Assert.Empty(Missing("this.Suit = Hearts and this.Rank > Jack and me = game.Turn", "condition"));
        Assert.Empty(Missing("game.Taken.where(c => c.rank > 5 and c.Rank < King).count + count(game.Taken) + best(2)", "number"));
        Assert.Empty(Missing("x + me.Score + max(x, 2)", "number", locals: new[] { "x" }));
        Assert.Empty(Missing("tables.Piles.at(0).Size + row.next.Size + row.Spot + me.Score + this.Points + game.Turn.Score + North.Score + game.players.Score.count"));
        Assert.Empty(Missing("game.Lead_Suit = Hearts and game.Phase = \"Bidding\" and game.Turn = South"));
    }

    [Fact]
    public void Text_that_is_not_a_formula_has_no_missing_names()
    {
        Assert.Empty(Missing("Bidding"));
        Assert.Empty(Missing("Pass (3 cards)", "text"));
        Assert.Empty(Missing(""));
    }

    [Fact]
    public void A_formula_still_being_typed_shows_its_missing_names()
    {
        Assert.Equal("Bonus", One("me.Bonus + ").Name);
    }

    [Fact]
    public void A_list_box_reads_each_part_and_a_message_reads_its_braces()
    {
        var parts = Missing("3, game.Pile, North", "cells");
        Assert.Equal(("Pile", 8, 12), (parts[0].Name, parts[0].Start, parts[0].End));

        var person = One("North, Nroth", "players");
        Assert.Equal(("Nroth", 7, 12, "word"), (person.Name, person.Start, person.End, person.WrittenAs));
        Assert.Empty(person.Candidates); // no quick create for players (PO)
        Assert.Equal("North", person.Close.Single().Name);

        var message = One("You have {me.Bonsu} points", "text");
        Assert.Equal(("Bonsu", 13, 18), (message.Name, message.Start, message.End));
    }

    // ------------------------------------------------------------------ kind and type from the writing

    private static NameCandidate Candidate(string text, string? takes = null, JsonObject? game = null) =>
        One(text, takes, game).Candidates.First();

    [Theory]
    [InlineData("game.X + 1", null, 0)]
    [InlineData("game.X > me.Score", null, 0)]
    [InlineData("max(game.X, 2)", null, 0)]
    [InlineData("game.X", "number", 0)]
    [InlineData("game.X and game.Phase = Bidding", null, 1)]
    [InlineData("game.Phase = Playing and game.X > 2", "condition", 0)]
    [InlineData("game.X * 2 = 4 or game.Phase = Bidding", "condition", 0)]
    [InlineData("game.Phase = Playing and game.X", "condition", 1)]
    [InlineData("not game.X", null, 1)]
    [InlineData("game.X = yes", null, 1)]
    [InlineData("if(game.X, 1, 2)", null, 1)]
    [InlineData("game.X", "condition", 1)]
    [InlineData("game.X = \"Fast\"", null, 2)]
    [InlineData("game.X = Fast", null, 2)]
    [InlineData("game.X = me", null, 3)]
    [InlineData("game.X = North", null, 3)]
    [InlineData("game.X", "player", 3)]
    [InlineData("game.X", "players", 4)]
    [InlineData("game.X.count > 0", null, 5)]
    [InlineData("game.X", "cards", 5)]
    [InlineData("game.X", "cells", 6)]
    public void A_variables_type_comes_from_the_box_and_its_neighbours(string text, string? takes, int type)
    {
        var candidate = Candidate(text, takes);

        Assert.Equal(NameKinds.Variable, candidate.Kind);
        Assert.Equal(type, Int(candidate.Draft["type"]));
    }

    [Fact]
    public void A_word_compared_with_a_missing_variable_becomes_its_first_choice_and_is_not_listed_twice()
    {
        var missing = One("game.Stage = Biding");

        Assert.Equal("Stage", missing.Name);
        var draft = missing.Candidates.Single().Draft;
        Assert.Equal(2, Int(draft["type"]));
        Assert.Equal("Biding", draft["options"]![0]!["name"]!.GetValue<string>());
        Assert.Equal("1", draft["initialValue"]!.GetValue<string>());
        Assert.Equal("a choice for the game: Biding", missing.Candidates[0].Words);
    }

    [Theory]
    [InlineData("game.X", 0)]
    [InlineData("me.X + 1", 1)]
    [InlineData("North.X + 1", 1)]
    [InlineData("game.Turn.X + 1", 1)]
    [InlineData("game.players.X", 1)]
    [InlineData("Gold.X + 1", 2)]
    [InlineData("this.X + 1", 3)]
    [InlineData("cell(3).top.X + 1", 3)]
    [InlineData("game.Taken.first.X + 1", 3)]
    [InlineData("me.X + 1", 1)]
    [InlineData("game.teams.X", 2)]
    [InlineData("this.X + 1", 3)]
    public void Whose_a_variable_is_comes_from_its_owner(string text, int scope)
    {
        Assert.Equal(scope, Int(Candidate(text).Draft["scope"]));
    }

    [Fact]
    public void A_dotted_name_is_a_column_of_that_table_or_a_new_table_with_that_column()
    {
        var column = Candidate("tables.Piles.Bonus + 1");
        Assert.Equal((NameKinds.Column, "Piles", "number"), (column.Kind, column.Of, column.Draft["type"]!.GetValue<string>()));
        Assert.Equal("Bonus", column.Draft["name"]!.GetValue<string>());

        var table = Missing("tables.Bids.Amount > 2")[0].Candidates.First();
        Assert.Equal(NameKinds.Table, table.Kind);
        Assert.Equal("""{"name":"Bids","columns":[{"name":"Amount","type":"number"}],"rows":[]}""", table.Draft.ToJsonString());
        Assert.False(table.Sure);
    }

    [Fact]
    public void A_row_reached_by_its_place_makes_a_column()
    {
        var candidate = Candidate("tables.Piles.at(1).Bonus + 1");

        Assert.Equal((NameKinds.Column, "Piles"), (candidate.Kind, candidate.Of));
        Assert.True(candidate.Sure);
    }

    [Fact]
    public void A_call_makes_a_function_whose_inputs_come_from_what_is_written()
    {
        var missing = One("bonus(me.Score, 2, game.Lead_Suit) > 1");

        Assert.Equal("call", missing.WrittenAs);
        var candidate = missing.Candidates.Single();
        Assert.Equal(NameKinds.Function, candidate.Kind);
        Assert.Equal("""{"name":"bonus","inputs":[{"name":"score","type":"number"},{"name":"value2","type":"number"},{"name":"leadSuit","type":"choice of Lead_Suit"}],"formula":""}""",
            candidate.Draft.ToJsonString());
        Assert.Equal("a function of score, value2, leadSuit", candidate.Words);
        Assert.False(candidate.Sure); // it needs its formula
    }

    [Fact]
    public void A_word_compared_with_a_choice_variable_is_a_new_choice_of_it()
    {
        var missing = One("game.Phase = Scoring");

        var candidate = missing.Candidates.Single();
        Assert.Equal((NameKinds.Choice, "Phase", "a choice of Phase", true), (candidate.Kind, candidate.Of, candidate.Words, candidate.Sure));
        Assert.Equal("""{"name":"Scoring"}""", candidate.Draft.ToJsonString());
        Assert.Equal("text", One("game.Phase <> \"Scoring\"").WrittenAs);
    }

    [Fact]
    public void A_player_or_side_that_is_not_there_gets_no_quick_create()
    {
        // Before a dot a player's or side's name is read as a value, not as a name to make: the checker says it is no one
        Assert.Empty(Missing("Nroth.Score + 1"));

        var compared = One("game.Turn = Sotuh");
        Assert.Empty(compared.Candidates);
        Assert.Equal("South", compared.Close.Single().Name);
    }

    // ------------------------------------------------------------------ sure

    [Theory]
    [InlineData("me.Bonus + 1")]
    [InlineData("game.Bonus > 2")]
    [InlineData("game.Ready", "condition")]
    [InlineData("tables.Piles.Bonus + 1")]
    [InlineData("game.Phase = Scoring")]
    public void A_guess_is_sure_when_the_writing_tells_everything(string text, string? takes = null)
    {
        var candidate = One(text, takes).Candidates.Single();
        Assert.True(candidate.Sure, $"{text}: {candidate.Words}");
    }

    [Theory]
    [InlineData("game.Bonus", null)] // nothing tells its type
    [InlineData("1 < game.Bonus = yes", null)] // the evidence disagrees (a number by <, a yes/no by = yes)
    [InlineData("Nobody.Bonus + 1", null)] // whose it is is not told
    [InlineData("me.Scores + 1", null)] // close to Score
    [InlineData("bonus(2) > 1", null)] // a function needs its formula
    [InlineData("tables.Bids.Amount > 1", null)] // a table needs its rows
    [InlineData("game.Phase = Biding", null)] // close to Bidding
    public void A_guess_is_never_sure_when_something_is_left_to_ask(string text, string? takes)
    {
        var missing = Missing(text, takes).First(m => m.Candidates.Count > 0);
        Assert.All(missing.Candidates, c => Assert.False(c.Sure, $"{text}: {c.Words}"));
    }

    [Fact]
    public void A_players_value_with_a_table_row_per_player_has_two_homes_and_is_not_sure()
    {
        var candidates = One("me.Bonus + 1", game: KeyedGame()).Candidates;

        Assert.Equal(new[] { NameKinds.Variable, NameKinds.Column }, candidates.Select(c => c.Kind));
        Assert.Equal("Seats", candidates[1].Of);
        Assert.All(candidates, c => Assert.False(c.Sure));
    }

    [Fact]
    public void A_name_after_row_is_a_column_of_the_table_whose_cell_it_is()
    {
        var candidates = One("row.Bonus + 1", table: "Piles").Candidates;

        Assert.Equal(new[] { NameKinds.Column }, candidates.Select(c => c.Kind));
        Assert.Equal("Piles", candidates[0].Of);
        Assert.All(candidates, c => Assert.True(c.Sure));
    }

    [Fact]
    public void A_column_of_another_table_is_missing_after_row_and_tables_of_that_table()
    {
        // v0.50: Seats has Hand, Piles has Size: in a part for each row of Seats, row.Size is no column of Seats
        var game = KeyedGame();
        game["tables"]!.AsArray().Add(JsonNode.Parse("""{"name": "Piles", "columns": [{"name": "Size", "type": "number"}], "rows": []}"""));
        var candidates = One("row.Size + 1", game: game, table: "Seats").Candidates;
        Assert.Equal("Seats", candidates.Single(c => c.Kind == NameKinds.Column).Of);
        Assert.Single(Missing("tables.Seats.Size > 0", game: game));
        Assert.Empty(Missing("row.Hand.top.Rank = 2 and tables.Piles.Size > 0", game: game, table: "Seats"));
    }

    [Fact]
    public void After_a_functions_input_nothing_is_missing_in_the_field()
    {
        // v0.50: what an input holds is the function's to say (the checker reads it with the input's type)
        Assert.Empty(Missing("cards.Zzz > 0 and cards.first.Rank = 2", locals: new[] { "cards" }));
    }

    // ------------------------------------------------------------------ did you mean, and another kind

    [Theory]
    [InlineData("me.Scroe + 1", "Score")] // two letters swapped
    [InlineData("me.score_s + 1", "Score")] // folded: case, _ and a final s
    [InlineData("game.LeadSuit = None", "Lead_Suit")] // folded: spaces
    [InlineData("game.Phas = Bidding", "Phase")] // 4 letters, one missing
    [InlineData("me.Poimtz + 1", "Points")] // 6 letters, two changed
    [InlineData("game.Taknn.count", "Taken")] // 5 letters, one changed
    [InlineData("tables.Piles.Spo + 1", "Spot")] // a column
    [InlineData("tables.Pi.Size + 1", null)] // two letters: only folding counts
    [InlineData("game.Pha = Bidding", "Phase")] // starts like it (3 letters or more)
    [InlineData("me.Scxxe + 1", null)] // 5 letters, two changed: not close
    [InlineData("cuont(game.Taken)", "count")] // the engine's own function
    [InlineData("bset(2)", "best")] // the game's own function
    [InlineData("game.Phase = Biding", "Bidding")] // a choice
    [InlineData("game.Turn = Sout", "South")] // a player
    [InlineData("me.Scor + 1", "Score")] // a member
    public void Did_you_mean_offers_the_close_names_the_writing_allows(string text, string? expected)
    {
        var missing = Missing(text).First();
        if (expected == null) Assert.Empty(missing.Close);
        else Assert.Equal(expected, missing.Close.First().Name);
        Assert.True(missing.Close.Count <= 3);
    }

    [Fact]
    public void A_typo_of_an_engine_function_is_never_offered_as_a_new_function()
    {
        var missing = One("cuont(game.Taken)");

        Assert.Equal(new CloseName(NameKinds.Function, "count", null), missing.Close.Single());
        Assert.Empty(missing.Candidates);
    }

    [Fact]
    public void Close_names_of_the_guessed_kind_come_first_and_at_most_three()
    {
        var game = Parsed();
        game["variables"]!.AsArray().Add(JsonNode.Parse("""{"id": 7, "name": "Spots", "type": 0, "scope": 1, "initialValue": "0"}"""));
        game["variables"]!.AsArray().Add(JsonNode.Parse("""{"id": 8, "name": "Spit", "type": 0, "scope": 1, "initialValue": "0"}"""));
        game["variables"]!.AsArray().Add(JsonNode.Parse("""{"id": 9, "name": "Spat", "type": 0, "scope": 1, "initialValue": "0"}"""));

        var close = One("me.Spt + 1", game: game).Close;

        Assert.Equal(3, close.Count);
        Assert.All(close, c => Assert.Equal(NameKinds.Variable, c.Kind)); // the column Spot is close too, but not the guessed kind
    }

    [Theory]
    [InlineData("game.best + 1", "best is a function: write best(...)")]
    [InlineData("Score(2) + 1", "Score is a variable: write me.Score (or a player's name before the dot)")]
    [InlineData("game.Piles + 1", "Piles is a table: write tables.Piles.Spot")]
    [InlineData("game.North + 1", "North is a player: write it on its own, or before a dot (North.Score)")]
    [InlineData("me.Phase + 1", "Phase belongs to the game, not to each one: write game.Phase")]
    public void A_name_of_another_kind_says_how_to_write_it_and_offers_nothing_to_make(string text, string line)
    {
        var missing = One(text);

        Assert.Equal(line, missing.OtherKind);
        Assert.Empty(missing.Candidates);
    }

    // ------------------------------------------------------------------ the endpoint

    [Fact]
    public void The_endpoint_answers_in_the_contracts_shape()
    {
        var result = new NamesController().Missing(new(Parsed(), "me.Bonus + 1", "number", null, null));
        var json = JsonSerializer.SerializeToNode(((OkObjectResult)result).Value, Json)!;
        output.WriteLine(json.ToJsonString());

        var missing = json["missing"]![0]!;
        Assert.Equal("Bonus", missing["name"]!.GetValue<string>());
        Assert.Equal("member", missing["writtenAs"]!.GetValue<string>());
        var candidate = missing["candidates"]![0]!;
        Assert.Equal("variable", candidate["kind"]!.GetValue<string>());
        Assert.Equal("a number each player has", candidate["words"]!.GetValue<string>());
        Assert.True(candidate["sure"]!.GetValue<bool>());
        Assert.Equal(1, Int(candidate["draft"]!["scope"]));
        Assert.Null(candidate["draft"]!["id"]); // the builder gives the next free id
        Assert.Empty(new NamesController().Missing(new(Parsed(), "Pass (3 cards)", "text", null, null)) is OkObjectResult ok
            ? JsonSerializer.SerializeToNode(ok.Value, Json)!["missing"]!.AsArray() : new JsonArray { 1 });
    }

    // ------------------------------------------------------------------ no false alarms in the Library

    private static string Assets([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "ClientApp")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "Card_Game_Engine", "ClientApp", "src", "assets");
    }

    public static IEnumerable<object[]> LibraryAndSampleGames() =>
        new[] { "library", "sample-games" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(Assets(), folder), "*.json")
                .Where(f => Path.GetFileName(f) != "index.json")
                .Select(f => new object[] { $"{folder}/{Path.GetFileName(f)}" }))
            .OrderBy(x => (string)x[0]);

    /// <summary>Asks for the missing names of every formula field the walker visits, as the builder's boxes would.</summary>
    private sealed class EveryField(JsonObject game) : GameWalker(game)
    {
        public readonly List<string> Found = new();
        public int Fields;

        private void Ask(string? text, string? takes)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            Fields++;
            var table = Pointer.StartsWith("/tables/") ? Text(Game["tables"]![int.Parse(Pointer.Split('/')[2])]!["name"]) : null;
            foreach (var missing in NameGuess.Missing(Game, text, takes, Locals, table))
                Found.Add($"{Where} ({Pointer}): \"{text}\" -> {missing.Name} ({missing.WrittenAs})");
        }

        private void Each(JsonObject holder, string key, string? takes)
        {
            if (holder[key] is JsonArray list)
                foreach (var item in list)
                    Ask(Text(item), takes);
            else Ask(Text(holder[key]), takes);
        }

        protected override void Formula(JsonObject holder, string key) => Ask(Text(holder[key]), null);
        protected override void Cells(JsonObject holder, string key) => Each(holder, key, "cells");
        protected override void Numbers(JsonObject holder, string key) => Each(holder, key, "cells");
        protected override void Players(JsonObject holder, string key) => Each(holder, key, "players");
        protected override void Message(JsonObject holder, string key) => Ask(Text(holder[key]), "text");

        protected override void Teams(JsonObject holder, string key)
        {
            // Sides have no box of their own: each part is read as a formula, plain side names are not formulas
            if (holder[key] is JsonArray list)
                foreach (var item in list)
                    Ask(Text(item), null);
            else if (Text(holder[key]) is { } text)
                foreach (var (part, _) in Parts(text))
                    Ask(part, null);
        }
    }

    [Theory]
    [MemberData(nameof(LibraryAndSampleGames))]
    public void No_formula_of_a_Library_or_sample_game_has_a_missing_name(string file)
    {
        var game = Parsed(File.ReadAllText(Path.Combine(Assets(), file)));
        if (game.ContainsKey("deck"))
        {
            // A ready-made deck by name (v0.44): the builder puts in its cards and card variables (Colour, Number)
            // when it loads the file, so no box ever asks about the short form
            output.WriteLine($"{file}: a deck by name, read by the builder before any box sees it");
            return;
        }

        var walk = new EveryField(game);
        walk.Walk();
        output.WriteLine($"{file}: {walk.Fields} fields");
        foreach (var line in walk.Found) output.WriteLine("  " + line);
        Assert.True(walk.Fields > 0);
        Assert.Empty(walk.Found);
    }

    // ------------------------------------------------------------------ drafts pass the checker

    private static JsonObject Hearts() => Parsed(File.ReadAllText(Path.Combine(Assets(), "library", "hearts.json")));

    private static List<string> Errors(JsonObject game) =>
        GameChecker.Check(game.Deserialize<global::CreateGame>(Json)!).Where(c => c.Severity == CheckSeverityEnum.Error).Select(c => c.Message).ToList();

    /// <summary>Adds a draft as the builder does: the next free id, at the end of its list.</summary>
    private static void Add(JsonObject game, NameCandidate candidate)
    {
        var draft = (JsonObject)candidate.Draft.DeepClone();
        JsonArray List(JsonNode? holder, string key) => (JsonArray)(holder![key] ??= new JsonArray());
        int Next(JsonArray list, int from = 0) => list.OfType<JsonObject>().Select(o => o["id"]?.GetValue<int>() ?? 0).Append(from).Max() + 1;
        switch (candidate.Kind)
        {
            case NameKinds.Variable:
                draft["id"] = Next(List(game, "variables"));
                List(game, "variables").Add(draft);
                break;
            case NameKinds.Choice:
                var options = List(game["variables"]!.AsArray().First(v => v!["name"]!.GetValue<string>() == candidate.Of), "options");
                draft["id"] = Next(options);
                options.Add(draft);
                break;
            case NameKinds.Column:
                List(game["tables"]!.AsArray().First(t => t!["name"]!.GetValue<string>() == candidate.Of), "columns").Add(draft);
                break;
            case NameKinds.Function:
                draft["formula"] = "1"; // the form asks for it (required)
                List(game, "functions").Add(draft);
                break;
            case NameKinds.Table:
                List(game, "tables").Add(draft);
                break;
        }
    }

    [Theory]
    [InlineData("me.Bonus + 1", NameKinds.Variable)]
    [InlineData("game.Stage = Biding", NameKinds.Variable)]
    [InlineData("game.Ready", NameKinds.Variable, "condition")]
    [InlineData("game.Pile", NameKinds.Variable, "cards")]
    [InlineData("game.Phase = Shooting", NameKinds.Choice)]
    [InlineData("tables.Seats.Bonus + 1", NameKinds.Column)]
    [InlineData("bonus(me.Strength, 2) > 1", NameKinds.Function)]
    [InlineData("tables.Bids.Amount > 1", NameKinds.Table)]
    public void A_draft_of_each_kind_added_to_a_Library_game_passes_the_checker(string text, string kind, string? takes = null)
    {
        var game = Hearts();
        var before = Errors(game);
        var candidate = NameGuess.Missing(game, text, takes).First().Candidates.First(c => c.Kind == kind);

        Add(game, candidate);

        Assert.Equal(before, Errors(game));
        Assert.Empty(NameGuess.Missing(game, text, takes));
    }

    [Fact]
    public void A_button_draft_has_the_shape_of_the_buttons_page()
    {
        // No formula writes a button; its words and written form are shared with the warning
        var draft = JsonNode.Parse("""{"name": "Knock", "visibleTo": [], "availableWhen": ""}""")!.AsObject();
        Assert.Equal("a button", NameGuess.Describe(NameKinds.Button, draft, null));
        Assert.Equal("\"Knock\"", NameGuess.Written(NameKinds.Button, "Knock"));
    }

    // ------------------------------------------------------------------ the checker

    private static List<GameCheck> Checks(JsonObject game) => GameChecker.Check(game.Deserialize<global::CreateGame>(Json)!);

    private static JsonObject WithRule(string formula)
    {
        var game = Parsed();
        game["rules"] = JsonNode.Parse($$"""
            [{"description": "Score", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": {{JsonSerializer.Serialize(formula)}}}]}],
              "actions": [{"id": 12, "parameters": []}]}]
            """);
        return game;
    }

    [Fact]
    public void The_missing_name_error_says_did_you_mean_and_where_it_is()
    {
        var error = Checks(WithRule("me.Scroe > 2")).Single(c => c.Message.Contains("A player has no"));

        Assert.EndsWith("Did you mean Score?", error.Message);
        Assert.Equal("/rules/0/triggers/0/parameters/0/value", error.At);
        Assert.Null(error.Fix);
    }

    [Fact]
    public void An_unknown_function_and_an_unknown_choice_say_did_you_mean()
    {
        var function = Checks(WithRule("cuont(game.Taken) > 2")).Single(c => c.Message.Contains("Unknown function"));
        Assert.Contains("Did you mean count?", function.Message);
        Assert.Equal("/rules/0/triggers/0/parameters/0/value", function.At);

        Assert.Contains(Checks(WithRule("game.Phase = Biding")), c => c.Message.Contains("Did you mean Bidding?"));
    }

    [Fact]
    public void A_missing_name_in_a_function_points_at_its_formula()
    {
        var game = Parsed();
        game["functions"]![0]!["formula"] = "x + me.Scroe";

        var checks = Checks(game);
        foreach (var check in checks) output.WriteLine($"{check.Severity}: {check.Message}");
        var error = checks.Single(c => c.Message.Contains("A player has no"));

        Assert.Contains("Did you mean Score?", error.Message);
        Assert.Equal("/functions/0/formula", error.At);
    }

    // ------------------------------------------------------------------ made for you

    private static JsonObject Tagged()
    {
        var game = WithRule("me.Score > 2");
        game["variables"]![0]!["madeForYou"] = true;
        return game;
    }

    [Fact]
    public void A_thing_made_for_you_gives_exactly_one_warning_with_where_and_approve()
    {
        var warnings = Checks(Tagged()).Where(c => c.Fix != null).ToList();

        var warning = Assert.Single(warnings);
        Assert.Equal(CheckSeverityEnum.Warning, warning.Severity);
        Assert.Equal("Score was made for you: a number each player has, first used in Rule 1 (Score). Check it is what you meant.", warning.Message);
        Assert.Equal("/variables/0", warning.At);
        Assert.Equal(GameCheck.Approve, warning.Fix);
        Assert.DoesNotContain(Checks(WithRule("me.Score > 2")), c => c.Fix != null);
    }

    [Fact]
    public void A_rule_whose_description_has_a_colon_is_named_whole_in_the_warning()
    {
        // The v0.49 sample said "first used in Rule 10.3 (No winner. Check ...": the place was cut at the description's ": "
        var game = Tagged();
        game["rules"]![0]!["description"] = "No winner: redeal";

        var warning = Assert.Single(Checks(game), c => c.Fix != null);

        Assert.Contains("first used in Rule 1 (No winner: redeal). Check", warning.Message);
    }

    [Theory]
    [InlineData("/variables/1/options/1", "Playing was made for you: a choice of Phase, not used yet. Check it is what you meant.")]
    [InlineData("/tables/0/columns/1", "Size was made for you: a number column of Piles, not used yet. Check it is what you meant.")]
    [InlineData("/functions/0", "best(...) was made for you: a function of x, not used yet. Check it is what you meant.")]
    [InlineData("/tables/0", "Piles was made for you: a table with the columns Spot, Size, not used yet. Check it is what you meant.")]
    [InlineData("/manualTriggers/0", "\"Pass\" was made for you: a button, not used yet. Check it is what you meant.")]
    public void Every_kind_of_thing_made_for_you_is_warned_about_by_the_one_pass(string at, string message)
    {
        var game = Parsed();
        var node = game;
        JsonNode thing = game;
        foreach (var part in at.Split('/').Skip(1)) thing = int.TryParse(part, out var i) ? thing[i]! : thing[part]!;
        thing["madeForYou"] = true;

        var warning = Assert.Single(Checks(node), c => c.Fix == GameCheck.Approve);

        Assert.Equal((message, at), (warning.Message, warning.At));
    }

    [Fact]
    public void The_made_for_you_tag_survives_rename_and_variants_and_a_duplicate_is_not_tagged()
    {
        var game = Tagged();

        var renamed = NameChanges.Rename(game, NameKinds.Variable, "Score", "Points_Won", null).Game!;
        Assert.True(renamed["variables"]![0]!["madeForYou"]!.GetValue<bool>());
        Assert.Contains("Points_Won was made for you", Checks(renamed).Single(c => c.Fix != null).Message);

        var duplicated = NameChanges.Duplicate(game, NameKinds.Variable, "Score", "Score_2").Game!;
        Assert.Null(duplicated["variables"]![1]!["madeForYou"]);
        Assert.Single(Checks(duplicated), c => c.Fix != null);

        game["variants"] = JsonNode.Parse("""[{"id": "fast", "name": "Fast", "changes": {"variables": [{"id": 1, "initialValue": "5"}]}}]""");
        var resolved = VariantMerge.Resolve(game, "fast").Game!;
        Assert.True(resolved["variables"]![0]!["madeForYou"]!.GetValue<bool>());
        var diff = VariantMerge.Diff(game, resolved, null);
        Assert.True(diff.Game["variables"]![0]!["madeForYou"]!.GetValue<bool>());
        Assert.Null(diff.Changes!["variables"]?[0]?["madeForYou"]);

        // Read as the engine's objects and written back: kept, and left out where it is not set
        var typed = JsonSerializer.SerializeToNode(game.Deserialize<global::CreateGame>(Json), Json)!;
        Assert.True(typed["variables"]![0]!["madeForYou"]!.GetValue<bool>());
        Assert.Null(typed["variables"]![1]!["madeForYou"]);
    }

    [Fact]
    public void A_Library_game_plays_the_same_with_everything_tagged_made_for_you()
    {
        var plain = Hearts();
        var tagged = Hearts();
        foreach (var list in new[] { "variables", "functions", "tables", "manualTriggers", "players" })
        foreach (var thing in (tagged[list] as JsonArray ?? new JsonArray()).OfType<JsonObject>())
            thing["madeForYou"] = true;

        var options = new SimulationOptions(Games: 20, MaxMoves: 20000, TimeLimitSeconds: 120);
        var before = Simulator.Run(plain.Deserialize<global::CreateGame>(Json)!, options);
        var after = Simulator.Run(tagged.Deserialize<global::CreateGame>(Json)!, options);

        Assert.Equal((before.Games, before.Finished, before.Crashed, before.Problems.Count), (after.Games, after.Finished, after.Crashed, after.Problems.Count));
        Assert.Equal(before.Rules.Select(r => r.Path), after.Rules.Select(r => r.Path));
        // Everything but the warnings is the same
        Assert.Equal(Checks(plain).Select(c => c.Message), Checks(tagged).Where(c => c.Fix == null).Select(c => c.Message));
        Assert.Equal(NameGuess.Missing(plain, "me.Score").Count, NameGuess.Missing(tagged, "me.Score").Count);
    }
}

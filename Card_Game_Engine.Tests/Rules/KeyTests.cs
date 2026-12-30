using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Code;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// v0.62: a key of the keyboard does an action. It is a press of its button or a tap on the table, decided by the server in the game
/// as it is then, so it can do nothing that the player's hand can't.
/// </summary>
public class KeyTests
{
    private const int Ann = -1, Ben = -2;
    private const int Deck = 0, North = 1, West = 2, South = 3, East = 4, Hand = 5, Table = 6, BenHand = 7;

    // Four squares round the deck with a card each, Ann's hand and Ben's, and a table. Which actions there are: MODE.
    private static TestGame Game(string actions, string start = "0", string more = "")
    {
        var game = new TestGame("""
            {
              "width": 4, "height": 2, "startingPosition": 0, "modules": ["variables"],
              "players": [{"id": -1, "role": "Ann"}, {"id": -2, "role": "Ben"}],
              "variables": [{"id": 1, "name": "Phase", "type": 0, "scope": 0, "initialValue": "START"},
                            {"id": 2, "name": "Picked", "type": 5, "scope": 0}, {"id": 3, "name": "Spot", "type": 6, "scope": 0},
                            {"id": 4, "name": "Added", "type": 5, "scope": 0}],
              "grid": {
                "0": {"id": 0, "visibility": 3, "label": "Deck"}, "1": {"id": 1, "visibility": 2, "label": "North"},
                "2": {"id": 2, "visibility": 2, "label": "West"}, "3": {"id": 3, "visibility": 2, "label": "South"},
                "4": {"id": 4, "visibility": 2, "label": "East"},
                "5": {"id": 5, "visibility": 4, "visibleTo": [-1], "layout": "fan", "label": "Hand"},
                "6": {"id": 6, "visibility": 2, "layout": "row", "label": "Table"},
                "7": {"id": 7, "visibility": 4, "visibleTo": [-2], "layout": "fan", "label": "Ben's hand"}
              },
              "startingDeck": [{"value": 1, "suit": 1}, {"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 1}, {"value": 5, "suit": 1}, {"value": 6, "suit": 1}],
              MORE
              "manualTriggers": [ACTIONS],
              "rules": []
            }
            """.Replace("START", start).Replace("MORE", more).Replace("ACTIONS", actions));
        foreach (var player in new[] { Ann, Ben }) game.Room.Bots.Add(new BotSeat(player));
        game.Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        return game;
    }

    private static void Deal(TestGame game, params int[] cells)
    {
        foreach (var cell in cells) game.Place(game.Room.Grid[Deck].Cards[0].Name, cell);
    }

    /// <summary>What the key does, in words: "Turn on North 0" (its top card), "Beside on West", "Ready", "confirms Give", or nothing.</summary>
    private static string Means(TestGame game, string key, int player = Ann) => KeyPress.Of(game.Room, player, key) is not { } press ? "nothing"
        : press.Confirms ? $"confirms {press.Action.Name}"
        : press.Cell is { } cell ? $"{press.Action.Name} on {game.Room.Grid[cell].Label}{(press.Index is { } i ? $" {i}" : "")}" : press.Action.Name;

    /// <summary>The keys the player's browser listens for.</summary>
    private static List<string> KeysOf(TestGame game, int player) => KeyViews.Of(game.Room, player).Select(key => key.Key).ToList();

    /// <summary>What stands on the table for a player: "North Up", in brackets while it can't be used.</summary>
    private static string Signs(TestGame game, int player = Ann) => string.Join(", ", KeyViews.Signs(game.Room, player)
        .Select(sign => $"{game.Room.Grid[sign.Cell].Label} {string.Join("+", sign.Keys)}").Zip(KeyViews.Signs(game.Room, player), (text, sign) => sign.Off ? $"({text})" : text));

    private static PickResult Press(TestGame game, string key, int player = Ann) => KeyPress.Of(game.Room, player, key)!.Do(game.Room, player);

    private const string Arrows = """
        {"id": -1, "name": "Turn", "visibleTo": [-1], "startsWith": 1, "availableWhen": "game.Phase = 0", "picks": [{"variable": 2, "from": [1, 2, 3, 4]}],
         "keys": [{"key": "Up", "taps": [1]}, {"key": "Left", "taps": [2]}, {"key": "Down", "taps": [3]}, {"key": "Right", "taps": [4]}]}
        """;

    [Fact]
    public void A_key_presses_its_button_only_while_the_button_can_be_used()
    {
        var game = Game("""{"id": -1, "name": "Ready", "visibleTo": [-1], "availableWhen": "game.Phase = 0", "keys": [{"key": "Space"}, {"key": "R"}]}""");
        Assert.Equal(new[] { "Ready", "Ready", "nothing", "nothing" }, new[] { Means(game, "Space"), Means(game, "r"), Means(game, "Enter"), Means(game, "Space", Ben) });
        Assert.Equal(new[] { "Space", "R" }, KeysOf(game, Ann));
        Assert.Empty(KeysOf(game, Ben));

        game = Game("""{"id": -1, "name": "Ready", "visibleTo": [-1], "availableWhen": "game.Phase = 0", "keys": [{"key": "Space"}]}""", start: "1");
        Assert.Equal("nothing", Means(game, "Space"));
        Assert.Equal(new[] { "Space" }, KeysOf(game, Ann)); // (the browser still listens: the next move may allow it)
    }

    [Fact]
    public void Each_key_stands_in_the_first_cell_it_taps()
    {
        var game = Game(Arrows);
        Assert.Equal("North Up, West Left, South Down, East Right", Signs(game));
        Assert.Equal("", Signs(game, Ben));
        game.Set("Phase", "1"); // (a greyed out action's keys stay, dimmed; a hidden one's go)
        Assert.Equal("(North Up), (West Left), (South Down), (East Right)", Signs(game));
        game.Room.ManualTriggers[0].WhenUnavailable = Card_Game_Engine.Models.CreateGame.Classes.ButtonWhenUnavailableEnum.Hide;
        Assert.Equal("", Signs(game));
    }

    [Fact]
    public void The_maker_can_leave_the_keys_off_the_table()
    {
        var game = Game(Arrows.Replace("\"startsWith\"", "\"hideKeys\": true, \"startsWith\""));
        Assert.Equal("", Signs(game));
        Assert.Equal(4, KeysOf(game, Ann).Count);
    }

    [Fact]
    public void A_key_without_cells_stands_where_its_pick_is_from()
    {
        const string play = """{"id": -1, "name": "Play", "visibleTo": [-1], "startsWith": 1, "picks": [{"variable": 2, "from": [FROM], "which": "this.Rank > 1", "glow": GLOW}], "keys": [{"key": "Space"}, {"key": "Enter"}]}""";
        var hand = Game(play.Replace("FROM", "5").Replace("GLOW", "false"));
        Assert.Equal("Hand Space+Enter", Signs(hand)); // (one cell: also with nothing there to tap)
        var many = Game(play.Replace("FROM", "1, 2, 3").Replace("GLOW", "true"));
        Assert.Equal("", Signs(many));
        Deal(many, North, West);
        Assert.Equal("West Space+Enter", Signs(many)); // (of several cells the one it taps now)
        var secret = Game(play.Replace("FROM", "1, 2, 3").Replace("GLOW", "false"));
        Deal(secret, North, West);
        Assert.Equal("", Signs(secret)); // (the table never told what can be picked, so the key doesn't either)
    }

    [Fact]
    public void The_screens_own_keys_are_never_a_games()
    {
        var game = Game("""{"id": -1, "name": "Ready", "visibleTo": [-1], "keys": [{"key": "f"}, {"key": "Esc"}, {"key": "Shift"}, {"key": " "}, {"key": "Space"}]}""");
        Assert.Equal(new[] { "nothing", "nothing", "Ready" }, new[] { Means(game, "F"), Means(game, "Esc"), Means(game, "Space") });
        Assert.Equal(new[] { "Space" }, KeysOf(game, Ann));
        Assert.Equal(new[] { "Space" }, game.Room.GetManualTriggersByPlayer(Ann)[0].Keys.Select(key => key.Key));
    }

    [Fact]
    public void Four_keys_of_one_action_tap_a_cell_each()
    {
        var game = Game(Arrows);
        Deal(game, North, West, South, East);
        Assert.Equal(new[] { "Turn on North 0", "Turn on West 0", "Turn on South 0", "Turn on East 0" }, new[] { "Up", "Left", "Down", "Right" }.Select(key => Means(game, key)));

        var there = game.Room.Grid[West].Cards[0].Id;
        var done = Press(game, "Left");
        Assert.Equal((PickOutcomeEnum.Done, there, West), (done.Outcome, done.Picks!.Groups[0].Cards[0].CardId, done.Picks.Groups[0].Cards[0].From));
        Assert.Equal(PickOutcomeEnum.Done, Press(game, "Up").Outcome); // (the next turn right behind it)
    }

    [Fact]
    public void A_key_whose_cells_hold_nothing_to_pick_does_nothing()
    {
        var game = Game(Arrows);
        Deal(game, North);
        Assert.Equal("nothing", Means(game, "Left"));
        Assert.Equal("nothing", Means(Game(Arrows, start: "1"), "Up"));
    }

    [Fact]
    public void Two_actions_share_a_key_the_first_that_can_be_done_is_done()
    {
        // A lane: its tile when there is one, else beside it
        var game = Game("""
            {"id": -1, "name": "Tile", "visibleTo": [-1], "startsWith": 1, "picks": [{"variable": 2, "from": [1, 2, 3, 4], "which": "this.Rank = 2"}],
             "keys": [{"key": "D", "taps": [1, 2]}, {"key": "K", "taps": [3, 4]}]},
            {"id": -2, "name": "Beside", "visibleTo": [-1], "startsWith": 1, "picks": [{"variable": 3, "from": [1, 2, 3, 4], "which": "here.count = 0"}],
             "keys": [{"key": "D", "taps": [1, 2]}, {"key": "K", "taps": [4, 3]}]}
            """);
        game.Place("2 of Hearts", West);
        Assert.Equal(new[] { "Tile on West 0", "Beside on East" }, new[] { Means(game, "D"), Means(game, "K") });
        Assert.Equal(East, Press(game, "K").Picks!.Groups[0].Cell);
    }

    [Fact]
    public void Players_share_a_key_each_for_their_own_hand()
    {
        const string play = """{"id": ID, "name": "Play", "visibleTo": [WHO], "startsWith": 2, "picks": [{"variable": 2, "from": [HAND], "which": "this.Rank = cell(HAND).top.Rank"}], "keys": [{"key": "Space"}]}""";
        var game = Game(play.Replace("ID", "-1").Replace("WHO", "-1").Replace("HAND", "5") + "," + play.Replace("ID", "-2").Replace("WHO", "-2").Replace("HAND", "7"));
        Deal(game, Hand, Hand, BenHand);
        Assert.Equal(new[] { "Play on Hand 0", "Play on Ben's hand 0" }, new[] { Means(game, "Space"), Means(game, "Space", Ben) });
        Assert.Equal(game.Room.Grid[Hand].Cards[0].Id, Press(game, "Space").Picks!.Groups[0].Cards[0].CardId); // (a double click, done at once)
        Assert.Equal(game.Room.Grid[BenHand].Cards[0].Id, Press(game, "Space", Ben).Picks!.Groups[0].Cards[0].CardId);
    }

    [Fact]
    public void A_key_goes_on_with_the_picking_it_began_and_confirms_it()
    {
        var game = Game("""
            {"id": -1, "name": "Give", "visibleTo": [-1], "startsWith": 1, "alwaysConfirm": true, "picks": [{"variable": 2, "from": [5], "min": 2, "max": 2}], "keys": [{"key": "G"}]},
            {"id": -2, "name": "Show", "visibleTo": [-1], "startsWith": 1, "picks": [{"variable": 4, "from": [6]}], "keys": [{"key": "S"}]}
            """);
        Deal(game, Hand, Hand, Hand, Table);
        Assert.Equal(new[] { "Give on Hand 0", "Show on Table 0" }, new[] { Means(game, "G"), Means(game, "S") });
        Assert.Equal(PickOutcomeEnum.Changed, Press(game, "G").Outcome);
        Assert.Equal(new[] { "Give on Hand 1", "nothing" }, new[] { Means(game, "G"), Means(game, "S") }); // (every tap goes to the picking)
        Press(game, "G");
        Assert.Equal("confirms Give", Means(game, "G"));
        Assert.Equal((PickOutcomeEnum.Done, 2), (Press(game, "G") is var done ? done.Outcome : default, done.Picks!.Total));
    }

    [Fact]
    public void A_button_that_asks_for_cards_is_pressed_then_confirmed_by_its_key()
    {
        var game = Game("""{"id": -1, "name": "Lay down", "visibleTo": [-1], "picks": [{"variable": 2, "from": [5], "max": 0}], "keys": [{"key": "Enter"}]}""");
        Deal(game, Hand, Hand);
        Assert.Equal("Lay down", Means(game, "Enter"));
        Assert.True(PickEngine.StartByButton(game.Room, Ann, game.Room.ManualTriggers[0]));
        Assert.Equal("nothing", Means(game, "Enter")); // (nothing picked yet)
        PickEngine.Click(game.Room, Ann, Hand, 1, null, null, false);
        Assert.Equal("confirms Lay down", Means(game, "Enter"));
    }

    [Fact]
    public void Another_arrow_takes_the_place_of_the_one_picked()
    {
        var game = Game(Arrows.Replace("\"keys\"", "\"alwaysConfirm\": true, \"keys\""));
        Deal(game, North, West);
        Press(game, "Up");
        Press(game, "Left");
        Assert.Equal(West, game.Room.Drafts[Ann].Picks.Groups[0].Cards.Single().From);
        Assert.Equal("confirms Turn", Means(game, "Left"));
    }

    [Fact]
    public void The_cells_a_key_taps_can_be_worked_out()
    {
        var game = Game("""
            {"id": -1, "name": "Turn", "visibleTo": [-1], "startsWith": 1, "picks": [{"variable": 2, "from": [1, 2, 3, 4]}],
             "keys": [{"key": "A", "taps": ["game.Phase + 1"]}, {"key": "B", "taps": ["game.Spot"]}]}
            """, start: "2");
        Deal(game, North, West, South, East);
        Assert.Equal(new[] { "Turn on South 0", "nothing" }, new[] { Means(game, "A"), Means(game, "B") }); // (a cell nobody chose yet is no cell)
    }

    [Fact]
    public void Each_row_of_a_table_gives_its_button_its_own_key()
    {
        var game = Game("""{"id": -1, "name": "Bid {row.Say}", "each": "Bids", "visibleTo": [-1], "keys": [{"key": "{row.Say}"}]}""",
            more: """ "tables": [{"id": 1, "name": "Bids", "columns": [{"name": "Say", "type": "number"}], "rows": [{"Say": 1}, {"Say": 2}, {"Say": 3}]}], """);
        Assert.Equal(new[] { "Bid 1", "Bid 3", "nothing" }, new[] { Means(game, "1"), Means(game, "3"), Means(game, "4") });
    }

    [Theory]
    [InlineData("""[{"key": "Space"}]""", "keys=\"Space\"")]
    [InlineData("""[{"key": "Space"}, {"key": "Enter"}]""", "keys=[\"Space\", \"Enter\"]")]
    [InlineData("""[{"key": "Up", "taps": [1]}, {"key": "Left", "taps": [2, 3]}]""", "keys={\"Up\": [North], \"Left\": [West, South]}")]
    [InlineData("""[{"key": "Up", "taps": [1]}, {"key": "Space"}]""", "keys={\"Up\": [North], \"Space\": None}")]
    [InlineData("""[{"key": "Up", "taps": [1]}]""", "hide_keys=True", "true")]
    [InlineData("""[{"key": "Space", "taps": ["me.Hand"]}, {"key": "Up", "taps": [1, "me.Hand"]}]""", "keys={\"Space\": [me.Hand], \"Up\": [North, me.Hand]}")]
    public void Keys_are_the_same_after_the_code_form(string keys, string code, string hidden = "null")
    {
        var file = (JsonObject)JsonNode.Parse("""
            {"width": 2, "height": 2, "startingPosition": 0, "players": [{"id": -1, "role": "Ann"}],
             "variables": [{"id": 1, "name": "Picked", "type": 5, "scope": 0}, {"id": 2, "name": "Hand", "type": 6, "scope": 1}],
             "grid": {"0": {"id": 0, "visibility": 3, "label": "Deck"}, "1": {"id": 1, "visibility": 2, "label": "North"},
                      "2": {"id": 2, "visibility": 2, "label": "West"}, "3": {"id": 3, "visibility": 2, "label": "South"}},
             "startingDeck": [{"value": 1, "suit": 1}], "rules": [],
             "manualTriggers": [{"id": -1, "name": "Turn", "visibleTo": [-1], "startsWith": 1, "picks": [{"variable": 1, "from": [1, 2, 3]}], "keys": KEYS, "hideKeys": HIDDEN}]}
            """.Replace("KEYS", keys).Replace("HIDDEN", hidden).Replace(", \"hideKeys\": null", ""))!;
        var written = CodeWriter.Write(file);
        Assert.True(written.Contains(code), written);
        foreach (var way in new[] { written, written.Replace("[North]", "North") }) // (one cell may stand there without its list)
        {
            var read = CodeReader.Read(way);
            Assert.Empty(read.Problems);
            Assert.Equal(JsonNode.Parse(keys)!.ToJsonString(), read.Game["manualTriggers"]![0]!["keys"]!.ToJsonString());
            Assert.Equal(hidden, read.Game["manualTriggers"]![0]!["hideKeys"]?.ToJsonString() ?? "null");
        }
    }

    [Theory]
    [InlineData(" ", "Space")]
    [InlineData("ArrowUp", "Up")]
    [InlineData("→", "Right")]
    [InlineData(" k ", "K")]
    [InlineData("return", "Enter")]
    [InlineData("f", "F")]
    [InlineData("Tab", null)]
    [InlineData("", null)]
    public void A_key_is_known_by_its_usual_names(string written, string? name) => Assert.Equal(name, KeyNames.Read(written));

    [Fact]
    public void The_play_screens_own_keys_are_not_for_games()
    {
        Assert.DoesNotContain("F", KeyNames.All);
        Assert.DoesNotContain("Esc", KeyNames.All);
        Assert.Equal(6 + 25 + 10, KeyNames.All.Count);
    }
}

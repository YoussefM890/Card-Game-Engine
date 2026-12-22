using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Models.Global.Classes;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Tests.Rules;

/// <summary>
/// v0.51 (layer 1b): rules change card variables. Set Variable and Add To Variable work on the cards they name (On
/// Cards, worked out per card: this = the card), the value follows the card, Reset Card Variables gives the card its
/// own value back, and the Variable trigger watches a card variable (changed = the card).
/// </summary>
public class CardVariableChangeTests
{
    // 3 x 1: the deck 0, the pile 1, a spare cell 2. Power starts as the rank; Double follows Power.
    private static string Game(string rules) => $$"""
        {
          "width": 3, "height": 1, "startingPosition": 0, "modules": ["variables"],
          "players": [{"id": -1, "role": "South"}, {"id": -2, "role": "North"}],
          "variables": [
            {"id": 1, "name": "Seen", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 2, "name": "Changes", "type": 0, "scope": 0, "initialValue": "0"},
            {"id": 10, "name": "Power", "type": 0, "scope": 3, "initialValue": "this.Rank",
             "visibility": {"audiences": [0]} },
            {"id": 11, "name": "Double", "type": 0, "scope": 3, "initialValue": "this.Power * 2"}
          ],
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 9, "suit": 1}, {"value": 3, "suit": 4}],
          "rules": [{{rules}}]
        }
        """;

    /// <summary>When cards land on the pile, each of them gets 10 more Power.</summary>
    private const string PowerUpOnThePile = """
        {"description": "Power up what lands on the pile",
         "triggers": [{"id": 1, "parameters": [{"id": 2, "value": "1"}, {"id": 0, "value": "0"}]}],
         "actions": [{"id": 6, "parameters": [{"id": 12, "value": "10"}, {"id": 9, "value": "this.Power + 10"}, {"id": 5, "value": "moved"}]}],
         "rules": []}
        """;

    private static void Run(TestGame game, int id, params (int Id, string Value)[] parameters) =>
        game.Room.RuleService.ProcessActions(new List<Action>
        {
            new() { Id = id, Parameters = parameters.Select(p => new Parameter { Id = p.Id, Value = p.Value }).ToList() },
        });

    private static void Move(TestGame game, int from, int to, int count) => Run(game, 2, (1, from.ToString()), (2, to.ToString()), (0, count.ToString()));

    private static Card CardOfRank(TestGame game, int rank) => game.Room.Grid.SelectMany(g => g.Cards).First(c => c.FaceValue == rank);

    private static string Value(TestGame game, Card card, string variable) => game.Room.CardValues.Get(card, game.Var(variable));

    private static List<GameCheck> Check(string rules) => GameChecker.Check(
        JsonSerializer.Deserialize<global::CreateGame>(Game(rules), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);

    [Fact]
    public void Set_Variable_changes_a_card_variable_on_the_cards_that_moved()
    {
        var game = new TestGame(Game(PowerUpOnThePile));
        Move(game, 0, 1, 1);
        var moved = Assert.Single(game.Room.Grid[1].Cards);
        var rank = moved.FaceValue;

        Assert.Equal((rank + 10).ToString(), Value(game, moved, "Power"));
        // A formula fills in the start values only (PO, 2026-12-19): Double keeps its start value
        Assert.Equal((rank * 2).ToString(), Value(game, moved, "Double"));
        foreach (var other in game.Room.Grid[0].Cards)
            Assert.Equal(other.FaceValue.ToString(), Value(game, other, "Power"));
        Assert.Contains($"Power: {rank + 10}", moved.Info); // players read it on the card

        // The value goes with the card
        Move(game, 1, 2, 1);
        Assert.Equal((rank + 10).ToString(), Value(game, moved, "Power"));
    }

    [Fact]
    public void Add_To_Variable_adds_on_the_cards_of_a_cell_that_match()
    {
        var game = new TestGame(Game(""));
        Run(game, 7, (12, "10"), (9, "this.Rank"), (5, "0"), (23, "this.Suit = Hearts"));
        Assert.Equal("10", Value(game, CardOfRank(game, 5), "Power"));
        Assert.Equal("18", Value(game, CardOfRank(game, 9), "Power"));
        Assert.Equal("3", Value(game, CardOfRank(game, 3), "Power")); // a Spade: left as it was
    }

    [Fact]
    public void Reset_Card_Variables_gives_the_cards_their_own_values_back()
    {
        var game = new TestGame(Game(""));
        Run(game, 6, (12, "10"), (9, "20"), (5, "0"));
        Run(game, 6, (12, "11"), (9, "1"), (5, "0"));
        Run(game, 16, (5, "0"), (12, "11")); // one variable
        Assert.Equal("20", Value(game, CardOfRank(game, 9), "Power"));
        Assert.Equal("18", Value(game, CardOfRank(game, 9), "Double")); // its start value back

        Run(game, 16, (5, "0"), (23, "this.Rank = 9")); // every variable, one card
        Assert.Equal("9", Value(game, CardOfRank(game, 9), "Power"));
        Assert.Equal("20", Value(game, CardOfRank(game, 5), "Power"));
    }

    [Fact]
    public void A_Variable_trigger_on_a_card_variable_runs_once_for_each_card_that_changed()
    {
        var game = new TestGame(Game("""
            {"description": "Power changed",
             "triggers": [{"id": 7, "parameters": [{"id": 19, "value": "10"}, {"id": 11, "value": "2"}]}],
             "actions": [
               {"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]},
               {"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "changed.Rank"}]}
             ], "rules": []}
            """));
        Run(game, 6, (12, "10"), (9, "50"), (5, "0"), (23, "this.Suit = Hearts"));
        Assert.Equal("2", game.Shown("Changes"));

        Run(game, 6, (12, "10"), (9, "50"), (5, "0"), (23, "this.Rank = 9")); // the same value again: no change
        Assert.Equal("2", game.Shown("Changes"));

        Run(game, 16, (5, "0"), (23, "this.Rank = 9")); // a reset is a change
        Assert.Equal("3", game.Shown("Changes"));
        Assert.Equal("9", game.Shown("Seen"));
    }

    // v0.54: "before" was read with the values the cards have now, so a condition on them never became true and the game
    // got stuck ("both players turned two cards", counted on the cards)
    [Fact]
    public void A_condition_that_reads_what_a_rule_set_on_cards_becomes_true()
    {
        var game = new TestGame(Game(PowerUpOnThePile + """
            , {"description": "A strong card lies there", "triggers": [{"id": 8, "parameters": [{"id": 13, "value": "total(c => c.Power, 1) >= 10"}]}],
               "actions": [{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]}], "rules": []}
            """));
        Move(game, 0, 1, 1);
        Assert.Equal("1", game.Shown("Seen"));
        Move(game, 0, 1, 1); // still true: it does not become true again
        Assert.Equal("1", game.Shown("Seen"));
    }

    [Fact]
    public void Counting_cards_by_what_a_rule_set_on_them_sees_the_change()
    {
        // the older "how many cards" trigger, with a filter on the card variable (10 = Power)
        var game = new TestGame(Game(PowerUpOnThePile + """
            , {"description": "A strong card lies there", "triggers": [{"id": 2, "parameters": [{"id": 3, "value": "1"}, {"id": 12, "value": "(,v10,2,12,)"}, {"id": 6, "value": "0"}, {"id": 11, "value": "0"}]}],
               "actions": [{"id": 7, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}]}], "rules": []}
            """));
        Move(game, 0, 1, 1);
        Assert.Equal("1", game.Shown("Seen"));
    }

    [Fact]
    public void On_change_on_a_card_variable_compares_each_card()
    {
        var game = new TestGame(Game("""
            {"description": "Strong card",
             "triggers": [{"id": 7, "parameters": [{"id": 19, "value": "10"}, {"id": 6, "value": "this.Rank + 5"}]}],
             "actions": [{"id": 7, "parameters": [{"id": 12, "value": "2"}, {"id": 9, "value": "1"}]}], "rules": []}
            """));
        Run(game, 6, (12, "10"), (9, "12"), (5, "0")); // 12 > 5+5 and 12 > 3+5, not 12 > 9+5
        Assert.Equal("2", game.Shown("Changes"));
    }

    [Fact]
    public void The_checker_wants_the_cards_and_refuses_card_variables_elsewhere()
    {
        var noCards = Check("""
            {"description": "Where?", "triggers": [{"id": 0, "parameters": []}],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "10"}, {"id": 9, "value": "1"}]}], "rules": []}
            """);
        Assert.Contains(noCards, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("say on which cards"));

        var fine = Check(PowerUpOnThePile);
        Assert.True(fine.All(c => c.Severity != CheckSeverityEnum.Error), string.Join(" | ", fine.Where(c => c.Severity == CheckSeverityEnum.Error).Select(c => c.Message)));

        var mixed = Check("""
            {"description": "Mixed up", "triggers": [{"id": 0, "parameters": []}],
             "actions": [{"id": 6, "parameters": [{"id": 12, "value": "1"}, {"id": 9, "value": "1"}, {"id": 5, "value": "0"}]}], "rules": []}
            """);
        Assert.Contains(mixed, c => c.Severity == CheckSeverityEnum.Warning && c.Message.Contains("used only for card variables"));

        var advance = Check("""
            {"description": "Advance a card value", "triggers": [{"id": 0, "parameters": []}],
             "actions": [{"id": 8, "parameters": [{"id": 12, "value": "10"}]}], "rules": []}
            """);
        Assert.Contains(advance, c => c.Severity == CheckSeverityEnum.Error && c.Message.Contains("Only Set Variable and Add To Variable change card variables"));
    }

    [Fact]
    public void A_new_game_starts_with_the_cards_own_values()
    {
        var game = new TestGame(Game(""));
        Run(game, 6, (12, "10"), (9, "99"), (5, "0"));
        var card = CardOfRank(game, 9);
        Assert.Equal("99", Value(game, card, "Power"));
        game.Room.ResetVariables();
        Assert.Equal("9", Value(game, card, "Power"));
    }
}

using System.Text.Json;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Tests.Simulation;

/// <summary>
/// Crown &amp; Sabotage, the Vault: a player of the team that has it takes one of its four cards for one of their own, each asked
/// for with big cards. The other team sees backs all the time.
/// </summary>
public class CrownVaultTests
{
    private const int Swap = -12, Keep = -10, Hand = 43;
    private static readonly int[] Vault = { 16, 18, 30, 32 };

    /// <summary>Round 1: Gold (seats 1 and 3) has the Vault. A person sits on every seat.</summary>
    private static Room AtTheVault()
    {
        var file = File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), "crown-sabotage.json"));
        var room = new Room("crown");
        for (var seat = 1; seat <= 4; seat++) room.AddUser(new User("user" + seat, seat == 1, "User " + seat));
        room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(file, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        for (var seat = 1; seat <= 4; seat++) room.AssignPlayerToUser("user" + seat, -seat);
        room.RuleService.FireTriggerIfFound(0);
        room.Started = true;
        foreach (var (button, seat) in new[] { (-1, 2), (-5, 3), (-5, 4), (-5, 1), (-6, 2) }) Press(room, button, seat); // seat 2 bids 15, the others pass, trump is Spades
        Assert.All(Vault, cell => Assert.Single(room.Grid[cell].Cards));
        return room;
    }

    private static void Press(Room room, int button, int seat)
    {
        Assert.Contains(room.ManualTriggers, b => b.Id == button && room.IsManualTriggerAvailable(b, -seat));
        room.RuleService.FireTriggerIfFound(button, "user" + seat);
    }

    private static bool MaySwap(Room room, int seat) => room.IsManualTriggerAvailable(room.ManualTriggers.Single(b => b.Id == Swap), -seat);
    private static bool[] Faces(Room room, int seat) => CardChoice.View(room, room.RuleService.Asking!, -seat)!.Select(c => c.Card.IsFaceUp).ToArray();
    private static bool Sees(Room room, int seat, int card, int cell) => room.CanSee(room.Grid[cell].Cards.Single(c => c.Id == card), room.Grid[cell], -seat);

    [Fact]
    public void The_two_cards_change_places_and_only_the_team_sees_what_was_given()
    {
        var room = AtTheVault();
        Assert.Equal(new[] { true, false, true, false }, new[] { 1, 2, 3, 4 }.Select(seat => MaySwap(room, seat)));
        int taken = room.Grid[18].Cards[0].Id, given = room.Grid[Hand].Cards[4].Id;

        Press(room, Swap, 1);
        Assert.Equal(new[] { true, true, true, true }, Faces(room, 1));
        Assert.Equal(new[] { false, false, false, false }, Faces(room, 2));
        Assert.Null(room.RuleService.Answer(-1, "2"));
        Assert.Equal(9, Faces(room, 1).Length); // the hand
        Assert.All(Faces(room, 1), Assert.True);
        Assert.All(Faces(room, 2), Assert.False);
        Assert.Null(room.RuleService.Answer(-1, "5"));

        Assert.False(room.IsAsking);
        Assert.Equal((taken, given), (room.Grid[Hand].Cards[4].Id, room.Grid[18].Cards.Single().Id));
        Assert.Equal(new[] { true, false, false, false }, new[] { 1, 2, 3, 4 }.Select(seat => Sees(room, seat, taken, Hand)));
        Assert.Equal(new[] { true, false, true, false }, new[] { 1, 2, 3, 4 }.Select(seat => Sees(room, seat, given, 18)));
        Assert.Equal((false, true), (MaySwap(room, 1), MaySwap(room, 3)));

        Press(room, Keep, 3); // both are done: the rest burns, the bidder leads
        Assert.All(Vault, cell => Assert.Empty(room.Grid[cell].Cards));
        Assert.Equal(4, room.Grid[6].Cards.Count);
        Assert.All(new[] { 43, 13, 1, 7 }, hand => Assert.Equal(9, room.Grid[hand].Cards.Count));
    }

    [Fact]
    public void Back_leads_to_the_cards_of_the_Vault_and_then_to_the_table_as_it_was()
    {
        var room = AtTheVault();
        var before = room.Grid.Select(cell => string.Join(",", cell.Cards.Select(c => c.Id))).ToList();
        Press(room, Swap, 1);
        Assert.Equal(new[] { true, false, false, false }, new[] { 1, 2, 3, 4 }.Select(seat => room.RuleService.MayGoBack(-seat)));
        Assert.Null(room.RuleService.Answer(-1, "3"));
        Assert.True(room.RuleService.MayGoBack(-1));
        Assert.Null(room.RuleService.GoBack(-1));
        Assert.Equal(new[] { true, true, true, true }, Faces(room, 1));
        Assert.Null(room.RuleService.GoBack(-1));

        Assert.False(room.IsAsking);
        Assert.Equal(before, room.Grid.Select(cell => string.Join(",", cell.Cards.Select(c => c.Id))));
        Assert.Equal((true, true), (MaySwap(room, 1), MaySwap(room, 3)));
        Press(room, Keep, 1); // now they keep it after all
        Assert.Equal((false, true), (MaySwap(room, 1), MaySwap(room, 3)));
        Press(room, Keep, 3);
        Assert.All(Vault, cell => Assert.Empty(room.Grid[cell].Cards));
    }

    /// <summary>A bot that doesn't think takes what is proposed: the best card of the Vault for the worst of the hand, trumps above all.</summary>
    [Fact]
    public void What_is_proposed_is_a_good_swap()
    {
        var room = AtTheVault();
        Press(room, Swap, 3);
        for (var question = 0; question < 2; question++)
        {
            var asked = room.RuleService.Asking!;
            int Worth(OfferedCard card) => room.Grid[card.Cell].Cards.Where(c => c.Id == card.CardId).Select(c => (c.FaceValue == 1 ? 14 : c.FaceValue) + (c.Suit == 4 ? 20 : 0)).Single();
            var worths = asked.Cards!.Select(Worth).ToList();
            Assert.Equal(question == 0 ? worths.Max() : worths.Min(), worths[int.Parse(asked.Defaults[-3]) - 1]);
            Assert.Null(room.RuleService.Answer(-3, asked.Defaults[-3]));
        }
    }
}

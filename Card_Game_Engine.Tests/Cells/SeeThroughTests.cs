using System.Text.Json;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Classes.Actions;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;

namespace Card_Game_Engine.Tests.Cells;

/// <summary>v0.61: a card with nothing behind it on a pile shows the card under it, to those who may see that one.</summary>
public class SeeThroughTests
{
    private const string Svg = "data:image/svg+xml;base64,PHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciLz4=";

    /// <summary>Everything lies in cell 2 at first; the tests lay it out. 0 and 1 are open piles, 3 is one nobody sees into.</summary>
    private const string Game = """
        {"name": "Glass", "width": 4, "height": 1, "startingPosition": 2, "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
         "startingDeck": [{"value": 1, "suit": 5, "name": "Square", "face": "pic:square"}, {"value": 2, "suit": 5, "name": "Rook", "face": "pic:rook", "behind": "none"},
                          {"value": 3, "suit": 5, "name": "Coin", "face": "pic:rook", "behind": "none"}, {"value": 4, "suit": 5, "name": "Poison", "face": "", "behind": "none"},
                          {"value": 5, "suit": 5, "name": "Slow", "face": "", "behind": "none"}, {"value": 6, "suit": 5, "name": "Plain", "face": ""}],
         "grid": {"0": {"visibility": 2}, "1": {"visibility": 2}, "2": {"visibility": 3}, "3": {"visibility": 3}},
         "pictures": {"items": {"square": "SVG", "rook": "SVG"}BACK}}
        """;

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>The named cards on cell 0, the last one on top.</summary>
    private static Room TableWithBacks(string back, params string[] cards)
    {
        var game = new TestGame(Game.Replace("BACK", back).Replace("SVG", Svg));
        foreach (var user in new[] { "ann", "ben", "watcher" }) game.Room.AddUser(new User(user, user == "ann", user));
        game.Room.AssignPlayerToUser("ann", game.Room.Players[0].Id);
        game.Room.AssignPlayerToUser("ben", game.Room.Players[1].Id);
        foreach (var name in cards) game.Place(name, 0);
        return game.Room;
    }

    private static Room Table(params string[] cards) => TableWithBacks("", cards);

    /// <summary>What somebody sees of cell 0, from the top down.</summary>
    private static string[] Seen(Room room, string viewer = "ann")
    {
        var cell = room.GetTransferGrid(viewer)[0];
        return new[] { cell.TopCard! }.Concat(cell.Under ?? new()).Select(card => card.Name).ToArray();
    }

    [Theory]
    [InlineData("Square,Rook", "Rook,Square")]
    [InlineData("Plain,Square,Coin,Rook", "Rook,Coin,Square")] // (down to the first one that hides the rest)
    [InlineData("Rook,Square", "Square")]
    [InlineData("Coin,Rook", "Rook,Coin")]
    [InlineData("Rook", "Rook")]
    [InlineData("Square,Poison", "Poison,Square")]
    [InlineData("Slow,Poison", "Poison")] // two names on each other: neither could be read
    [InlineData("Plain,Poison", "Poison")]
    [InlineData("Plain,Rook,Poison", "Poison,Rook")]
    [InlineData("Plain,Rook", "Rook,Plain")]
    public void A_card_with_nothing_behind_it_shows_the_one_under_it(string laid, string seen)
    {
        var room = Table(laid.Split(','));
        foreach (var viewer in new[] { "ann", "ben", "watcher" }) Assert.Equal(seen.Split(','), Seen(room, viewer));
    }

    [Fact]
    public void Nothing_more_is_sent_where_nothing_shows_through()
    {
        var told = JsonSerializer.Serialize(Table("Rook", "Square").GetTransferGrid("ann")[0], Web);
        Assert.DoesNotContain("under", told);
        Assert.DoesNotContain("Rook", told);
    }

    [Fact]
    public void A_face_down_card_under_it_is_only_a_back()
    {
        var room = Table("Square", "Rook");
        room.Grid[0].Cards[1].Visibility = CardVisibilityEnum.Hidden;
        var under = room.GetTransferGrid("ann")[0].Under!.Single();
        Assert.False(under.IsFaceUp);
        Assert.Equal((0, "", null), (under.Id, under.Face, under.Behind));
        Assert.DoesNotContain("Square", JsonSerializer.Serialize(room.GetTransferGrid("ann"), Web));
    }

    [Fact]
    public void Who_sees_the_back_of_the_top_card_sees_nothing_under_it()
    {
        var room = Table("Square", "Rook");
        var rook = room.Grid[0].Cards[0];
        (rook.Visibility, rook.VisibleTo) = (CardVisibilityEnum.Specific, new List<int> { room.Players[0].Id });
        Assert.Equal(new[] { "Rook", "Square" }, Seen(room, "ann"));
        foreach (var viewer in new[] { "ben", "watcher" })
        {
            Assert.Equal(new[] { "Face-down card" }, Seen(room, viewer));
            Assert.DoesNotContain("Square", JsonSerializer.Serialize(room.GetTransferGrid(viewer), Web));
        }

        // the same for what bots remember, and for the guards of an answer that may be taken back
        var memory = new SeatMemory(room);
        var (square, players) = (room.Grid[0].Cards[1], room.Players);
        Assert.True(memory.Knows(players[0].Id, square.Id));
        Assert.False(memory.Knows(players[1].Id, square.Id));
        Assert.Contains((players[0].Id, square.Id), WayBack.FacesOn(room));
        Assert.DoesNotContain((players[1].Id, square.Id), WayBack.FacesOn(room));
        var (seers, spectators) = room.ShownTo(square, room.Grid[0], 1);
        Assert.Equal(new[] { players[0].Id }, seers);
        Assert.False(spectators);
    }

    [Fact]
    public void Where_nobody_sees_backs_a_face_down_card_hides_nothing()
    {
        var room = TableWithBacks(", \"back\": \"none\"", "Square", "Plain");
        room.Grid[0].Cards[0].Visibility = CardVisibilityEnum.Hidden;
        Assert.Equal(new[] { "Face-down card", "Square" }, Seen(room));
        Assert.DoesNotContain("Plain", JsonSerializer.Serialize(room.GetTransferGrid("ann"), Web));

        // A back that is a picture hides it, also one with nothing behind it: a player may have picked another one
        room = TableWithBacks(", \"back\": \"rook\", \"backBehind\": \"none\"", "Square", "Plain");
        room.Grid[0].Cards[0].Visibility = CardVisibilityEnum.Hidden;
        Assert.Equal(new[] { "Face-down card" }, Seen(room));
    }

    [Fact]
    public void Of_face_down_cards_without_a_back_only_those_over_a_card_that_is_seen_are_sent()
    {
        var room = TableWithBacks(", \"back\": \"none\"", "Coin", "Square", "Plain", "Rook");
        var cell = room.Grid[0];
        foreach (var card in cell.Cards) card.Visibility = CardVisibilityEnum.Hidden;
        Assert.Equal(new[] { "Face-down card" }, Seen(room)); // (nothing of them can be seen: as before)

        cell.Cards[0].Visibility = CardVisibilityEnum.Visible;
        Assert.Equal(new[] { "Rook" }, Seen(room));
        cell.Cards[2].Visibility = CardVisibilityEnum.Visible;
        Assert.Equal(new[] { "Rook", "Face-down card", "Square" }, Seen(room));
    }

    [Fact]
    public void A_high_pile_is_not_sent_whole()
    {
        var room = Table("Square");
        for (var i = 0; i < 20; i++) room.Grid[0].Cards.Insert(0, new Card(100 + i, 2, 5, "Glass " + i) { Face = "pic:rook", Behind = "none" });
        Assert.Equal(SeeThrough.Most, Seen(room).Length);
    }

    [Fact]
    public void The_cards_of_a_spread_out_cell_are_told_as_before()
    {
        var room = Table("Square", "Rook");
        room.Grid[0].Layout = CellLayoutEnum.Fan;
        var cell = room.GetTransferGrid("ann")[0];
        Assert.Null(cell.Under);
        Assert.Equal(new[] { "Rook", "Square" }, cell.Cards!.Select(c => c.Name));
    }

    [Fact]
    public void A_step_shows_what_comes_to_light_and_what_is_covered()
    {
        var room = Table("Square", "Rook");
        void Move(int from, int to, int count = 1) => new Card_Game_Engine.Functions.ActionFunctions(room).MoveCards(new MoveCardAction(from, null, to, null, count, VisibilityOptionEnum.Cell));

        room.PendingMotions.Clear();
        Move(0, 1);
        Assert.Null(room.PendingMotions.Single().Landed); // one card on an empty cell: nothing under it to tell of
        Assert.Equal(new[] { "Square" }, Seen(room));
        room.PendingMotions.Clear();
        Move(1, 0);
        Assert.Equal(new[] { "Rook", "Square" }, Seen(room));

        // Two at once: the one that lands under the other is seen through it, so it flies with its face
        room.PendingMotions.Clear();
        Move(0, 1, 2);
        var landed = room.PendingMotions.Single().Landed!;
        Assert.Equal(new[] { "Square", "Rook" }, landed.Select(l => l.Card.Name));
        Assert.All(landed, l => Assert.True(l.SeenBySpectators && l.SeenBy.Count == 2));
    }

    [Theory]
    [InlineData("Square,Rook", 1, "Coin")] // between the piece and its square: seen through the piece
    [InlineData("Square,Rook", 0, null)] // on top: it is the move's own card
    [InlineData("Rook,Square", 1, null)] // under a card that hides it
    public void One_card_laid_into_a_pile_is_told_to_who_sees_it_there(string laid, int place, string? told)
    {
        var room = Table(laid.Split(','));
        new Card_Game_Engine.Functions.ActionFunctions(room).MoveCards(new MoveCardAction(2, null, 1, null, 1, VisibilityOptionEnum.Cell) { CardId = room.Grid[2].Cards.Single(c => c.Name == "Coin").Id });
        room.PendingMotions.Clear();
        new Card_Game_Engine.Functions.ActionFunctions(room).MoveCards(new MoveCardAction(1, null, 0, null, 1, VisibilityOptionEnum.Cell) { Place = place });
        Assert.Equal(told, room.PendingMotions.Single().Landed?.Single().Card.Name);
    }

    [Fact]
    public void A_cell_that_changes_under_its_top_card_looks_different()
    {
        CardTransfer Card(int id) => new(id, 1, 5, "Card " + id, true);
        CellCards Cell(params int[] under) => new(0, Card(1), null, 3) { Under = under.Length == 0 ? null : under.Select(Card).ToList() };
        Assert.True(Cell(2).LooksLike(Cell(2)));
        Assert.False(Cell(2).LooksLike(Cell(3)));
        Assert.False(Cell(2).LooksLike(Cell()));
        Assert.Equal(new[] { 1, 2 }, Cell(2).Seen.Select(c => c.Id));
    }
}

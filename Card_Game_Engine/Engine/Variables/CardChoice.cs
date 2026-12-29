using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Variables;

/// <summary>One card of a question that asks for a card, and the cell it lies in. Named by its number in the list (from 1), never by which card it is.</summary>
public readonly record struct OfferedCard(int CardId, int Cell);

/// <summary>A card to choose as one viewer sees it: where it lies on the board (Place null: not told, or it isn't seen there), and its face or a card back.</summary>
public sealed record OfferedCardView(int Cell, int? Place, CardTransfer Card);

/// <summary>
/// v0.59: Ask with cards, "choose one": the same question as any other, answered with a card of a list. The one place that
/// knows what its answers are (the browser, bots, Simulate and the checks on an answer all come here).
/// </summary>
public static class CardChoice
{
    /// <summary>What the asked player's screen shows: the cards themselves (<see cref="View"/>), so no list of names.</summary>
    /// <remarks>The default isn't sent: a formula may have found it by what the player doesn't see.</remarks>
    public static AskField Field(VariableDefinition def) => new() { VariableId = def.Id, Name = def.Shown, Kind = "cards", Value = "" };

    /// <summary>The answers there are: "1", "2", ... in the order the cards are shown.</summary>
    public static List<string> Values(Question question) =>
        Enumerable.Range(1, question.Cards!.Count).Select(n => n.ToString()).ToList();

    /// <summary>The value to store for an answer: that card. Throws ArgumentException when it is none of them.</summary>
    public static string Check(Question question, string? text)
    {
        if (!int.TryParse(text?.Trim(), out var n) || n < 1 || n > question.Cards!.Count) throw new ArgumentException("Choose one of the cards.");
        var card = question.Cards[n - 1];
        return CardLists.Store(new[] { new PickedCard(card.CardId, card.Cell) });
    }

    /// <summary>v0.60: the value for somebody who gives no answer: their default, or while that card doesn't lie there any more the first that does.</summary>
    public static string Nearest(Room room, Question question, string wanted)
    {
        bool There(OfferedCard offered) => room.Grid[offered.Cell].Cards.Any(c => c.Id == offered.CardId);
        var at = int.TryParse(wanted, out var n) && n >= 1 && n <= question.Cards!.Count && There(question.Cards[n - 1]) ? n - 1 : question.Cards!.FindIndex(There);
        return at < 0 ? "" : Check(question, (at + 1).ToString());
    }

    /// <summary>
    /// The cards as a viewer (null = a spectator) may see them: face up for whoever sees them where they lie and for those the
    /// rule shows them to. Who chooses from a pile that lies face up looks through it; the others see its top card, as always.
    /// </summary>
    public static List<OfferedCardView>? View(Room room, Question question, int? viewer)
    {
        if (question.Cards == null) return null;
        var views = new List<OfferedCardView>();
        foreach (var offered in question.Cards)
        {
            var cell = room.Grid[offered.Cell];
            var place = cell.Cards.FindIndex(c => c.Id == offered.CardId);
            if (place < 0) continue;
            var sees = Sees(room, question, cell, place, viewer);
            room.CardShows?.Refresh(cell.Cards[place], cell);
            views.Add(new OfferedCardView(cell.Id, place < room.ShownPlaces(cell, viewer) && (sees || question.CardsTold) ? place : null,
                sees ? CardTransfer.Of(cell.Cards[place]) : CardTransfer.FaceDown()));
        }

        return views;
    }

    /// <summary>Whoever sees a card of the question knows it from then on (the bots too).</summary>
    public static void Learn(Room room, Question question)
    {
        if (room.Memory is not { } memory) return;
        foreach (var offered in question.Cards!)
        {
            var cell = room.Grid[offered.Cell];
            var place = cell.Cards.FindIndex(c => c.Id == offered.CardId);
            if (place >= 0) memory.Learn(offered.CardId, room.Players.Where(p => Sees(room, question, cell, place, p.Id)).Select(p => p.Id));
        }
    }

    /// <summary>Which player sees which of the cards for this question.</summary>
    public static IEnumerable<(int Player, int Card)> ShownTo(Room room, Question question) => question.Cards!.SelectMany(offered =>
    {
        var cell = room.Grid[offered.Cell];
        var place = cell.Cards.FindIndex(c => c.Id == offered.CardId);
        return place < 0 ? Array.Empty<(int, int)>() : room.Players.Where(p => Sees(room, question, cell, place, p.Id)).Select(p => (p.Id, offered.CardId));
    });

    private static bool Sees(Room room, Question question, GridItem cell, int place, int? viewer) =>
        viewer is { } me && question.FacesFor.Contains(me) ||
        room.CanSee(cell.Cards[place], cell, viewer) && (place < room.ShownPlaces(cell, viewer) || viewer is { } who && question.Waiting.Contains(who));
}

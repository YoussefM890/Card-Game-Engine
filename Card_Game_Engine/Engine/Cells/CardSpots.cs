using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Cells;

/// <summary>
/// Where a card lies in its cell: how far along the room it has there, 0 to 1 from the left and from the top. Every screen
/// works out its own pixels from it (the page's cell-layouts.ts), so that the whole card is inside the cell.
/// </summary>
public readonly record struct CardSpot(double X, double Y);

/// <summary>
/// v0.61: where the cards of a messy pile lie whose last card lies anywhere (<see cref="CellLastCardEnum.Anywhere"/>). The
/// room keeps it, so all players, watchers and reloads see the same spots, and an undo brings them back. A card gets a new
/// spot each time it becomes the last one, and stays there while others come to lie on it.
/// No rule reads the spots, they are not drawn from the game's own random numbers (a game played again from the same seed
/// stays the same), and they tell nothing about a card nobody may see: they are thrown, never worked out from the card,
/// and a pile that is put in another order gets all of them anew (Room.ThrowAnew).
/// </summary>
public sealed class CardSpots
{
    private Dictionary<int, CardSpot> _at = new();
    private int? _last;

    public CardSpot? Of(int cardId) => _at.TryGetValue(cardId, out var spot) ? spot : null;

    /// <summary>The cell's cards as they are now, from the top down: the last one gets a new spot if it wasn't the last one before.</summary>
    public void Lay(IReadOnlyList<Card> cards)
    {
        if (cards.Count == 0)
        {
            Forget();
            return;
        }

        foreach (var card in cards) _at.TryAdd(card.Id, Thrown());
        if (_at.Count > cards.Count) // some have left
        {
            var here = cards.Select(card => card.Id).ToHashSet();
            foreach (var gone in _at.Keys.Where(id => !here.Contains(id)).ToList()) _at.Remove(gone);
        }

        if (_last == cards[0].Id) return;
        _last = cards[0].Id;
        _at[cards[0].Id] = Thrown();
    }

    /// <summary>Nobody can tell any more where which card lay: all of them get new spots.</summary>
    public void Forget()
    {
        _at.Clear();
        _last = null;
    }

    public CardSpots Copy() => new() { _at = new Dictionary<int, CardSpot>(_at), _last = _last };

    private static CardSpot Thrown() => new(Share(), Share());

    private static double Share() => Math.Round(Random.Shared.NextDouble(), 3);

    public static bool Same(CardSpots? a, CardSpots? b) =>
        ReferenceEquals(a, b) || (a != null && b != null && a._last == b._last && a._at.Count == b._at.Count &&
                                  a._at.All(one => b._at.TryGetValue(one.Key, out var spot) && spot == one.Value));
}

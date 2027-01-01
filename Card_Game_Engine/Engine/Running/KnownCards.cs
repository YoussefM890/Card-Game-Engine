using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Running;

/// <summary>A card by its number and suit, as the deck of a game has it.</summary>
public sealed record KnownCard(int Value, int Suit);

/// <summary>
/// v0.63: cards the app lays on top of the deck, so that what Sam tells in the tutorial comes out as he tells it. They come in
/// rounds: the first round's lie there when a game is set up and after its first shuffle, the next round's after the next shuffle,
/// and once they are all played every shuffle is a real one. (It always is; only these few are taken to the top after it.) Cards
/// by name instead of a seed: a rule of the player's that draws one more random number would make a seed give other cards.
/// Only at a table to practise at (<see cref="Room.Practice"/>), where nobody else ever plays: anywhere else it is refused.
/// </summary>
public sealed class KnownCards(Room room)
{
    /// <summary>More than this is no story any more.</summary>
    private const int Most = 60;

    private List<List<KnownCard>> _rounds = new();
    private int _deck;
    /// <summary>The round whose cards the next shuffle brings to the top.</summary>
    private int _next;

    /// <summary>Round by round, the first of each lies on top (none: the deck is as it comes). They stay until others are said.</summary>
    /// <returns>Why not, or null.</returns>
    public string? Say(IReadOnlyList<List<KnownCard>>? rounds)
    {
        if (!room.Practice || room.Users.Count > 1) return "Only a practice table has known cards.";
        var said = (rounds ?? Array.Empty<List<KnownCard>>()).Take(Most).Select(cards => (cards ?? new()).Take(Most).ToList()).ToList();
        if (said.Count == _rounds.Count && said.Zip(_rounds).All(pair => pair.First.SequenceEqual(pair.Second))) return null;
        _rounds = said;
        _next = 0;
        if (!room.Started) LayOnTop();
        return null;
    }

    /// <summary>A game was set up, its deck in this cell.</summary>
    public void SetUp(int deck)
    {
        _deck = deck;
        _next = 0;
        LayOnTop();
    }

    public void Shuffled(int cell)
    {
        if (cell != _deck) return;
        LayOnTop();
        _next++;
    }

    private void LayOnTop()
    {
        if (_rounds.ElementAtOrDefault(_next) is not { Count: > 0 } cards || room.Grid.ElementAtOrDefault(_deck) is not { } cell) return;
        var top = new List<Card>();
        foreach (var known in cards)
            if (cell.Cards.Find(c => c.FaceValue == known.Value && c.Suit == known.Suit && !top.Contains(c)) is { } card) top.Add(card);
        cell.Cards.RemoveAll(top.Contains);
        cell.Cards.InsertRange(0, top);
    }
}

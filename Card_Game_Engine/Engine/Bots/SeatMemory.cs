using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>
/// v0.58: which cards each seat knows, and that they lie in the cell they lie in now. It is what a person who pays
/// attention would know, and never more:
/// - a card the seat's board shows it (<see cref="Room.Shown"/>, what its browser is sent) is known;
/// - a card that goes face down is still known where it went, while the seat could see which card it was and where it went;
/// - when cards leave a cell and the seat can't tell which, it no longer knows any card there that isn't on show, unless
///   all that left went to one place and all that stayed is on show (a whole hand, a discard pile turned over).
/// Bots read it to guess fairly (<see cref="Guess"/>). Updated after every action; part of a saved state, so Undo and
/// the debugger's Step back keep it right.
/// </summary>
public sealed class SeatMemory
{
    /// <summary>One card: where it lies, which seats are shown it there and which seats know it lies there (a bit a seat).</summary>
    private struct Entry
    {
        public int Cell;
        public uint Shown;
        public uint Known;
    }

    private readonly Dictionary<int, int> _seatBit;
    private Entry[] _cards;

    /// <summary>v0.59: who chose which cards for a variable (its id and owner), and from which. Never changed in place: copies share them.</summary>
    private Dictionary<(int Variable, int Owner), Choice> _choices = new();

    private sealed record Choice(int By, string Value, IReadOnlyList<OfferedCard> From);

    public SeatMemory(Room room)
    {
        _seatBit = room.Players.Take(32).Select((p, i) => (p.Id, i)).ToDictionary(x => x.Id, x => x.i);
        _cards = Array.Empty<Entry>();
        Look(room);
    }

    private SeatMemory(SeatMemory other) => (_seatBit, _cards, _choices) = (other._seatBit, (Entry[])other._cards.Clone(), new(other._choices));

    public SeatMemory Copy() => new(this);

    /// <summary>Whether the seat knows this card lies where it lies.</summary>
    public bool Knows(int playerId, int cardId) =>
        cardId >= 0 && cardId < _cards.Length && _seatBit.TryGetValue(playerId, out var bit) && (_cards[cardId].Known & (1u << bit)) != 0;

    /// <summary>v0.59: these seats are shown the card where it lies (Show Animation, in front): from then on they know it.</summary>
    public void Learn(int cardId, IEnumerable<int> players)
    {
        if (cardId < 0 || cardId >= _cards.Length) return;
        foreach (var player in players)
            if (_seatBit.TryGetValue(player, out var bit)) _cards[cardId].Known |= 1u << bit;
    }

    /// <summary>v0.59: a player chose one of these cards for a variable.</summary>
    public void Chose(int variable, int owner, int by, string value, IEnumerable<OfferedCard> from) => _choices[(variable, owner)] = new(by, value, from.ToList());

    /// <summary>
    /// The cards a variable's value was chosen from, when somebody else than this seat chose it and nothing set it since: a seat
    /// that may not read the variable can tell no more than that it is one of them. Null: nobody chose it.
    /// </summary>
    public IReadOnlyList<OfferedCard>? ChosenFrom(int variable, int owner, string value, int seat) =>
        _choices.TryGetValue((variable, owner), out var choice) && choice.By != seat && choice.Value == value ? choice.From : null;

    /// <summary>Starts again from what every seat is shown now.</summary>
    private void Look(Room room)
    {
        _cards = Read(room);
        for (var i = 0; i < _cards.Length; i++) _cards[i].Known = _cards[i].Shown;
    }

    private Entry[] Read(Room room)
    {
        var most = 0;
        foreach (var cell in room.Grid)
        foreach (var card in cell.Cards)
            most = Math.Max(most, card.Id);
        var cards = new Entry[most + 1];
        for (var i = 0; i < cards.Length; i++) cards[i].Cell = -1;
        foreach (var cell in room.Grid)
        {
            // (of most piles the top card alone, the same for every seat; what shows through it is asked seat by seat)
            var places = room.MostPlaces(cell);
            for (var place = 0; place < cell.Cards.Count; place++)
            {
                var card = cell.Cards[place];
                uint seen = 0;
                if (place < places)
                    foreach (var (player, bit) in _seatBit)
                        if ((place == 0 || place < room.ShownPlaces(cell, player)) && room.CanSee(card, cell, player))
                            seen |= 1u << bit;
                cards[card.Id] = new Entry { Cell = cell.Id, Shown = seen };
            }
        }

        return cards;
    }

    /// <summary>An action has run: follow the cards it moved, seat by seat.</summary>
    public void Follow(Room room)
    {
        var now = Read(room);
        if (now.Length != _cards.Length)
        {
            _cards = now;
            for (var i = 0; i < _cards.Length; i++) _cards[i].Known = _cards[i].Shown;
            return;
        }

        // The cards that left each cell; most actions move few cards or none
        Dictionary<int, List<int>>? left = null;
        for (var id = 0; id < now.Length; id++)
        {
            now[id].Known = _cards[id].Known;
            if (_cards[id].Cell < 0 || _cards[id].Cell == now[id].Cell) continue;
            left ??= new();
            if (!left.TryGetValue(_cards[id].Cell, out var ids)) left[_cards[id].Cell] = ids = new();
            ids.Add(id);
        }

        if (left != null)
            foreach (var (cell, ids) in left)
            {
                var stayed = new List<int>();
                for (var id = 0; id < now.Length; id++)
                    if (_cards[id].Cell == cell && now[id].Cell == cell)
                        stayed.Add(id);
                foreach (var bit in _seatBit.Values) Follow(now, ids, stayed, 1u << bit);
            }

        for (var id = 0; id < now.Length; id++) now[id].Known |= now[id].Shown;
        _cards = now;
    }

    private void Follow(Entry[] now, List<int> left, List<int> stayed, uint seat)
    {
        // Cards on show when they left: which ones went is known; where to, only when they all went one way
        var seenTo = -1;
        var seenOneWay = true;
        var hiddenTo = -1;
        var hiddenOneWay = true;
        var hiddenLeft = false;
        foreach (var id in left)
        {
            if ((now[id].Shown & seat) != 0) continue; // on show where it landed: known
            if ((_cards[id].Shown & seat) != 0)
            {
                seenOneWay &= seenTo == -1 || seenTo == now[id].Cell;
                seenTo = now[id].Cell;
            }
            else
            {
                hiddenLeft = true;
                hiddenOneWay &= hiddenTo == -1 || hiddenTo == now[id].Cell;
                hiddenTo = now[id].Cell;
            }
        }

        if (!seenOneWay)
            foreach (var id in left)
                if ((_cards[id].Shown & seat) != 0)
                    now[id].Known &= ~seat;
        if (!hiddenLeft) return;

        var restOnShow = true;
        foreach (var id in stayed) restOnShow &= (now[id].Shown & seat) != 0;
        if (hiddenOneWay && restOnShow) return; // everything it remembered there went along

        foreach (var id in left)
            if ((_cards[id].Shown & seat) == 0)
                now[id].Known &= ~seat;
        foreach (var id in stayed) now[id].Known &= ~seat; // (those on show are known again right after)
    }
}

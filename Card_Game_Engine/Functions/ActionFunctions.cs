using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Looks;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Classes.Actions;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;

namespace Card_Game_Engine.Functions;

public class ActionFunctions
{
    private readonly Room _room;

    public ActionFunctions(Room room)
    {
        _room = room;
    }

    private List<GridItem> _grid => _room.Grid;
    private List<User> _users => _room.Users;
    private List<Player> _players => _room.Players;


    public void MoveCards(MoveCardAction action, string? userId = null)
    {
        // Handle moving cards
        List<int> fromPositions = action.FromPositions ?? new List<int> { action.FromPosition!.Value };
        List<int> toPositions = action.ToPositions ?? new List<int> { action.ToPosition!.Value };
        List<Card> movedCards = new();
        // Where each moved card came from, to report the moves for the board's animation.
        Dictionary<Card, int> origins = new(ReferenceEqualityComparer.Instance);
        // The place each moved card had in its source cell (0 = top) before anything left, so the board flies a
        // face-down card from the very place it was taken from.
        Dictionary<Card, int> places = new(ReferenceEqualityComparer.Instance);

        // v0.56: who saw each card where it lay, for a look that shows the cards on their way
        var shows = action.Look.Travels is MoveLooks.PicksUp or MoveLooks.ShownBig;
        Dictionary<Card, (HashSet<int> Seers, bool Spectators)> seen = new(ReferenceEqualityComparer.Instance);
        // (asked before any of them leaves: a card under a see-through one is seen as long as that lies on it)
        void Lies(GridItem cell, IEnumerable<Card> cards)
        {
            if (shows) foreach (var card in cards) seen[card] = _room.ShownTo(card, cell, cell.Cards.FindIndex(c => ReferenceEquals(c, card)));
        }

        // Get the player ID of the user who invoked this action (for Private visibility)
        int? currentPlayerId = userId != null ? _room.GetPlayerIdForUser(userId) : null;

        if (action.CardIds is { } cardIds)
        {
            // The cards of a pick: exactly those that still lie in this cell, in the order they were picked.
            var fromGridItem = _grid[fromPositions[0]];
            var untouched = fromGridItem.Cards.ToList();
            Lies(fromGridItem, untouched.Where(card => cardIds.Contains(card.Id)));
            foreach (var id in cardIds)
            {
                var card = fromGridItem.Cards.FirstOrDefault(c => c.Id == id);
                if (card == null) continue;
                places[card] = untouched.FindIndex(c => ReferenceEquals(c, card));
                fromGridItem.Cards.Remove(card);
                origins[card] = fromPositions[0];
                movedCards.Add(card);
            }

            fromPositions = new List<int> { fromPositions[0] };
        }
        else if (action.CardId is { } cardId)
        {
            // A hand move names its card (cells where any card may be taken): exactly that one moves.
            var fromGridItem = _grid[fromPositions[0]];
            var card = fromGridItem.Cards.FirstOrDefault(c => c.Id == cardId)
                       ?? throw new ArgumentException($"Card {cardId} is not at {fromPositions[0]}.");
            places[card] = fromGridItem.Cards.FindIndex(c => ReferenceEquals(c, card));
            Lies(fromGridItem, new[] { card });
            fromGridItem.Cards.Remove(card);
            origins[card] = fromPositions[0];
            movedCards.Add(card);
            fromPositions = new List<int> { fromPositions[0] };
        }
        else
        {
            foreach (var fromPosition in fromPositions)
            {
                var fromGridItem = _grid[fromPosition];
                int requestedCount = action.CardCount * toPositions.Count;
                int leave = Math.Min(Math.Max(action.Leave, 0), fromGridItem.Cards.Count);
                int availableCards = fromGridItem.Cards.Count - leave;
                // if card count is 0, move all cards
                int cardsToMove = requestedCount == 0
                    ? availableCards
                    : Math.Min(availableCards, requestedCount);
                if (cardsToMove < requestedCount)
                    Warn($"Only {cardsToMove} cards available to move from {fromPosition}, less than the requested {requestedCount}.");

                var candidates = fromGridItem.Cards.Skip(leave);
                if (action.Which is { } which)
                {
                    // Only the cards the condition picks, from the top down (decided before any card leaves).
                    candidates = candidates.Where(card => which(card, fromPosition)).ToList();
                    cardsToMove = requestedCount == 0 ? candidates.Count() : Math.Min(candidates.Count(), requestedCount);
                }

                var taken = candidates.Take(cardsToMove).ToList();
                var untouched = fromGridItem.Cards.ToList();
                Lies(fromGridItem, taken);
                foreach (var card in taken)
                {
                    places[card] = untouched.FindIndex(c => ReferenceEquals(c, card));
                    origins[card] = fromPosition;
                    fromGridItem.Cards.Remove(card);
                }
                movedCards.AddRange(taken);
            }
        }

        // Reverse the order to keep the entered positions order
        movedCards.Reverse();

        // v0.46: every card (count 0) to several cells deals them out evenly, in the cells' order (the first cells
        // get one more when they don't share out evenly), as anyone means by "deal all the cards to the hands".
        // Before, the first cell got them all.
        var dealOut = action.CardCount == 0 && toPositions.Count > 1 && action.CardIds == null && action.CardId == null;
        var cellsLeft = toPositions.Count;

        foreach (var toPosition in toPositions)
        {
            if (movedCards.Count == 0)
            {
                Warn($"No cards to move to {toPosition}.");
                continue;
            }

            var toGridItem = _grid[toPosition];
            int requestedCount = dealOut
                ? (movedCards.Count + cellsLeft - 1) / cellsLeft // this cell's fair part of what is left
                : action.CardCount * fromPositions.Count;
            cellsLeft--;
            int cardsToMove = requestedCount == 0
                ? movedCards.Count
                : Math.Min(movedCards.Count, requestedCount);

            if (cardsToMove < requestedCount)
                Warn($"Only {cardsToMove} cards available to move to position {toPosition} less than the requested {requestedCount}.");

            var cardsToInsert = movedCards.Take(cardsToMove).ToList();
            movedCards.RemoveRange(0, cardsToMove);

            foreach (var card in cardsToInsert)
            {
                SetVisibility(card, action.CardVisibility, toGridItem, currentPlayerId, action.VisibleTo,
                    action.VisibleToTeams);

                toGridItem.Cards.Insert(Math.Clamp(action.Place ?? 0, 0, toGridItem.Cards.Count), card);
            }

            // One motion per cell the cards came from, in the order they were placed. The card now on top is
            // noted with who could see it right now, so the board can show it flying face up to exactly them.
            var top = toGridItem.Cards.FirstOrDefault();
            var sources = action.AllFrom ?? cardsToInsert.Where(origins.ContainsKey).Select(c => origins[c]).Distinct().ToList();
            // The first card taken goes round and picks up the others (it lands last: the list was turned round)
            var picker = action.Look.Travels == MoveLooks.PicksUp && action.First ? cardsToInsert[^1] : null;
            foreach (var group in cardsToInsert.GroupBy(c => origins.TryGetValue(c, out var from) ? from : -1))
            {
                if (group.Key < 0 || group.Key == toPosition) continue;
                var landsOnTop = top != null && group.Contains(top);
                _room.PendingMotions.Add(new RecordedMotion
                {
                    Kind = CardMotionKindEnum.Move, Step = _room.MotionStep, From = group.Key, To = toPosition,
                    Count = group.Count(),
                    Flying = MotionTiming.Flying(group.Count(), _grid[group.Key].Layout, toGridItem.Layout),
                    Places = group.Select(c => places.TryGetValue(c, out var place) ? place : -1).ToList(),
                    TopCard = landsOnTop ? CardTransfer.Of(top!) : null,
                    SeenBy = landsOnTop ? _room.PlayersWhoSee(top!, toGridItem) : new(),
                    SeenBySpectators = landsOnTop && _room.CanSee(top!, toGridItem, null),
                    Landed = CellLayouts.ShowsSeveral(toGridItem.Layout)
                        ? group.Select(c => new LandedCard(CardTransfer.Of(c), _room.PlayersWhoSee(c, toGridItem),
                            _room.CanSee(c, toGridItem, null))).ToList()
                        // (v0.61: those that show through the ones they lie under fly with their faces too; the top one is the move's own card)
                        : _room.MostPlaces(toGridItem) > 1 && group.Any(c => !ReferenceEquals(c, toGridItem.Cards[0]))
                            ? group.Select(c => Landed(c, toGridItem)).ToList()
                            : null,
                    CardIds = group.Select(c => c.Id).ToList(),
                    Look = action.Look, Part = _room.MotionPart, Spread = CellLayouts.ShowsSeveral(_grid[group.Key].Layout),
                    OffPile = !CellLayouts.ShowsSeveral(_grid[group.Key].Layout) && _grid[group.Key].Cards.Count > 0,
                    Shown = shows ? group.Select(c => OnItsWay(c, seen[c], toGridItem, ReferenceEquals(c, picker) && sources.Any(id =>
                        id != group.Key && _room.SeesCell(_grid[id], null)))).ToList() : null,
                    Picker = picker != null && group.ToList().FindIndex(c => ReferenceEquals(c, picker)) is >= 0 and var nth ? nth : null,
                });
            }
        }
    }

    /// <summary>A line for the server's console; a try (Rehearsal) and a bot's pretend game say nothing, there are many of them.</summary>
    private void Warn(string text)
    {
        if (!_room.RuleService.OnlyToFirstMove && !_room.IsPretend) Console.WriteLine($"Warning: {text}");
    }

    /// <summary>v0.61: a card that landed on a pile, with who sees its face there: on top of it, or through what lies on it.</summary>
    private LandedCard Landed(Card card, GridItem pile)
    {
        var (seers, spectators) = _room.ShownTo(card, pile, pile.Cards.FindIndex(one => ReferenceEquals(one, card)));
        return new LandedCard(CardTransfer.Of(card), seers, spectators);
    }

    /// <summary>
    /// v0.56: a card on a way that shows it (it picks up the others, or is shown big), with who may see its face there:
    /// whoever saw it where it lay or sees it where it lands. The one that picks up the others is seen by everybody when it
    /// passes over a cell that is open to all (<paramref name="overOpen"/>), as a card played on the table is; never because
    /// two hands give together. Those it takes along are not.
    /// </summary>
    private LandedCard OnItsWay(Card card, (HashSet<int> Seers, bool Spectators) before, GridItem to, bool overOpen)
    {
        var seers = new HashSet<int>(before.Seers);
        seers.UnionWith(_room.PlayersWhoSee(card, to));
        var spectators = before.Spectators || _room.CanSee(card, to, null);
        if (overOpen)
        {
            seers.UnionWith(_players.Select(p => p.Id));
            spectators = true;
        }

        return new LandedCard(CardTransfer.Of(card), seers, spectators);
    }

    /// <summary>
    /// v0.56, Swap Cards: each card takes the other's place in its cell. The two lists are as long as each other; all of
    /// it is one step on the board, the cards passing each other.
    /// </summary>
    public void SwapCards(List<(Card Card, int Cell)> first, List<(Card Card, int Cell)> second, VisibilityOptionEnum visibility, int? mover,
        MoveLook? look = null)
    {
        var pairs = first.Zip(second).Where(pair => !ReferenceEquals(pair.First.Card, pair.Second.Card)).ToList();
        var motions = new List<(Card Card, int From, int To, int Place)>();
        foreach (var ((a, aCell), (b, bCell)) in pairs)
        {
            var aPlace = _grid[aCell].Cards.FindIndex(c => ReferenceEquals(c, a));
            var bPlace = _grid[bCell].Cards.FindIndex(c => ReferenceEquals(c, b));
            _grid[aCell].Cards[aPlace] = b;
            _grid[bCell].Cards[bPlace] = a;
            SetVisibility(a, visibility, _grid[bCell], mover, null, null);
            SetVisibility(b, visibility, _grid[aCell], mover, null, null);
            motions.Add((a, aCell, bCell, aPlace));
            motions.Add((b, bCell, aCell, bPlace));
        }

        foreach (var (card, from, to, place) in motions.Where(m => m.From != m.To))
        {
            var cell = _grid[to];
            var onTop = ReferenceEquals(cell.Cards[0], card);
            var seers = _room.PlayersWhoSee(card, cell);
            var spectators = _room.CanSee(card, cell, null);
            _room.PendingMotions.Add(new RecordedMotion
            {
                Kind = CardMotionKindEnum.Move, Step = _room.MotionStep, From = from, To = to, Count = 1, Flying = 1,
                Places = new() { place }, CardIds = new() { card.Id }, Swap = true, Part = _room.MotionPart,
                Look = look ?? MoveLook.Automatic,
                Spread = CellLayouts.ShowsSeveral(_grid[from].Layout),
                TopCard = onTop ? CardTransfer.Of(card) : null, SeenBy = onTop ? seers : new(), SeenBySpectators = onTop && spectators,
                Landed = CellLayouts.ShowsSeveral(cell.Layout) ? new() { new LandedCard(CardTransfer.Of(card), seers, spectators) } : null,
            });
        }
    }

    /// <summary>
    /// Sets who sees a card lying (or landing) in a cell: one of the visibility choices, or the listed players
    /// and teams, which win over the choice. Shared by Move Cards and Change Visibility.
    /// </summary>
    public void SetVisibility(Card card, VisibilityOptionEnum option, GridItem cell, int? currentPlayerId,
        List<int>? visibleTo, List<int>? visibleToTeams)
    {
        // Update card visibility based on the action
        switch (option)
        {
            case VisibilityOptionEnum.Keep:
                // A card that follows its cell takes the new cell's visibility, viewers included
                // (copying only the kind left "Specific" cards with nobody allowed to see them).
                if (card.Visibility == CardVisibilityEnum.Cell)
                {
                    card.Visibility = (CardVisibilityEnum)cell.Visibility;
                    card.VisibleTo = new List<int>(cell.VisibleTo);
                    card.VisibleToTeams = new List<int>(cell.VisibleToTeams);
                }

                break;
            case VisibilityOptionEnum.Cell:
                card.Visibility = (CardVisibilityEnum)cell.Visibility;
                card.VisibleTo = new List<int>(cell.VisibleTo);
                card.VisibleToTeams = new List<int>(cell.VisibleToTeams);
                break;
            case VisibilityOptionEnum.Visible:
                card.Visibility = CardVisibilityEnum.Visible;
                card.VisibleTo = new();
                card.VisibleToTeams = new();
                break;
            case VisibilityOptionEnum.Hidden:
                card.Visibility = CardVisibilityEnum.Hidden;
                card.VisibleTo = new();
                card.VisibleToTeams = new();
                break;
            case VisibilityOptionEnum.Private:
                card.Visibility = CardVisibilityEnum.Specific;
                card.VisibleTo = currentPlayerId.HasValue ? new() { currentPlayerId.Value } : new();
                card.VisibleToTeams = new();
                break;
            case VisibilityOptionEnum.MoversTeam:
                card.Visibility = CardVisibilityEnum.Specific;
                card.VisibleTo = currentPlayerId.HasValue ? new() { currentPlayerId.Value } : new();
                card.VisibleToTeams = currentPlayerId.HasValue && _room.GetTeamOf(currentPlayerId.Value) is { } team
                    ? new() { team }
                    : new();
                break;
        }

        // Explicit players/teams win over the visibility option.
        if (visibleTo != null || visibleToTeams != null)
        {
            card.Visibility = CardVisibilityEnum.Specific;
            card.VisibleTo = visibleTo ?? new();
            card.VisibleToTeams = visibleToTeams ?? new();
        }
    }

    public void ShuffleDeck(List<int> positions, MoveLook? look = null)
    {
        foreach (var position in positions)
        {
            var gridItem = _grid[position];
            var shuffledCards = _room.Chance.Shuffled(gridItem.Cards);
            gridItem.Cards.Clear();
            gridItem.Cards.AddRange(shuffledCards);
            _room.KnownCards.Shuffled(position);
            gridItem.Spots?.Forget(); // v0.61: a shuffled pile lies anew
            if (shuffledCards.Count > 1)
                _room.PendingMotions.Add(new RecordedMotion
                {
                    Kind = CardMotionKindEnum.Shuffle, Step = _room.MotionStep, From = position,
                    Count = shuffledCards.Count, Look = look ?? MoveLook.Automatic,
                });
        }
    }
}

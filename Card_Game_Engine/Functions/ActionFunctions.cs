using Card_Game_Engine.Engine.Cells;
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

        // Get the player ID of the user who invoked this action (for Private visibility)
        int? currentPlayerId = userId != null ? _room.GetPlayerIdForUser(userId) : null;

        if (action.CardIds is { } cardIds)
        {
            // The cards of a pick: exactly those that still lie in this cell, in the order they were picked.
            var fromGridItem = _grid[fromPositions[0]];
            var untouched = fromGridItem.Cards.ToList();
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
                {
                    Console.WriteLine(
                        $"Warning: Only {cardsToMove} cards available to move from {fromPosition}, less than the requested {requestedCount}.");
                }

                var candidates = fromGridItem.Cards.Skip(leave);
                if (action.Which is { } which)
                {
                    // Only the cards the condition picks, from the top down (decided before any card leaves).
                    candidates = candidates.Where(card => which(card, fromPosition)).ToList();
                    cardsToMove = requestedCount == 0 ? candidates.Count() : Math.Min(candidates.Count(), requestedCount);
                }

                var taken = candidates.Take(cardsToMove).ToList();
                var untouched = fromGridItem.Cards.ToList();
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
                Console.WriteLine($"Warning: No cards to move to {toPosition}.");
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
            {
                Console.WriteLine(
                    $"Warning: Only {cardsToMove} cards available to move to position {toPosition} less than the requested {requestedCount}.");
            }

            var cardsToInsert = movedCards.Take(cardsToMove).ToList();
            movedCards.RemoveRange(0, cardsToMove);

            foreach (var card in cardsToInsert)
            {
                SetVisibility(card, action.CardVisibility, toGridItem, currentPlayerId, action.VisibleTo,
                    action.VisibleToTeams);

                toGridItem.Cards.Insert(0, card);
            }

            // One motion per cell the cards came from, in the order they were placed. The card now on top is
            // noted with who could see it right now, so the board can show it flying face up to exactly them.
            var top = toGridItem.Cards.FirstOrDefault();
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
                        : null,
                    CardIds = group.Select(c => c.Id).ToList(),
                });
            }
        }
    }

    /// <summary>
    /// Sets who sees a card lying (or landing) in a cell: one of the visibility choices, or the listed players
    /// and teams, which win over the choice. Shared by Move Cards and Turn Cards.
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

    public void ShuffleDeck(List<int> positions)
    {
        foreach (var position in positions)
        {
            var gridItem = _grid[position];
            var shuffledCards = gridItem.Cards.OrderBy(_ => _room.Random.Next()).ToList();
            gridItem.Cards.Clear();
            gridItem.Cards.AddRange(shuffledCards);
            if (shuffledCards.Count > 1)
                _room.PendingMotions.Add(new RecordedMotion
                {
                    Kind = CardMotionKindEnum.Shuffle, Step = _room.MotionStep, From = position,
                    Count = shuffledCards.Count,
                });
        }
    }
}

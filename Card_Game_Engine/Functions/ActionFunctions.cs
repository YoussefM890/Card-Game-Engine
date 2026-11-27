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

        // Get the player ID of the user who invoked this action (for Private visibility)
        int? currentPlayerId = userId != null ? _room.GetPlayerIdForUser(userId) : null;

        foreach (var fromPosition in fromPositions)
        {
            var fromGridItem = _grid[fromPosition];
            int requestedCount = action.CardCount * toPositions.Count;
            int availableCards = fromGridItem.Cards.Count;
            // if card count is 0, move all cards
            int cardsToMove = requestedCount == 0
                ? availableCards
                : Math.Min(availableCards, requestedCount);
            if (cardsToMove < requestedCount)
            {
                Console.WriteLine(
                    $"Warning: Only {cardsToMove} cards available to move from {fromPosition}, less than the requested {requestedCount}.");
            }

            movedCards.AddRange(fromGridItem.Cards.Take(cardsToMove));
            fromGridItem.Cards.RemoveRange(0, cardsToMove);
        }

        // Reverse the order to keep the entered positions order
        movedCards.Reverse();

        foreach (var toPosition in toPositions)
        {
            if (movedCards.Count == 0)
            {
                Console.WriteLine($"Warning: No cards to move to {toPosition}.");
                continue;
            }

            var toGridItem = _grid[toPosition];
            int requestedCount = action.CardCount * fromPositions.Count;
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
                // Update card visibility based on the action
                switch (action.CardVisibility)
                {
                    case VisibilityOptionEnum.Keep:
                        // A card that follows its cell takes the new cell's visibility, viewers included
                        // (copying only the kind left "Specific" cards with nobody allowed to see them).
                        if (card.Visibility == CardVisibilityEnum.Cell)
                        {
                            card.Visibility = (CardVisibilityEnum)toGridItem.Visibility;
                            card.VisibleTo = new List<int>(toGridItem.VisibleTo);
                            card.VisibleToTeams = new List<int>(toGridItem.VisibleToTeams);
                        }

                        break;
                    case VisibilityOptionEnum.Cell:
                        card.Visibility = (CardVisibilityEnum)toGridItem.Visibility;
                        card.VisibleTo = new List<int>(toGridItem.VisibleTo);
                        card.VisibleToTeams = new List<int>(toGridItem.VisibleToTeams);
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
                if (action.VisibleTo != null || action.VisibleToTeams != null)
                {
                    card.Visibility = CardVisibilityEnum.Specific;
                    card.VisibleTo = action.VisibleTo ?? new();
                    card.VisibleToTeams = action.VisibleToTeams ?? new();
                }

                toGridItem.Cards.Insert(0, card);
            }
        }
    }

    public void ShuffleDeck(List<int> positions)
    {
        foreach (var position in positions)
        {
            var gridItem = _grid[position];
            var shuffledCards = gridItem.Cards.OrderBy(x => Guid.NewGuid()).ToList();
            gridItem.Cards.Clear();
            gridItem.Cards.AddRange(shuffledCards);
        }
    }
}

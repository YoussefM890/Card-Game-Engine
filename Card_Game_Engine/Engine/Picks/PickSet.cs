using Card_Game_Engine.Engine.Variables;
using ManualTrigger = Card_Game_Engine.Models.CreateGame.Classes.ManualTrigger;

namespace Card_Game_Engine.Engine.Picks;

/// <summary>One card of a Cards variable: the card, and the cell it was taken from (which stays true while rules move it).</summary>
public sealed record PickedCard(int CardId, int From);

/// <summary>What one pick of an action holds: cards in the order they were picked, or one cell.</summary>
public sealed class PickGroup
{
    /// <summary>The id of the pick's variable: the name rules and formulas read it by (null: the pick has none).</summary>
    public int? Variable { get; init; }

    public bool IsCell { get; init; }
    public int? Cell { get; set; }
    public List<PickedCard> Cards { get; init; } = new();

    public int Count => IsCell ? (Cell == null ? 0 : 1) : Cards.Count;

    public PickGroup Copy() => new() { Variable = Variable, IsCell = IsCell, Cell = Cell, Cards = new List<PickedCard>(Cards) };
}

/// <summary>
/// The picks of one player action (v0.38), in order: a draft while the player is picking, then what the rules read
/// while the action's event runs. Each pick fills a variable of the game (Cards or Cell), and that is how formulas
/// and rules read it: while these picks are in play, reading that variable gives the pick. Nothing is written to
/// the game's stored values, so a pick is gone when its action's event ends.
/// </summary>
public sealed class PickSet
{
    public PickSet(List<PickGroup> groups) => Groups = groups;

    public List<PickGroup> Groups { get; }

    public static PickSet For(ManualTrigger action) =>
        new(action.Picks.Select(p => new PickGroup { Variable = p.Variable, IsCell = p.IsCell }).ToList());

    public int Total => Groups.Sum(g => g.Count);

    public bool Holds(int cardId) => Groups.Any(g => g.Cards.Any(c => c.CardId == cardId));

    public PickSet Copy() => new(Groups.Select(g => g.Copy()).ToList());

    /// <summary>The pick that fills this variable; null when these picks have none for it.</summary>
    public PickGroup? Of(VariableDefinition variable) =>
        Groups.FirstOrDefault(g => g.Variable == variable.Id);
}

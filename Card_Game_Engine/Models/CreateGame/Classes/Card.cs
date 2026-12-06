using Card_Game_Engine.Engine.Variables;
using GlobalClasses = Card_Game_Engine.Models.Global.Classes;
using GlobalEnums = Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.CreateGame.Classes;

public class Card
{
    public Card(int value, int suit)
    {
        Value = value;
        Suit = suit;
    }

    /// <summary>The card's Rank: an option id of the game's Rank variable (1-14 are Ace to Joker).</summary>
    public int Value { get; set; }

    /// <summary>The card's Suit: an option id of the game's Suit variable (1-5 are Hearts to Other).</summary>
    public int Suit { get; set; }

    /// <summary>The card's own name ("Crimson 7"). Empty = made from its rank and suit ("7 of Crimson").</summary>
    public string? Name { get; set; }

    /// <summary>
    /// The card's picture (see the play-time card's Face). Empty = the standard picture of its value and suit when
    /// both are standard, else none. "none" = no picture even then (the card shows its name).
    /// </summary>
    public string? Face { get; set; }

    /// <summary>
    /// Card variable values typed by hand for this copy of the card (variable id → value). They win over the
    /// variable's formula and exceptions, so two copies of the same card can differ.
    /// </summary>
    public Dictionary<int, string>? Values { get; set; }

    /// <summary>What <see cref="Face"/> says for "no picture" on a card that would have a standard one.</summary>
    public const string NoPicture = "none";

    public GlobalClasses.Card ToGlobalCard(int id, CardColumns columns,
        GlobalEnums.CardVisibilityEnum? visibility = null, bool? isPlayable = null)
    {
        return new GlobalClasses.Card(
            id,
            Value,
            Suit,
            string.IsNullOrWhiteSpace(Name) ? columns.CardName(Value, Suit) : Name.Trim(),
            visibility ?? GlobalEnums.CardVisibilityEnum.Cell,
            isPlayable ?? true
        )
        {
            PinnedValues = Values ?? new(),
            Face = string.IsNullOrWhiteSpace(Face) ? GlobalClasses.Card.StandardFace(Value, Suit)
                : Face.Trim() == NoPicture ? ""
                : Face.Trim(),
        };
    }
}
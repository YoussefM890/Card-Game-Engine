using GlobalClasses = Card_Game_Engine.Models.Global.Classes;
using GlobalEnums = Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.CreateGame.Classes;

public class Card
{
    public Card(int value, GlobalEnums.SuitEnum suit)
    {
        Value = value;
        Suit = suit;
    }

    public int Value { get; set; }
    public GlobalEnums.SuitEnum Suit { get; set; }

    /// <summary>
    /// Card variable values typed by hand for this copy of the card (variable id → value). They win over the
    /// variable's formula and exceptions, so two copies of the same card can differ.
    /// </summary>
    public Dictionary<int, string>? Values { get; set; }

    public GlobalClasses.Card ToGlobalCard(int id, string? name = null,
        GlobalEnums.CardVisibilityEnum? visibility = null, bool? isPlayable = null)
    {
        return new GlobalClasses.Card(
            id,
            Value,
            Suit,
            name,
            visibility ?? GlobalEnums.CardVisibilityEnum.Cell,
            isPlayable ?? true
        ) { PinnedValues = Values ?? new() };
    }
}
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.Global.Classes;

public class CardTransfer
{
    public CardTransfer(int id, int value, int suit, string name, bool isFaceUp)
    {
        Id = id;
        Value = value;
        Suit = suit;
        Name = name;
        IsFaceUp = isFaceUp;
    }

    public int Id { get; set; } // the card's number in the starting deck, from 1
    public int Value { get; set; } // its Rank option (1-14 are Ace to Joker)
    public int Suit { get; set; } // its Suit option (1-5 are Hearts to Other)
    public string Name { get; set; }
    public bool IsFaceUp { get; set; }

    /// <summary>The picture to draw (see Card.Face); empty = the name on a plain card.</summary>
    public string Face { get; set; } = "";

    /// <summary>v0.57: what is behind what the card shows (see Card.Behind); null = as the game says. Never told of a face-down card.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Behind { get; set; }

    /// <summary>v0.57: whether its name is written on it (see Card.ShowName); null = as the game says. The name itself is told: a screen reader says it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? ShowName { get; set; }

    /// <summary>The card's values players may see, one per line; null = nothing to add.</summary>
    public string? Info { get; set; }

    /// <summary>v0.55: the values drawn on the card; null = none.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<Card_Game_Engine.Engine.CardShows.ShownValue>? Shows { get; set; }

    /// <summary>v0.61: where the card lies in a cell whose last card lies anywhere, the same for everybody; null = the layout says it.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Card_Game_Engine.Engine.Cells.CardSpot? At { get; set; }

    /// <summary>
    /// v0.61: nothing of this card is on the table, though its face is up: nothing behind it, no picture, no name and no value
    /// (the page's isEmptyFace says the same).
    /// </summary>
    public bool ShowsNothing(Card_Game_Engine.Engine.Appearance.GamePictures? pictures) =>
        IsFaceUp && string.IsNullOrEmpty(Face) && !(ShowName ?? pictures?.ShowName ?? true) &&
        (Behind ?? pictures?.Behind) == Card_Game_Engine.Engine.Appearance.BehindCard.Nothing && Shows?.Any(value => value.Text != "No") != true;

    /// <summary>A card the viewer sees face up.</summary>
    public static CardTransfer Of(Card card) =>
        new(card.Id, card.FaceValue, card.Suit, card.Name, true) { Face = card.Face, Behind = card.Behind, ShowName = card.ShowName, Info = card.Info, Shows = card.Shows };

    /// <summary>A card the viewer can't see: no id, value, suit, name or picture.</summary>
    public static CardTransfer FaceDown() => new(0, 0, (int)SuitEnum.Other, "Face-down card", false);
}
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.Global.Classes;

public class CardTransfer
{
    public CardTransfer(int id, int value, SuitEnum suit, string name, bool isFaceUp)
    {
        Id = id;
        Value = value;
        Suit = suit;
        Name = name;
        IsFaceUp = isFaceUp;
    }

    public int Id { get; set; } // from 1 to 52
    public int Value { get; set; } // from 1 to 13
    public SuitEnum Suit { get; set; } // e.g., "Hearts", "Spades"
    public string Name { get; set; }
    public bool IsFaceUp { get; set; }

    /// <summary>A card the viewer sees face up.</summary>
    public static CardTransfer Of(Card card) => new(card.Id, card.FaceValue, card.Suit, card.Name, true);

    /// <summary>A card the viewer can't see: no id, value, suit or name.</summary>
    public static CardTransfer FaceDown() => new(0, 0, SuitEnum.Other, "Face-down card", false);
}
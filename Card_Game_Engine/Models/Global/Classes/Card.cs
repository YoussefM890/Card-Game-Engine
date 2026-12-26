using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Models.Global.Classes;

public class Card
{
    // Constructor
    public Card(int? id = null, int? value = null, int? suit = null, string? name = null,
        CardVisibilityEnum? visibility = null, bool? isPlayable = null)
    {
        FaceValue = value ?? 1;
        Id = id ?? 1;
        Suit = suit ?? (int)SuitEnum.Hearts;
        Name = name ?? Card_Game_Engine.Engine.Variables.CardColumns.Standard.CardName(FaceValue, Suit);
        Visibility = visibility ?? CardVisibilityEnum.Cell;
        IsPlayable = isPlayable ?? true;
        Face = StandardFace(FaceValue, Suit);
    }

    /// <summary>
    /// The picture of a standard card: "std:12:4" is the Queen of Spades. Empty when the card is not a real
    /// standard one (Ace to King of the four suits, or a Joker): a value or suit of a game's own, or an Ace of no
    /// suit (what a game with Rank and Suit off keeps under its cards). The card then shows its name.
    /// </summary>
    public static string StandardFace(int value, int suit) =>
        (value is >= 1 and <= 13 && suit is >= 1 and <= 4) || (value == 14 && suit is >= 1 and <= 5)
            ? $"std:{value}:{suit}" : "";

    public int Id { get; set; }

    /// <summary>The card's Rank: an option id of the game's Rank variable (1-14 are Ace to Joker).</summary>
    public int FaceValue { get; set; }

    /// <summary>The card's Suit: an option id of the game's Suit variable (1-5 are Hearts to Other).</summary>
    public int Suit { get; set; }

    /// <summary>"Queen of Spades", "Crimson 7": what players, bots and the [Name] card variable read.</summary>
    public string Name { get; set; }

    /// <summary>
    /// The card's picture, which has nothing to do with its values: "std:value:suit" (a standard card's picture,
    /// drawn in the viewer's face style), "pic:id" (one of the game's own pictures) or empty (no picture: the
    /// card shows its name). Changing a card's Rank or Suit doesn't change it.
    /// </summary>
    public string Face { get; set; }

    /// <summary>v0.57: what is behind what the card shows, when this card has its own (Engine/Appearance/BehindCard); null: as the game says.</summary>
    public string? Behind { get; set; }

    /// <summary>v0.57: whether the card's name is written on it, when this card has its own choice; null: as the game says.</summary>
    public bool? ShowName { get; set; }

    /// <summary>
    /// What players read when they point at the card face up: the card variables they may see, one "Name: value"
    /// per line. Null when there is nothing to add to the picture.
    /// </summary>
    public string? Info { get; set; }

    /// <summary>v0.55: the values drawn on the card, for those who see its face (see Engine/CardShows). Null: none.</summary>
    public List<Card_Game_Engine.Engine.CardShows.ShownValue>? Shows { get; set; }

    public CardVisibilityEnum Visibility { get; set; }
    public bool IsPlayable { get; set; }
    public List<int> VisibleTo { get; set; } = new List<int>(); // List of player IDs who can see this card

    /// <summary>Teams whose members can see this card (Specific visibility), besides VisibleTo.</summary>
    public List<int> VisibleToTeams { get; set; } = new List<int>();

    /// <summary>Card variable values set by hand for this copy (variable id → value); see CardValueTable.</summary>
    public Dictionary<int, string> PinnedValues { get; set; } = new();

    /// <summary>
    /// The same card for a copy of the table (v0.58: made whole at once, because the table is copied before every action
    /// and bots play thousands of pretend games). Its pinned values and the values drawn on it are shared: they are
    /// never changed in place.
    /// </summary>
    public Card Copy()
    {
        var copy = (Card)MemberwiseClone();
        copy.VisibleTo = new List<int>(VisibleTo);
        copy.VisibleToTeams = new List<int>(VisibleToTeams);
        return copy;
    }

    /// <summary>Whether a copy still is what <see cref="Copy"/> would make now.</summary>
    public bool Same(Card other) =>
        Id == other.Id && Visibility == other.Visibility && FaceValue == other.FaceValue && Suit == other.Suit &&
        IsPlayable == other.IsPlayable && Name == other.Name && Face == other.Face && Behind == other.Behind &&
        ShowName == other.ShowName && Info == other.Info &&
        ReferenceEquals(Shows, other.Shows) && ReferenceEquals(PinnedValues, other.PinnedValues) &&
        GridItem.Same(VisibleTo, other.VisibleTo) && GridItem.Same(VisibleToTeams, other.VisibleToTeams);
}
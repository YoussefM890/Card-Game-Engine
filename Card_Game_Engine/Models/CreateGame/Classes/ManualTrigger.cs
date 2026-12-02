namespace Card_Game_Engine.Models.CreateGame.Classes;

/// <summary>How a button looks while it can't be used.</summary>
public enum ButtonWhenUnavailableEnum
{
    GreyOut = 0,
    Hide = 1,
}

public class ManualTrigger
{
    public int Id { get; set; }
    public string Name { get; set; }
    public string? Description { get; set; }
    public List<int> VisibleTo { get; set; }

    /// <summary>
    /// A formula that must be true for the button to work, e.g. [Current] = me or [Phase] = Bid.
    /// Empty = always available. Unavailable buttons are greyed out and refused by the server.
    /// </summary>
    public string? AvailableWhen { get; set; }

    /// <summary>
    /// Optional formula: the button is only shown while it's true (e.g. [Phase] = Bidding); while shown, AvailableWhen
    /// decides whether it works or is greyed out. Empty = always shown (then WhenUnavailable decides).
    /// </summary>
    public string? ShownWhen { get; set; }

    /// <summary>What players see while AvailableWhen is false: the button greyed out (default) or no button.</summary>
    public ButtonWhenUnavailableEnum WhenUnavailable { get; set; } = ButtonWhenUnavailableEnum.GreyOut;

    /// <summary>Sent to players: whether the button works for them right now (null in the builder).</summary>
    public bool? Available { get; set; }
}
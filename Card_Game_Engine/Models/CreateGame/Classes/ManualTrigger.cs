namespace Card_Game_Engine.Models.CreateGame.Classes;

/// <summary>How a button looks while it can't be used.</summary>
public enum ButtonWhenUnavailableEnum
{
    GreyOut = 0,
    Hide = 1,
}

/// <summary>When a bot (a test seat, or every seat in Simulate) presses a button it could press.</summary>
public enum ButtonBotsPressEnum
{
    /// <summary>Like anything else it could do.</summary>
    AnyTime = 0,

    /// <summary>Only when it has no card to move and no other button: a choice people have but rarely take.</summary>
    LastResort = 1,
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

    /// <summary>
    /// How bots treat the button: like any other option (default), or only when there is nothing else they can do
    /// (an optional "Draw a card" that a random player would press all game long).
    /// </summary>
    public ButtonBotsPressEnum BotsPress { get; set; } = ButtonBotsPressEnum.AnyTime;

    /// <summary>Sent to players: whether the button works for them right now (null in the builder).</summary>
    public bool? Available { get; set; }
}
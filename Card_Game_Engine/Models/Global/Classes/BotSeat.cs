namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>How a bot acts: only when the room owner approves, by itself after a delay, or not at all.</summary>
public enum BotModeEnum
{
    Manual = 0,
    Auto = 1,
    Paused = 2,
}

public enum BotIntentionKindEnum
{
    Move = 0,
    Button = 1,
}

/// <summary>
/// What a bot wants to do next: a hand move or pressing one of its player's buttons. A move from a cell where any
/// card may be taken names its card (CardId); null = the top card.
/// </summary>
public record BotIntention(
    BotIntentionKindEnum Kind,
    string Text,
    int From = 0,
    int To = 0,
    int Visibility = 0,
    int ButtonId = 0,
    int? CardId = null,
    // A player action that asks for cards: the whole selection the bot will make (never sent to browsers)
    [property: System.Text.Json.Serialization.JsonIgnore] Card_Game_Engine.Engine.Picks.PickSet? Picks = null);

/// <summary>
/// A player seat played by a bot (a test tool for the room owner). Bots aren't connections: they don't
/// count toward the room's user limit and act through <see cref="UserId"/>.
/// </summary>
public class BotSeat
{
    public const string UserIdPrefix = "bot:";

    public BotSeat(int playerId)
    {
        PlayerId = playerId;
    }

    public int PlayerId { get; }
    /// <summary>
    /// A new bot plays by itself (v0.42: "Play against bots" and the lobby's seats are for players; before, a bot
    /// waited for the host's approval). The host switches a bot to Manual or Paused in the Bots panel.
    /// </summary>
    public BotModeEnum Mode { get; set; } = BotModeEnum.Auto;

    /// <summary>Seconds an Auto bot waits before acting.</summary>
    public double DelaySeconds { get; set; } = 1.5;

    /// <summary>Its next move, recomputed after every change (null = it has nothing to do).</summary>
    public BotIntention? Intention { get; set; }

    /// <summary>The id the engine sees as "the user who acted" when this bot moves or presses a button.</summary>
    public string UserId => UserIdFor(PlayerId);

    public static string UserIdFor(int playerId) => UserIdPrefix + playerId;

    public static int? PlayerIdOf(string userId) =>
        userId.StartsWith(UserIdPrefix) && int.TryParse(userId[UserIdPrefix.Length..], out var id) ? id : null;
}

/// <summary>One bot as the room owner's bot panel shows it.</summary>
public record BotStateDto(
    int PlayerId,
    string PlayerName,
    BotModeEnum Mode,
    double DelaySeconds,
    string? Intention);

/// <summary>Everything the bot panel shows.</summary>
public record BotPanelDto(List<BotStateDto> Bots, int AutoMovesInARow, int AutoMoveCap);

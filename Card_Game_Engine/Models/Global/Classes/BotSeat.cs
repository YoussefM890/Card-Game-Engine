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

    /// <summary>v0.58: an answer to the question the rules wait on (Ask), by a bot that thinks about it.</summary>
    Answer = 2,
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
    [property: System.Text.Json.Serialization.JsonIgnore] Card_Game_Engine.Engine.Picks.PickSet? Picks = null,
    // v0.58: the answer it will give (never sent: it may be a secret bid)
    [property: System.Text.Json.Serialization.JsonIgnore] string? Answer = null);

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
    public double DelaySeconds { get; set; } = UsualDelay;

    public const double UsualDelay = 1.5;

    /// <summary>v0.58: how well it plays (<see cref="Card_Game_Engine.Engine.Bots.BotLevels"/>).</summary>
    public string Level { get; set; } = Card_Game_Engine.Engine.Bots.BotLevels.Easy.Key;

    /// <summary>v0.63: the guest who sits here (<see cref="AppGuest"/>; null: a bot): shown as that person, and does only what it is told.</summary>
    public AppGuest? Guest { get; init; }

    /// <summary>v0.58: it has something to do and is thinking about it; its intention comes when it is done.</summary>
    public bool Thinking { get; set; }

    /// <summary>v0.58: it plays by itself and thinks: it answers the rules' questions (Ask) after thinking, not at once.</summary>
    public bool ThinksAboutAnswers => Mode == BotModeEnum.Auto && Card_Game_Engine.Engine.Bots.BotLevels.Get(Level).TakesTime;

    /// <summary>Its next move, recomputed after every change (null = it has nothing to do, or is still thinking).</summary>
    public BotIntention? Intention { get; set; }

    /// <summary>v0.58: how much it would rather wait than do that (0: not at all), where several players act at once.</summary>
    public double Wait { get; set; }

    /// <summary>How often in a row others went first because it would rather wait.</summary>
    public int Passed { get; set; }

    /// <summary>A bot that was passed over this often goes, or a game in which nobody wants to begin would never end.</summary>
    private const int Patience = 20;

    /// <summary>
    /// v0.58: which of these bots, in the order of the table, does what it means to do: the first one that doesn't mind.
    /// When all would rather wait: the one that minds least, as people wait longer the less sure they are. Each decided
    /// by itself how sure it is, from what its seat can see.
    /// </summary>
    public static BotSeat WhoGoes(IReadOnlyList<BotSeat> bots)
    {
        var goes = bots.FirstOrDefault(b => b.Wait <= 0 || b.Passed >= Patience) ?? bots.MinBy(b => b.Wait)!;
        foreach (var bot in bots) bot.Passed = bot == goes || bot.Wait <= 0 ? 0 : bot.Passed + 1;
        return goes;
    }

    /// <summary>The id the engine sees as "the user who acted" when this bot moves or presses a button.</summary>
    public string UserId => UserIdFor(PlayerId);

    public static string UserIdFor(int playerId) => UserIdPrefix + playerId;

    public static int? PlayerIdOf(string userId) =>
        userId.StartsWith(UserIdPrefix) && int.TryParse(userId[UserIdPrefix.Length..], out var id) ? id : null;
}

/// <summary>
/// v0.58: "the user who acted" when nobody did but something happened to a seat (its player left): the engine reads
/// the seat's player from it, so the rules' me is that player.
/// </summary>
public static class SeatUser
{
    private const string Prefix = "seat:";

    public static string IdFor(int playerId) => Prefix + playerId;

    public static int? PlayerIdOf(string userId) =>
        userId.StartsWith(Prefix) && int.TryParse(userId[Prefix.Length..], out var id) ? id : null;
}

/// <summary>One bot as the room owner's bot panel shows it.</summary>
public record BotStateDto(
    int PlayerId,
    string PlayerName,
    BotModeEnum Mode,
    double DelaySeconds,
    string? Intention,
    string Level,
    bool Thinking,
    bool Ready);

/// <summary>Everything the bot panel shows.</summary>
/// <param name="AutoMoveCap">Moves bots make in a row before they stop and wait for the host (null: they never stop).</param>
/// <param name="Stopped">They did: the host's Continue lets them go on.</param>
/// <param name="Levels">The levels a bot can have (v0.58), from the weakest to the strongest.</param>
/// <param name="NewLevel">The level a new bot gets.</param>
/// <param name="NoTurns">Bots found out that several players act at once here: they can't think ahead whatever their level.</param>
/// <param name="ByWhatCounts">... and the game says what counts: they do what stands best right after it. Without it they play at random.</param>
/// <param name="NextHidden">Whoever reads this plays too: what the other seats' bots will do next is left out.</param>
public record BotPanelDto(List<BotStateDto> Bots, int AutoMovesInARow, int? AutoMoveCap, bool Stopped, List<BotLevelDto> Levels,
    string NewLevel, bool NoTurns, bool ByWhatCounts, bool NextHidden = false)
{
    /// <summary>
    /// The panel as a host in this seat may read it: only that they are ready, not what the bots will do next (it may tell
    /// their cards). A host who only watches (no seat) reads everything, and in a bot's own seat what that bot would do.
    /// </summary>
    public BotPanelDto For(int? seat) => seat == null ? this
        : this with { NextHidden = true, Bots = Bots.Select(b => b.PlayerId == seat ? b : b with { Intention = null }).ToList() };
}

public record BotLevelDto(string Key, string Name, string About);

using System.Text.Json.Serialization;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Utils.Global;

namespace Card_Game_Engine.Engine.Timers;

/// <summary>
/// v0.60: a timer of a game (<c>timers</c> in the game JSON): a clock that rules start, pause, lengthen and stop. When its
/// time is over the rules that start with "&lt;timer&gt; ends" run; with none it only shows the time. Linked to nothing: a turn
/// clock is a timer the rules start for the next player. The server keeps the time (<see cref="GameTime"/>).
/// </summary>
public sealed class TimerDefinition
{
    /// <summary>
    /// v0.61: 0.2 seconds, five times a second. With less a tap (0.1 s to the server and back) comes a step late, most phones
    /// can't draw each step any more, and one room keeps too much of a small server busy. One that says less runs this long.
    /// </summary>
    public const double LeastSeconds = 0.2, MostSeconds = 24 * 60 * 60;

    /// <summary>
    /// v0.61: one that runs shorter than this is a short timer (<see cref="RunningTimer.IsShort"/>), the beat of a game that
    /// goes on by itself: nobody can read or answer it, so it is shown nowhere, makes no sound and ends without a grace (as one
    /// the game shows nowhere does: <see cref="ClockView.IsKnown"/>).
    /// </summary>
    public const double ShortUnder = 1;

    public int Id { get; set; }

    /// <summary>One word, as a variable's: formulas read game.Turn_Clock.left.</summary>
    public string Name { get; set; } = "";

    /// <summary>What players read instead of the name (optional).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ShownAs { get; set; }

    /// <summary>How long it runs, in seconds: a number or a formula (me: the player it is started for). 0 or less: it isn't started.</summary>
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? Time { get; set; }

    /// <summary>One for each player (a chess clock), instead of one for the game.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Each { get; set; }

    /// <summary>The host can't change how long it runs (left out: they can, before the game starts, when the time is a plain number).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? HostSets { get; set; }

    // ---- where it is shown and how it looks: kept and passed on, read by the browser (TimerPlaces has the words)

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Place { get; set; }

    /// <summary>The board cell it lies on (place "cell").</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Cell { get; set; }

    /// <summary>One of the looks a card's values have (CardShowNames.Looks): ring, hourglass, bar, flap...</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Look { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Size { get; set; }

    /// <summary>From full to empty.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? Colors { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Shape { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Icon { get; set; }

    /// <summary>How many seconds are the last ones (left out: 5; 0: none), and what they do.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Last { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastColor { get; set; }

    /// <summary>False: it doesn't pulse in the last seconds.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? LastPulse { get; set; }

    /// <summary>Heard each of the last seconds: a sound of the game or of the app, "none" for silence (left out: a soft tick; none when it is shown nowhere).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LastSound { get; set; }

    [JsonIgnore]
    public string Shown => VariableDefinition.ShownName(Name, ShownAs);

    /// <summary>The time as a plain number of seconds (null: a formula).</summary>
    [JsonIgnore]
    public double? PlainSeconds =>
        double.TryParse((Time ?? "").Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var seconds) ? seconds : null;

    /// <summary>
    /// The host may set another time in the lobby. Also where the game says 0 (no limit): then the host can switch the clock on.
    /// (Whether that would change anything hangs on the rules: Room.HostMaySet.) v0.61: not of a short one, which players know nothing of.
    /// </summary>
    [JsonIgnore]
    public bool HostMaySet => HostSets != false && PlainSeconds is 0 or >= ShortUnder;

    /// <summary>Whether this is the timer a step, a question or a formula names (its id or its name).</summary>
    public bool Is(string? named) => named != null && (named.Trim() == Id.ToString() ||
                                                      string.Equals(named.Trim(), Name.Trim(), StringComparison.OrdinalIgnoreCase));

    public static TimerDefinition? Find(IEnumerable<TimerDefinition>? timers, string? named) =>
        string.IsNullOrWhiteSpace(named) ? null : timers?.FirstOrDefault(t => t.Is(named));

    /// <summary>The timer a formula names (game.Turn_Clock): by its name only.</summary>
    public static TimerDefinition? Named(IEnumerable<TimerDefinition> timers, string name) =>
        timers.FirstOrDefault(t => string.Equals(t.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>What a timer says after its dot in a formula, with what it is.</summary>
    public const string Has = "left, running, player";
}

/// <summary>Where a timer can be shown (<see cref="TimerDefinition.Place"/>).</summary>
public static class TimerPlaces
{
    public const string TurnBar = "turn bar", Middle = "middle", Cell = "cell", Player = "player", Hidden = "hidden";

    public static readonly IReadOnlyList<string> All = new[] { TurnBar, Middle, Cell, Player, Hidden };

    /// <summary>Where it is when the game doesn't say: one for each player at its player, else the turn bar.</summary>
    public static string Of(TimerDefinition timer) =>
        All.FirstOrDefault(p => string.Equals(p, timer.Place?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? (timer.Each ? Player : TurnBar);
}

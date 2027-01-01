using Card_Game_Engine.Models.CreateGame.Classes;

namespace Card_Game_Engine.Models.Global.Classes;

// Extended version of RoomUserPlayer for frontend display
public class UserPlayerAssignmentDto
{
    public string UserId { get; set; }
    public string UserName { get; set; }
    public int? PlayerId { get; set; }
    public bool IsRoomOwner { get; set; }

    /// <summary>v0.63: the app plays them (<see cref="AppGuest"/>): the host may look and play from their seat.</summary>
    public bool ByApp { get; set; }
}

public class GameObject
{
    public GameObject(List<GridTransferItem> grid, int? width = null, int? height = null,
        List<ManualTrigger>? manualTriggers = null,
        List<Player>? players = null,
        List<UserPlayerAssignmentDto>? userAssignments = null
    )
    {
        Grid = grid;
        Width = width;
        Height = height;
        ManualTriggers = manualTriggers ?? new List<ManualTrigger>();
        Players = players ?? new List<Player>();
        UserAssignments = userAssignments ?? new List<UserPlayerAssignmentDto>();
    }

    public List<GridTransferItem> Grid { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public List<ManualTrigger> ManualTriggers { get; set; }

    /// <summary>Picking for player actions (v0.38), for this viewer only. Null: the game has no such actions.</summary>
    public Card_Game_Engine.Engine.Picks.PickingView? Picking { get; set; }

    /// <summary>v0.62: every key one of this player's actions has, also of those that can't be used now: the browser listens for them.</summary>
    public List<Card_Game_Engine.Engine.Picks.KeyView> Keys { get; set; } = new();

    /// <summary>v0.62: the keys that stand on cells of the table (a browser draws them on a computer only).</summary>
    public List<Card_Game_Engine.Engine.Picks.KeySign> KeySigns { get; set; } = new();

    /// <summary>
    /// v0.56: the cards this viewer sees and can't play now for which the maker wrote why ("Follow suit"), so a tap answers
    /// at once. A card without a reason isn't in it (it shakes all the same).
    /// </summary>
    public List<Card_Game_Engine.Engine.Permissions.Refusal> Refusals { get; set; } = new();

    /// <summary>v0.56: which update this is, so what is worked out for it later (EarlyMoves) is matched to it.</summary>
    public int Update { get; set; }
    public List<Player> Players { get; set; }
    public List<UserPlayerAssignmentDto> UserAssignments { get; set; }

    /// <summary>Every team, solo teams included.</summary>
    public List<Team> Teams { get; set; } = new();

    /// <summary>The feature modules this game has on.</summary>
    public List<string> Modules { get; set; } = new();

    /// <summary>The variable values this user may see.</summary>
    public List<VariableValueDto> Variables { get; set; } = new();

    /// <summary>
    /// The hand moves this user may make now: cells they may take the top card from, with the cells it may
    /// go to. The board greys out the rest. Empty = they can't move anything.
    /// </summary>
    public List<Card_Game_Engine.Engine.Permissions.MoveSource> Moves { get; set; } = new();

    /// <summary>
    /// v0.42: the players who can act now (a legal move, an available button, or a question to answer); the same
    /// for every viewer. Empty before the start, after the end and while paused. The table glows their plates.
    /// </summary>
    public List<int> ActingPlayerIds { get; set; } = new();

    /// <summary>Players whose seat is played by a bot.</summary>
    public List<int> BotPlayerIds { get; set; } = new();

    /// <summary>
    /// When a bot plays this viewer's own seat: what it would do next (null = nothing). The board shows it
    /// only when the player asks.
    /// </summary>
    public BotIntention? MyBotIntention { get; set; }

    /// <summary>The game's name (null = unnamed).</summary>
    public string? Name { get; set; }

    /// <summary>False until the host starts the game: players see the lobby instead of the board.</summary>
    public bool Started { get; set; }

    /// <summary>The game ended (End Game action): show the win card with this title and message.</summary>
    public bool Ended { get; set; }

    public string? EndTitle { get; set; }
    public string? EndText { get; set; }

    /// <summary>v0.58: who won, for the end card (null: End Game didn't say).</summary>
    public Card_Game_Engine.Engine.Running.WhoWonView? Won { get; set; }

    /// <summary>v0.59: what fills this viewer's screen at the end: confetti, fireworks or calm (null: nothing).</summary>
    public string? Ending { get; set; }

    /// <summary>The host's debugger has stopped the rules partway: nobody can act until it steps or continues.</summary>
    public bool Paused { get; set; }

    /// <summary>
    /// v0.41: the game's options (variables asked at the start) with their chosen values: shown in the lobby,
    /// editable by the host only. Empty: the game has none.
    /// </summary>
    public List<Card_Game_Engine.Engine.Variables.AskField> Options { get; set; } = new();

    /// <summary>
    /// v0.43: the ways to play this game (the game itself first), for the lobby; empty: the game has no variants.
    /// </summary>
    public List<Card_Game_Engine.Engine.Variants.VariantChoice> Variants { get; set; } = new();

    /// <summary>The variant the room plays ("" = the game itself).</summary>
    public string VariantId { get; set; } = "";

    /// <summary>v0.58: which game of this room it is; another number: a new game began, also by Restart (<see cref="Room.GameNumber"/>).</summary>
    public int GameNumber { get; set; }

    /// <summary>v0.54: the game says how it is played (the client asks for the words when someone opens them).</summary>
    public bool HasHowToPlay { get; set; }

    /// <summary>What the choice between variants is called ("Players").</summary>
    public string? VariantsLabel { get; set; }

    /// <summary>v0.61: the banner that stands at the top of this viewer's table (one without words: it was cleared; null: there was none).</summary>
    public Card_Game_Engine.Engine.Running.MessageView? Banner { get; set; }

    /// <summary>v0.61: the number of the last message that counts: one with a higher number was taken back (Undo).</summary>
    public int Said { get; set; }

    /// <summary>v0.41: the question the rules wait on (Ask), as this viewer sees it; null when there is none.</summary>
    public QuestionView? Question { get; set; }

    /// <summary>v0.60: the game's timers (how each looks and where it is), and the ones that were started, as they are now.</summary>
    public List<Card_Game_Engine.Engine.Timers.TimerView> Timers { get; set; } = new();
    public List<Card_Game_Engine.Engine.Timers.ClockView> Clocks { get; set; } = new();

    /// <summary>v0.61: a short timer runs, so the game goes on by itself, several times a second: the page puts off what would hold it up.</summary>
    public bool GoesOn { get; set; }

    /// <summary>The game allows undo (game setting).</summary>
    public bool AllowUndo { get; set; }

    /// <summary>What this viewer can undo now ("Seat 1 pressed \"Draw\""), or null.</summary>
    public string? CanUndo { get; set; }

    /// <summary>The game's default look; each player may override it on their own browser.</summary>
    public Card_Game_Engine.Engine.Appearance.GameAppearance? Appearance { get; set; }

    /// <summary>How the table is sized on screen (v0.39); null = as before.</summary>
    public Card_Game_Engine.Engine.Appearance.BoardSettings? Board { get; set; }

    /// <summary>
    /// What just happened to the cards (moves and shuffles), in order, for the board to animate before it shows
    /// this state. Only sent with the broadcast that follows the change, never on a resend.
    /// </summary>
    public List<CardMotion> Motions { get; set; } = new();

    /// <summary>
    /// v0.55: the table after each step of the update (the steps of <see cref="Motions"/>, and those that only changed
    /// how cards lie or what they tell), so the board plays every step on the table as it was then. Sent with Motions.
    /// </summary>
    public List<TableStepView> Steps { get; set; } = new();
}

/// <summary>One visible variable value. OwnerId is 0 for game variables, else a player or team id.</summary>
public record VariableValueDto(
    int VariableId,
    string Name,
    Card_Game_Engine.Engine.Variables.VariableScopeEnum Scope,
    int OwnerId,
    string Display);

/// <summary>
/// A question the rules wait on, for one viewer (v0.41): the question, the widget when this viewer is asked and
/// hasn't answered yet (null otherwise), and who the table is waiting for.
/// </summary>
/// <param name="Cards">v0.59: the cards to choose from, as this viewer may see them (null: another value is asked for).</param>
/// <param name="Number">v0.60: sent back with the answer, so a late one never answers the next question.</param>
/// <param name="TimerId">v0.60: the timer that limits it.</param>
/// <param name="Vote">v0.60: a vote.</param>
public sealed record QuestionView(string Text, Card_Game_Engine.Engine.Variables.AskField? Field, string Waiting,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    List<Card_Game_Engine.Engine.Variables.OfferedCardView>? Cards = null,
    int Number = 0, int? TimerId = null, bool Vote = false)
{
    /// <summary>v0.60: what the vote is on when it is no yes or no: "choices" or "player".</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? VoteOn { get; init; }

    /// <summary>v0.60: who voted what so far (nothing: not yet), when the vote shows it at once.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<Card_Game_Engine.Engine.Running.VoteGiven>? Votes { get; init; }

    /// <summary>v0.59: this viewer may go back from it.</summary>
    public bool Back { get; init; }
}

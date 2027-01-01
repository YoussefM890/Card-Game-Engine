using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Models.CreateGame.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Engine.Running;

namespace Card_Game_Engine.Models.Global.Classes;

public class Room
{
    public Room(string roomId)
    {
        Grid = new List<GridItem>();
        Rules = new List<Rule>();
        Id = roomId;
        Users = new List<User>();
        Players = new List<Player>();
        ManualTriggers = new List<ManualTrigger>();
        CardContainerService = new CardContainerService(this);
        RuleService = new RuleService(this);
        PlayerService = new PlayerService(this);
        Table = new TableSteps(this);
        KnownCards = new KnownCards(this);
    }

    public string Id { get; private set; }
    public List<GridItem> Grid { get; private set; }
    /// <summary>
    /// The people in the room. Replaced, never changed in place (see <see cref="AddUser"/>), so code that is
    /// reading it (broadcasts, bots) never sees it change under it.
    /// </summary>
    public List<User> Users { get; private set; }

    public void AddUser(User user) => Users = new List<User>(Users) { user };

    public void RemoveUser(User user) => Users = Users.Where(u => u != user).ToList();
    public List<Player> Players { get; set; }
    public List<ManualTrigger> ManualTriggers { get; set; }
    public List<Rule> Rules { get; private set; }
    public List<RoomUserPlayer> UserPlayerAssociations { get; set; } = new List<RoomUserPlayer>();

    /// <summary>Player seats played by bots (room owner's test tool). Not users: they don't count toward the limit.</summary>
    public List<BotSeat> Bots { get; } = new();

    /// <summary>
    /// Picks in progress for player actions (v0.38), by player. A draft is not part of the game: it is only what
    /// its player has clicked so far, kept here so the server judges every click.
    /// </summary>
    public Dictionary<int, Card_Game_Engine.Engine.Picks.Draft> Drafts { get; } = new();

    /// <summary>Moves Auto bots made since a person last acted (a runaway random game is paused at a cap).</summary>
    public int AutoBotMovesInARow { get; set; }

    /// <summary>
    /// One change at a time: hub calls and bot timers both change the room, so each takes this gate first.
    /// </summary>
    public SemaphoreSlim Gate { get; } = new(1, 1);

    public BotSeat? GetBot(int playerId) => Bots.FirstOrDefault(b => b.PlayerId == playerId);

    /// <summary>Feature modules this game has on (always includes core). Set when a game is created.</summary>
    public HashSet<string> Modules { get; set; } = new();

    /// <summary>Every team of the game, solo teams included (see <see cref="Team.Resolve"/>).</summary>
    public List<Team> Teams { get; set; } = new();

    /// <summary>The game's variables (variables module) and their current values.</summary>
    public List<VariableDefinition> Variables { get; set; } = new();

    public VariableStore VariableValues { get; set; } = new();

    /// <summary>Messages rules sent since the last game update; sent (and cleared) with the next one.</summary>
    public List<Card_Game_Engine.Engine.Actions.GameMessage> PendingMessages { get; } = new();

    /// <summary>v0.61: what the game said so far, and what of it stands at the top of the table.</summary>
    public Said Said { get; private set; } = Said.Nothing;

    /// <summary>Counts the messages of this room. Never back, also not by Undo: a number is one message for good.</summary>
    private int _messages;

    /// <summary>The game says something: it goes out with the next game update.</summary>
    public void Say(Card_Game_Engine.Engine.Actions.GameMessage message)
    {
        message = message with { Number = ++_messages };
        PendingMessages.Add(message);
        Said = Said.With(message, Players.Select(p => p.Id));
    }

    /// <summary>Back to what was said then (Undo, Step back); what came after it and wasn't sent yet never is.</summary>
    internal void TakeBackMessages(Said said)
    {
        Said = said;
        PendingMessages.RemoveAll(m => m.Number > said.Last);
    }

    /// <summary>v0.57: sounds rules asked for (Play Sound), waiting for the next game update like the messages.</summary>
    public List<Card_Game_Engine.Engine.Actions.GameSound> PendingSounds { get; } = new();

    /// <summary>Broken formulas found while playing, waiting to be shown to the host (each one once per game).</summary>
    public List<string> PendingProblems { get; } = new();

    /// <summary>
    /// Everything this game told its host so far (v0.43): what broke and was skipped, and rules that probably
    /// don't do what was meant. Shown behind the play screen's notes button, never over the table.
    /// </summary>
    public List<GameNote> Notes { get; } = new();

    /// <summary>The notes changed since the host last got them (see GameBroadcaster.Notes).</summary>
    public bool NotesChanged { get; set; }

    private void AddNote(string text, bool check)
    {
        Notes.Add(new GameNote(text, check));
        NotesChanged = true;
    }

    private readonly HashSet<string> _reportedProblems = new();

    /// <summary>Problems found while only looking (see <see cref="Quietly"/>); null while playing.</summary>
    private List<string>? _quietProblems;

    /// <summary>
    /// Works something out without playing it, e.g. the debugger evaluating every rule (inner ones too, out of their
    /// moment): a formula that fails there is not a game problem, so it is returned instead of told to the host.
    /// </summary>
    public List<string> Quietly(System.Action look)
    {
        var outer = _quietProblems;
        _quietProblems = new();
        try
        {
            look();
            return _quietProblems;
        }
        finally
        {
            _quietProblems = outer;
        }
    }

    /// <summary>True when the problem was only collected (<see cref="Quietly"/>), so it must not be reported.</summary>
    private bool KeptQuiet(string text)
    {
        if (_quietProblems == null) return false;
        _quietProblems.Add(text);
        return true;
    }

    /// <summary>
    /// A formula failed while the game ran (a condition, permission or button that can't be worked out). It counts
    /// as false (a button stays usable), and the host is told once, with the formula and why, instead of the game
    /// silently doing nothing.
    /// </summary>
    public void ReportFormulaProblem(string where, string formula, string problem)
    {
        if (IsPretend) return;
        var text = $"{where} has a formula that doesn't work: \"{formula}\". {problem}";
        if (KeptQuiet(problem) || !_reportedProblems.Add(where + "|" + formula)) return;
        if (Observer == null) Console.WriteLine($"Room {Id}: {text}");
        PendingProblems.Add(text);
        AddNote(text, check: false);
        Log.Problem(text);
        Observer?.Problem(text);
    }

    /// <summary>
    /// A rule's action or condition failed while the game ran (e.g. a Move Cards with no target cell). The game
    /// goes on without it, and the host is told once what broke and why, instead of the room crashing.
    /// </summary>
    public void ReportRuleProblem(string where, string problem)
    {
        if (IsPretend) return;
        var text = $"{where} doesn't work, so it was skipped: {problem}";
        if (KeptQuiet(problem) || !_reportedProblems.Add(where + "|" + problem)) return;
        if (Observer == null) Console.WriteLine($"Room {Id}: {text}");
        PendingProblems.Add(text);
        AddNote(text, check: false);
        Log.Problem(text);
        Observer?.Problem(text);
    }

    /// <summary>A rule that probably doesn't do what was meant (see <see cref="TrapDetector"/>): told once per game.</summary>
    public void ReportTrap(string text)
    {
        if (IsPretend || KeptQuiet(text) || !_reportedProblems.Add("trap|" + text)) return;
        PendingProblems.Add("Check: " + text);
        AddNote(text, check: true);
        Log.Trap(text);
        Observer?.Trap(text);
    }

    /// <summary>What happened in this game: events, actions, problems, traps (see <see cref="GameLog"/>).</summary>
    public GameLog Log { get; set; } = new();

    /// <summary>The host's debugger (null when it's off).</summary>
    public DebugSession? Debugger { get; set; }

    /// <summary>Watches rules as they run (Simulate); null in live rooms.</summary>
    public IGameObserver? Observer { get; set; }

    /// <summary>Simulate's Vary the options: bots answer Ask with a random allowed value instead of the default.</summary>
    public bool BotsAnswerAtRandom { get; set; }

    /// <summary>Where the room's chance comes from (shuffles, bots, random seats): Simulate's seed gives each game its own.</summary>
    public Random Random { get; set; } = Random.Shared;

    /// <summary>v0.61: the same chance as formulas ask it (random(1, 6), .random), which comes again when a move is taken back.</summary>
    public Chance Chance => _chance ??= new Chance(this);

    private Chance? _chance;

    // ---- Bots that think ahead (v0.58) ----

    /// <summary>
    /// What each seat knows of the cards; null where nothing keeps it (Simulate with random bots, a pretend room).
    /// </summary>
    public Card_Game_Engine.Engine.Bots.SeatMemory? Memory { get; set; }

    /// <summary>Simulate: keep <see cref="Memory"/> though nobody watches, because a bot in it thinks ahead.</summary>
    public bool KeepsMemory { get; set; }

    /// <summary>The game just before Game Start ran (null: not started), for a bot's practice games.</summary>
    public GameState? Opening { get; set; }

    /// <summary>What bots know about this game (null: no bot asked yet); see <see cref="Card_Game_Engine.Services.BotThinking"/>.</summary>
    public Task<Card_Game_Engine.Engine.Bots.Judge>? Judge { get; set; }

    /// <summary>v0.58: the seats of players who left during the game, kept for them.</summary>
    public KeptSeats Seats { get; } = new();

    /// <summary>
    /// The host puts a bot in a seat. Where its player left, or lost the connection, it plays on for them until they
    /// come back. Null: done, else why not.
    /// </summary>
    public string? LetBotPlay(int playerId)
    {
        if (GetPlayer(playerId) == null) return "That player doesn't exist.";
        if (GetBot(playerId) != null) return "A bot already plays this seat.";
        if (Started && !Ended && GetUserIdForPlayer(playerId) is { } holder && GetUser(holder) is { DisconnectedAt: not null } gone)
        {
            Seats.Left(playerId, gone);
            UnassignPlayerFromUser(holder);
        }

        Bots.Add(new BotSeat(playerId) { Level = BotLevel });
        Seats.PlayedByBot(playerId);
        return null;
    }

    /// <summary>
    /// v0.63: a room to practise in (the tutorial's), from the moment it is made until it closes. Nobody but its owner ever comes
    /// in (<see cref="Card_Game_Engine.Services.RoomsService.JoinRoom"/>). So only here the app may play a guest and know the cards.
    /// </summary>
    public bool Practice { get; init; }

    /// <summary>v0.63: what lies on top of the deck, in a room to practise in.</summary>
    public KnownCards KnownCards { get; }

    /// <summary>v0.63: guests the app plays, with or without a seat; only in a room to practise in.</summary>
    public List<AppGuest> Guests { get; } = new();

    /// <summary>A guest comes in. Returns why not, or null.</summary>
    public string? LetGuestIn(string name)
    {
        if (!Practice) return "Guests only come to a practice table.";
        if (Guests.Count >= AppGuest.Most) return "The room is full.";
        Guests.Add(AppGuest.Called(name));
        return null;
    }

    /// <summary>Where a guest sits (null: nowhere, also while a person plays from that seat).</summary>
    public Player? SeatOf(AppGuest guest) =>
        Bots.FirstOrDefault(b => b.Guest == guest) is { } seat && GetUserIdForPlayer(seat.PlayerId) == null ? GetPlayer(seat.PlayerId) : null;

    /// <summary>The host gives a guest a seat (null: takes it away). False when this is no guest of the room.</summary>
    public bool SeatGuest(string guestId, int? playerId)
    {
        if (Guests.Find(g => g.Id == guestId) is not { } guest) return false;
        if (Bots.Find(b => b.Guest == guest)?.PlayerId == playerId) return true;
        Bots.RemoveAll(b => b.Guest == guest);
        if (playerId is not { } id) return true;
        if (GetUserIdForPlayer(id) is { } holder) UnassignPlayerFromUser(holder);
        Bots.RemoveAll(b => b.PlayerId == id);
        Bots.Add(new BotSeat(id) { Guest = guest, Mode = BotModeEnum.Paused });
        Seats.PlayedByBot(id);
        return true;
    }

    /// <summary>A person who left the game is here again: their seat is theirs, and the bot that played on goes. Their player, or null.</summary>
    public Player? ComeBack(string userId)
    {
        if (Seats.For(userId) is not { } kept || GetPlayer(kept.PlayerId) is not { } player || GetUser(userId) == null) return null;
        if (GetPlayerIdForUser(userId) != null || GetUserIdForPlayer(kept.PlayerId) != null) return null;
        Bots.RemoveAll(b => b.PlayerId == kept.PlayerId);
        AssignPlayerToUser(userId, kept.PlayerId);
        return player;
    }

    /// <summary>A person sits down: in a free seat, or in one a bot plays (the bot goes). Null: done, else why not.</summary>
    public string? SitDown(string userId, int playerId)
    {
        if (GetUser(userId) is not { } user) return "You are not in this room.";
        if (GetPlayer(playerId) is not { } player) return "There is no such seat.";
        if (!user.IsRoomOwner && !SeatsOpen) return "The host seats the players in this room.";
        if (GetPlayerIdForUser(userId) == playerId) return null;
        if (GetUserIdForPlayer(playerId) is { } holder) return $"{GetUser(holder)?.Name ?? "Someone"} is playing {player.Role}.";
        // (who changes seats during a game would have seen two hands)
        if (Started && !Ended && !user.IsRoomOwner && GetPlayerIdForUser(userId) is { } has)
            return $"You play {GetPlayer(has)?.Role}: seats can't be changed during the game.";
        Bots.RemoveAll(b => b.PlayerId == playerId);
        AssignPlayerToUser(userId, playerId);
        return null;
    }

    /// <summary>
    /// People who join choose their own seat, also one a bot plays: what the host chose in the lobby, else what the
    /// game says (its setting; off when it says nothing: the host seats everyone, as before v0.58).
    /// </summary>
    public bool SeatsOpen => SeatsOpenByHost ?? SavedGame?.PlayersChooseSeats ?? false;

    public bool? SeatsOpenByHost { get; set; }

    /// <summary>What counts in this game, line by line, as its maker says (the game file's botGoal; empty: not said).</summary>
    public IReadOnlyList<string> BotGoal { get; set; } = Array.Empty<string>();

    /// <summary>
    /// v0.58, the host's: moves the bots make in a row, without any person acting, before they stop and ask the host to
    /// continue (null: never). A game among bots only would otherwise run for hours in a room everyone forgot.
    /// </summary>
    public int? BotMoveLimit { get; set; } = DefaultBotMoveLimit;

    public const int DefaultBotMoveLimit = 1000;

    /// <summary>The level a new bot gets: the one the host last chose here.</summary>
    public string BotLevel { get; set; } = Card_Game_Engine.Engine.Bots.BotLevels.Medium.Key;

    /// <summary>The bots made that many moves and wait for the host.</summary>
    public bool BotsStopped => BotMoveLimit is { } most && AutoBotMovesInARow >= most;

    /// <summary>
    /// A room a bot plays pretend games in (<see cref="Pretend"/>): nobody watches it, so nothing is told, logged in
    /// words or kept for the board.
    /// </summary>
    public bool IsPretend { get; private init; }

    /// <summary>
    /// v0.58: a second room for pretend games. It shares everything that never changes while a game is played (rules,
    /// players, buttons, settings, functions, the cards' own values) and has a board, values, run and random of its
    /// own, filled by <see cref="GameState.Restore"/>. A bot plays every seat. Use it on one thread at a time.
    /// It keeps the game it was made of, also when the room loads another one or starts again: make it while the room
    /// is held (its gate).
    /// </summary>
    public Room Pretend(Random random)
    {
        var pretend = new Room(Id + "-pretend")
        {
            IsPretend = true, Random = random, Log = new GameLog(1), Observer = SilentObserver.Instance,
            Rules = Rules, _rulePaths = _rulePaths, _ruleNumbers = _ruleNumbers,
            Players = Players, ManualTriggers = ManualTriggers, Modules = Modules, Teams = Teams, Variables = Variables,
            Columns = Columns, Permissions = Permissions, Functions = Functions, FormulaNames = FormulaNames,
            GameName = GameName, Appearance = Appearance, Pictures = Pictures, Board = Board, SavedGame = SavedGame, TimerDefinitions = TimerDefinitions,
        };
        foreach (var (id, value) in Options) pretend.Options[id] = value;
        foreach (var (id, value) in TimerTimes) pretend.TimerTimes[id] = value;
        foreach (var player in Players) pretend.Bots.Add(new BotSeat(player.Id));
        pretend.Tables = new Card_Game_Engine.Engine.Tables.GameTables(Tables.All, pretend);
        pretend.CardContainerService.SizeOf(CardContainerService);
        pretend.CardValues = CardValues.For(pretend);
        return pretend;
    }

    private sealed class SilentObserver : IGameObserver
    {
        public static readonly SilentObserver Instance = new();
    }

    /// <summary>The debugger stopped the rules partway: nobody may act until the host steps or continues.</summary>
    public bool IsPaused => RuleService.IsPaused;

    /// <summary>The rules wait for players to answer an Ask (v0.41): nobody plays until they do; Undo still works.</summary>
    public bool IsAsking => RuleService.Asking != null;

    /// <summary>Stopped in the host's debugger (not for a question).</summary>
    public bool IsDebugPaused => IsPaused && !IsAsking;

    // ---- Undo ----

    /// <summary>Most moves and button presses that can be undone, newest last.</summary>
    public const int UndoLimit = 50;

    /// <summary>The game setting "Allow undo": anyone may take back their last move or button press.</summary>
    public bool AllowUndo { get; set; }

    /// <summary>A state saved before a move or button press, who made it and what it was.</summary>
    public sealed record UndoEntry(GameState State, string UserId, string Text);

    private readonly LinkedList<UndoEntry> _undo = new();

    public UndoEntry? LastUndo => _undo.Last?.Value;

    internal void SaveUndo(string userId)
    {
        _undo.AddLast(new UndoEntry(GameState.Capture(this), userId, ""));
        while (_undo.Count > UndoLimit) _undo.RemoveFirst();
    }

    /// <summary>v0.59: the move or button press saved with this state was taken back another way (a question's Back).</summary>
    internal void ForgetUndo(GameState state)
    {
        if (_undo.Last is { } last && ReferenceEquals(last.Value.State, state)) _undo.RemoveLast();
    }

    /// <summary>Names the move or button press just saved (once its event text is known).</summary>
    internal void NameLastUndo(string text)
    {
        if (_undo.Last is { } last && last.Value.Text == "") last.Value = last.Value with { Text = text };
    }

    /// <summary>
    /// Takes back the last move or button press with everything it set off. The player who made it or the host may.
    /// Null on success, else why not.
    /// </summary>
    public string? Undo(string userId)
    {
        if (!AllowUndo) return "Undo is off for this game.";
        if (IsPaused && !IsAsking) return "The rules are paused in the debugger.";
        if (_undo.Last is not { } last) return "There is nothing to undo.";
        var entry = last.Value;
        var isHost = GetUser(userId)?.IsRoomOwner == true;
        if (!isHost && entry.UserId != userId) return "Only the player who made the last move (or the host) can undo it.";

        _undo.RemoveLast();
        entry.State.Restore(this);
        Log.Event($"{Sentences.Who(this, userId)} undid: {entry.Text}");
        return null;
    }

    // ---- Timers (v0.60) ----

    /// <summary>The timers that were started, and the room's time they run on: it passes only while the game goes on (Services/RoomClocks).</summary>
    public Card_Game_Engine.Engine.Timers.RunningTimers Timers { get; private set; } = new(new Card_Game_Engine.Engine.Timers.GameTime());

    /// <summary>v0.61: the cards timers moved just now: a tap still counts for a card that went on while the tap was on its way.</summary>
    public Card_Game_Engine.Engine.Picks.TimerMoves TimerMoves { get; private set; } = new();

    /// <summary>Another clock under the room's time (tests move one by hand).</summary>
    public void UseClock(Func<DateTime> wall) => Timers = new(new Card_Game_Engine.Engine.Timers.GameTime(wall));

    /// <summary>The loaded game's timers.</summary>
    public IReadOnlyList<Card_Game_Engine.Engine.Timers.TimerDefinition> TimerDefinitions { get; private set; } =
        Array.Empty<Card_Game_Engine.Engine.Timers.TimerDefinition>();

    public Card_Game_Engine.Engine.Timers.TimerDefinition? Timer(int id) => TimerDefinitions.FirstOrDefault(t => t.Id == id);

    /// <summary>
    /// How long the host lets a timer run, in seconds, by its id (0: no limit, it is never started). Kept as the options are.
    /// </summary>
    public Dictionary<int, double> TimerTimes { get; } = new();

    /// <summary>Whether only the steps that start a timer say how long it runs (<see cref="Card_Game_Engine.Engine.Actions.TimerActionParams.StepsSayTheTime"/>).</summary>
    public bool StepsSayTheTime(Card_Game_Engine.Engine.Timers.TimerDefinition timer) => (_timedBySteps ??= TimerDefinitions
        .Where(t => Card_Game_Engine.Engine.Actions.TimerActionParams.StepsSayTheTime(t, Rules.SelectMany(RuleItems.AllSteps))).Select(t => t.Id).ToHashSet()).Contains(timer.Id);

    /// <summary>The timers it is so for (null: not worked out yet for these rules).</summary>
    private HashSet<int>? _timedBySteps;

    /// <summary>
    /// Whether the host finds a timer among the options in the lobby. Where only the steps say how long it runs, all they can
    /// choose is no limit: nothing at all for one that has none (0).
    /// </summary>
    public bool HostMaySet(Card_Game_Engine.Engine.Timers.TimerDefinition timer) => timer.HostMaySet && !(timer.PlainSeconds == 0 && StepsSayTheTime(timer));

    /// <summary>The number the last question had (<see cref="Question.Number"/>).</summary>
    public int QuestionNumber { get; set; }

    /// <summary>The host changes how long a timer runs (before the game starts or after it ended). Null, or why not.</summary>
    public string? SetTimerTime(int timerId, double seconds)
    {
        if (Started && !Ended) return "The time can only be changed before the game starts.";
        if (Timer(timerId) is not { } timer || !HostMaySet(timer)) return "The time of that timer can't be changed.";
        if (double.IsNaN(seconds) || seconds < 0 || seconds > Card_Game_Engine.Engine.Timers.TimerDefinition.MostSeconds)
            return $"{timer.Shown}: choose a time up to 24 hours, or no limit.";
        if (seconds is > 0 and < Card_Game_Engine.Engine.Timers.TimerDefinition.ShortUnder)
            return $"{timer.Shown}: choose a second or more, or no limit.";
        if (seconds != 0 && seconds != timer.PlainSeconds && StepsSayTheTime(timer))
            return $"{timer.Shown}: the game says how long it runs each time it starts. Choose that, or no limit.";
        if (seconds == timer.PlainSeconds) TimerTimes.Remove(timerId);
        else TimerTimes[timerId] = seconds;
        return null;
    }

    /// <summary>How long a timer runs when it is started now: this once, as the host set it, or as the game says. 0: it isn't started.</summary>
    /// <param name="once">Another time for this start (a number or a formula; empty: none).</param>
    public double SecondsOf(Card_Game_Engine.Engine.Timers.TimerDefinition timer, string? once, ExpressionContext formulas)
    {
        double? byHost = timer.HostMaySet && TimerTimes.TryGetValue(timer.Id, out var chosen) ? chosen : null;
        if (byHost == 0) return 0;
        if (!string.IsNullOrWhiteSpace(once)) return Expression.Evaluate(once, formulas).AsNumber();
        if ((byHost ?? timer.PlainSeconds) is { } plain) return plain;
        if (string.IsNullOrWhiteSpace(timer.Time)) throw new ArgumentException($"{timer.Shown}: how long it runs isn't said.");
        return Expression.Evaluate(timer.Time, formulas).AsNumber();
    }

    /// <summary>v0.58's kept seat: the player left the running game, and no bot plays on for them.</summary>
    public bool HasLeft(int playerId) => Seats.Of(playerId) is { ByBot: false } && GetBot(playerId) == null && GetUserIdForPlayer(playerId) == null;

    /// <summary>v0.60: nobody can answer for this seat: its player left, or nobody ever sat there. (A room without any people, a pretend one, has no such seats.)</summary>
    public bool NobodyPlays(int playerId) => HasLeft(playerId) || (UserPlayerAssociations.Count > 0 && GetBot(playerId) == null && GetUserIdForPlayer(playerId) == null);

    // ---- Rule paths ----

    private Dictionary<Rule, string> _rulePaths = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// A rule's own place among the rules as they run: "15", "15.9" (null for a rule not in the game). It tells one
    /// rule from another (breakpoints, counting); people are told <see cref="RuleNumber"/>, the builder's number.
    /// </summary>
    public string? RulePath(Rule rule) => _rulePaths.GetValueOrDefault(rule);

    private Dictionary<Rule, string> _ruleNumbers = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// A rule's number in the game file, for telling people about it. The same as its path, except for the
    /// copies of a rule written once for each row of a table (v0.45): they all carry the number of that one rule.
    /// </summary>
    public string? RuleNumber(Rule rule) => _ruleNumbers.GetValueOrDefault(rule) ?? RulePath(rule);

    private readonly Dictionary<Rule, List<string>> _ruleRows = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// v0.54: what to call a rule when telling people about it: its description or, without one, what starts it (an
    /// inner rule: its condition), with every row it was made for ("Draws a card (Player 2)"). Null: nothing to say.
    /// </summary>
    public string? RuleTitle(Rule rule)
    {
        // A copy of a rule without a description has only its row's name as one
        var own = string.IsNullOrWhiteSpace(rule.Description) || rule.Description == rule.RowLabel ? null : rule.Description;
        var text = own;
        if (text == null)
        {
            var starts = string.Join(" or ", rule.Triggers.Select(t => Sentences.Describe(t, this)));
            text = !rule.Otherwise ? starts : starts == "" ? "Otherwise" : $"Otherwise: {starts}";
        }

        var rows = (_ruleRows.GetValueOrDefault(rule) ?? new()).Where(r => own == null || r != rule.RowLabel).Distinct().ToList();
        if (rows.Count > 0) text = $"{text} ({string.Join(", ", rows)})".Trim();
        return text == "" ? null : text;
    }

    /// <summary>v0.54: only the rows a rule was made for ("Player 2"); null: it is not a copy for a row.</summary>
    public string? RuleRow(Rule rule) =>
        _ruleRows.GetValueOrDefault(rule) is { Count: > 0 } rows ? string.Join(", ", rows.Distinct()) : null;

    /// <summary>The rows each rule was made for: its own and those of the rules and blocks it is inside.</summary>
    private void KeepRuleRows()
    {
        void Keep(Rule rule, List<string> outer)
        {
            var rows = rule.RowLabel == null || outer.LastOrDefault() == rule.RowLabel ? outer : outer.Append(rule.RowLabel).ToList();
            _ruleRows[rule] = rows;
            Walk(rule.Actions, rows);
        }

        void Walk(List<Action>? items, List<string> rows)
        {
            foreach (var item in items ?? new())
            {
                if (item.Rule != null) Keep(item.Rule, rows);
                else if (item.Actions != null) Walk(item.Actions, item.RowLabel == null ? rows : rows.Append(item.RowLabel).ToList());
            }
        }

        _ruleRows.Clear();
        foreach (var rule in Rules) Keep(rule, new());
    }

    private static IEnumerable<(Rule Rule, string Number)> FileNumbers(List<Rule> rules, string prefix) =>
        RuleItems.Numbered(rules).Select(r => (r.Rule, prefix + r.Number));

    /// <summary>Every rule with its path, in order, inner rules after their rule.</summary>
    public IEnumerable<(Rule Rule, string Path)> AllRules()
    {
        IEnumerable<(Rule, string)> Walk(IEnumerable<Rule> rules, string prefix)
        {
            var i = 0;
            foreach (var rule in rules)
            {
                var path = prefix + ++i;
                yield return (rule, path);
                foreach (var inner in Walk(rule.InnerRules, path + "."))
                    yield return inner;
            }
        }

        return Walk(Rules, "");
    }

    /// <summary>The game ended or not, as a saved state says (see <see cref="GameState"/>).</summary>
    internal void RestoreEnd(bool ended, string? title, string? text, WhoWon won, string? ending)
    {
        Ending = ending;
        Ended = ended;
        EndTitle = title;
        EndText = text;
        Won = won;
    }

    /// <summary>Card moves, shuffles and pauses since the last broadcast, for the board to animate (then cleared).</summary>
    public List<RecordedMotion> PendingMotions { get; } = new();

    /// <summary>Counts the actions rules run: each one is a step the board animates on its own.</summary>
    public int MotionStep { get; set; }

    /// <summary>
    /// v0.58: counts the games set up in this room (another game or variant, back to the lobby, Restart): a new number tells
    /// the browsers that whatever the last game still shows is over.
    /// </summary>
    public int GameNumber { get; private set; }

    /// <summary>v0.56: counts what is sent to players; works out what their taps would move first (Rehearsal).</summary>
    public int Updates { get; set; }

    /// <summary>The last update each person got: what was worked out for an earlier one is left out.</summary>
    public System.Collections.Concurrent.ConcurrentDictionary<string, int> LastUpdate { get; } = new();
    public Card_Game_Engine.Engine.Running.Rehearsal Rehearsal { get; } = new();

    /// <summary>v0.56: which action of the step runs now (0 = the first): steps that play at the same time are one step.</summary>
    public int MotionPart { get; set; }

    /// <summary>v0.55: the table after each step since the last broadcast, for the board to play the steps on.</summary>
    public TableSteps Table { get; }

    /// <summary>Until when people are still watching the last update's animation (bots wait for it).</summary>
    public DateTime AnimationBusyUntil { get; set; } = DateTime.MinValue;

    /// <summary>The game's default card variables (Rank, Suit, Color) with its changes; the standard deck's by default.</summary>
    public CardColumns Columns { get; set; } = CardColumns.Standard;

    private CardValueTable? _cardValues;

    /// <summary>
    /// The fixed value of every card variable for every card (worked out on first use). A new game replaces it
    /// with <see cref="CardValueTable.Build"/>, which also reports formula problems.
    /// </summary>
    public CardValueTable CardValues
    {
        get => _cardValues ??= new CardValueTable(this);
        set => _cardValues = value;
    }

    /// <summary>The game's name and default look, sent to players as they are.</summary>
    public string? GameName { get; set; }

    /// <summary>v0.54: the words behind "How to play" on the table, of the way the room plays; null: the game has none.</summary>
    public Card_Game_Engine.Models.HowToPlayView? HowToPlay { get; set; }

    /// <summary>
    /// False from Save &amp; play until the host presses Start game (Game Start runs once). Until then players see
    /// the lobby, and nobody (bots included) can press buttons or move cards.
    /// </summary>
    public bool Started { get; set; }

    public Card_Game_Engine.Engine.Appearance.GameAppearance? Appearance { get; set; }

    /// <summary>How the table is sized on screen (v0.39); null = as before.</summary>
    public Card_Game_Engine.Engine.Appearance.BoardSettings? Board { get; set; }

    /// <summary>Who may move cards by hand (permissions module; empty when the module is off).</summary>
    public Card_Game_Engine.Engine.Permissions.MovePermissionSettings Permissions { get; set; } = new();

    /// <summary>
    /// Sets the room up for a game (Save &amp; play): board and starting deck, players, buttons, rules, modules,
    /// teams, variables, permissions, look; not started yet. Returns the card value problems to report.
    /// </summary>
    /// <param name="keepVariant">The file is the room's own, set up for the variant just picked (SetVariant).
    /// Otherwise a game sent to the room starts at the game itself, whatever was played before.</param>
    public List<string> LoadGame(global::CreateGame createGame, bool keepVariant = false)
    {
        // A game with variants (v0.43): the room keeps the whole file and plays the chosen variant of it
        if (createGame.Variants is { Count: > 0 })
        {
            GameFile = createGame;
            if (!keepVariant || createGame.Variants.All(v => v.Id != VariantId)) VariantId = null;
            var (game, problems, warnings) = Card_Game_Engine.Engine.Variants.VariantGames.Of(createGame, VariantId);
            if (game == null) (game, VariantId) = (Card_Game_Engine.Engine.Variants.VariantGames.Of(createGame, null).Game ?? createGame, null);
            var found = LoadPlain(game);
            found.AddRange(problems);
            found.AddRange(warnings);
            return found;
        }

        // The saved game of a variant set up again (restart, back to the lobby) keeps its file
        if (!ReferenceEquals(createGame, SavedGame)) (GameFile, VariantId) = (null, null);
        return LoadPlain(createGame);
    }

    /// <summary>The game as sent, variants included, when it has any (null: a game with no variants).</summary>
    public global::CreateGame? GameFile { get; private set; }

    /// <summary>The variant the room plays (null: the game itself).</summary>
    public string? VariantId { get; private set; }

    /// <summary>The host picks a variant in the lobby (or after the game ended): the room is set up for it.</summary>
    /// <param name="found">What loading the variant found for the host to look at (as LoadGame gives).</param>
    public string? SetVariant(string? variantId, out List<string> found)
    {
        found = new();
        if (Started && !Ended) return "The variant can only be changed before the game starts.";
        if (GameFile == null) return "This game has no variants.";
        variantId = string.IsNullOrWhiteSpace(variantId) ? null : variantId;
        if (variantId != null && GameFile.Variants!.All(v => v.Id != variantId)) return "This game has no such variant.";
        VariantId = variantId;
        found = LoadGame(GameFile, keepVariant: true);
        // Seats the variant does not have lose their player and their bot
        UserPlayerAssociations.RemoveAll(a => GetPlayer(a.PlayerId) == null);
        Bots.RemoveAll(b => GetPlayer(b.PlayerId) == null);
        return null;
    }

    /// <summary>The loaded game's own tables (v0.45; none: an empty list), as formulas read them.</summary>
    public Card_Game_Engine.Engine.Tables.GameTables Tables
    {
        get => _tables ??= new Card_Game_Engine.Engine.Tables.GameTables(null, this);
        private set => _tables = value;
    }

    private Card_Game_Engine.Engine.Tables.GameTables? _tables;

    /// <summary>The loaded game's own functions (v0.47; none: an empty list), as formulas ask them.</summary>
    public GameFunctions Functions { get; private set; } = new(null);

    private List<string> LoadPlain(global::CreateGame file)
    {
        // "For each row" parts are opened out into ordinary ones; the room keeps the game as it was sent
        var (createGame, openingProblems) = Card_Game_Engine.Engine.Tables.TableOpening.Open(file);
        // A choice whose number is a formula (v0.45): worked out for the players this way to play has
        openingProblems.AddRange(Card_Game_Engine.Engine.Variables.OptionNumbers.WorkOut(createGame));

        // Another game in the room: the options chosen for the last one mean nothing to it.
        if (SavedGame != null && (createGame.Name ?? "").Trim() != (SavedGame.Name ?? "").Trim())
        {
            Options.Clear();
            TimerTimes.Clear();
            SeatsOpenByHost = null;
        }

        // The grid first, then the starting deck on it
        var setupProblems = CardContainerService.ClearAndCreateEmptyGrid(createGame.Width, createGame.Height,
            createGame.Grid);
        Columns = new CardColumns(createGame.CardColumns);
        setupProblems.AddRange(Columns.Problems());
        try
        {
            CardContainerService.SetStartingDeck(createGame.StartingDeck, createGame.StartingPosition, Columns);
        }
        catch (ArgumentException e)
        {
            setupProblems.Add($"The deck can't be set up, so the game has no cards: {e.Message}");
        }
        KnownCards.SetUp(createGame.StartingPosition);

        LayLastCards();
        GameNumber++;
        Said = Said.Nothing;
        PendingMotions.Clear();
        TimerMoves = new();
        Table.Forget(); // (AnimationBusyUntil stays: the browsers still play what they were sent, then this)

        Players = createGame.Players;
        Seats.Only(Players.Select(p => p.Id));
        ManualTriggers = createGame.ManualTriggers;
        UpdateRules(createGame.Rules);
        Modules = EngineModules.Resolve(createGame.Modules, createGame.Rules, EngineModules.UsedBySetup(createGame));
        Teams = Team.Resolve(Modules.Contains(Card_Game_Engine.Engine.Modules.Teams), createGame.Teams, Players);
        Variables = Modules.Contains(Card_Game_Engine.Engine.Modules.Variables) ? createGame.Variables ?? new() : new();
        ManualTrigger.TypePicks(ManualTriggers, Variables);
        Permissions = Modules.Contains(Card_Game_Engine.Engine.Modules.Permissions)
            ? createGame.Permissions ?? new Card_Game_Engine.Engine.Permissions.MovePermissionSettings()
            : new Card_Game_Engine.Engine.Permissions.MovePermissionSettings();
        GameName = string.IsNullOrWhiteSpace(createGame.Name) ? null : createGame.Name.Trim();
        HowToPlay = Card_Game_Engine.Models.HowToPlayView.Of(createGame);
        Started = false;
        Ended = false;
        AllowUndo = createGame.AllowUndo;
        _undo.Clear();
        Chance.Forget();
        Log.Clear();
        Debugger?.ClearHistory();
        RuleService.StartOver();
        Timers.Clear();
        TimerDefinitions = createGame.Timers?.ToList() ?? new List<Card_Game_Engine.Engine.Timers.TimerDefinition>();
        _timedBySteps = null;
        Memory = null;
        Opening = null;
        Judge = null;
        BotGoal = createGame.BotGoal?.Select(l => l.Trim()).Where(l => l != "").ToList() ?? new List<string>();
        EndTitle = null;
        EndText = null;
        Won = WhoWon.NotSaid;
        Ending = null;
        SavedGame = file;
        Tables = new Card_Game_Engine.Engine.Tables.GameTables(createGame.Tables, this);
        Functions = new GameFunctions(createGame.Functions);
        _reportedProblems.Clear();
        PendingProblems.Clear();
        Notes.Clear();
        NotesChanged = true;
        Appearance = createGame.Appearance;
        Board = Card_Game_Engine.Engine.Appearance.BoardSettings.ForTable(createGame.Board);
        // Kept as cleaned, so a restart or the host's reload gets the same pictures back
        file.Pictures = createGame.Pictures = Pictures = Card_Game_Engine.Engine.Appearance.GamePictures.Clean(createGame.Pictures, setupProblems);
        file.Files = createGame.Files = Files = Card_Game_Engine.Engine.Files.GameFiles.Clean(createGame.Files, setupProblems);
        file.Effects = createGame.Effects = Effects = Card_Game_Engine.Engine.Effects.GameEffects.Clean(createGame.Effects, setupProblems);
        setupProblems.AddRange(openingProblems);
        FormulaNames = Expression.MultiWordNames(Players, Teams, Variables.Concat(Columns.All));
        PlainStarts();
        (CardValues, var problems) = CardValueTable.Build(this);
        setupProblems.AddRange(problems);
        SetCardInfo();
        StartValues.WorkOut(this, starting: false); // (a formula may read the cards' values)
        CardShows = new Card_Game_Engine.Engine.CardShows.CardShowValues(this, createGame.CardShows);
        _playerCells = PlayerCells.Of(this);
        return setupProblems;
    }

    /// <summary>v0.55: the cells players use themselves (null: every one). A game's settings don't change while it is played.</summary>
    private HashSet<int>? _playerCells;

    private bool IsQuiet(GridItem item) => item.Outline switch
    {
        CellOutlineEnum.Always => false,
        CellOutlineEnum.Never => true,
        _ => _playerCells?.Contains(item.Id) == false,
    };

    /// <summary>
    /// Writes on every card what players read when they point at it face up: the creator's card variables they may
    /// see and, in a game that changed the default ones, those too. A standard game with no card variables adds
    /// nothing (the picture says it all). Written again when a rule changes a card's values (v0.51).
    /// </summary>
    public void SetCardInfo()
    {
        var shown = (Columns.Changed
                ? Columns.All.Where(d => d.Id != CardBuiltIns.NameId && Columns.ShownToPlayers(d))
                : Enumerable.Empty<VariableDefinition>())
            .Concat(Variables.Where(v => v.Scope == VariableScopeEnum.Card &&
                                         v.Visibility.Audiences.Contains(AudienceEnum.All)))
            .ToList();
        if (shown.Count == 0) return;

        foreach (var card in Grid.SelectMany(g => g.Cards))
        {
            var lines = new List<string>();
            foreach (var def in shown)
            {
                try
                {
                    var stored = CardBuiltIns.IsBuiltIn(def) ? Columns.Stored(def, card, this) : CardValues.Get(card, def);
                    lines.Add($"{def.Shown}: {Card_Game_Engine.Engine.Variables.VariableValues.Display(def, stored, Players)}");
                }
                catch (ExpressionException)
                {
                    // already reported by CardValueTable.Build; the card just doesn't show this value
                }
            }

            card.Info = lines.Count > 0 ? string.Join("\n", lines) : null;
        }
    }

    /// <summary>v0.55: the values the game draws on its cards (null before a game is loaded).</summary>
    public Card_Game_Engine.Engine.CardShows.CardShowValues? CardShows { get; private set; }

    /// <summary>The game as Save &amp; play sent it: Restart / Play again rebuild from it.</summary>
    public global::CreateGame? SavedGame { get; private set; }

    /// <summary>The loaded game's own card pictures (null: none). Sent to a player once, never with a move.</summary>
    public Card_Game_Engine.Engine.Appearance.GamePictures? Pictures { get; private set; }

    /// <summary>v0.57: the loaded game's own files (null: none): what they are, sent to a player with the pictures.</summary>
    public Dictionary<string, Card_Game_Engine.Engine.Files.GameFile>? Files { get; private set; }

    /// <summary>v0.59: the game's own effects by id.</summary>
    public Dictionary<string, Card_Game_Engine.Engine.Effects.GameEffect>? Effects { get; private set; }

    /// <summary>v0.57: those files themselves, as the host's browser sent them. They stay for a restart and for the game's other ways to play.</summary>
    public Card_Game_Engine.Engine.Files.RoomFiles FileBytes { get; } = new();

    /// <summary>The game ended (End Game action): the win card shows, buttons and moves stop.</summary>
    public bool Ended { get; private set; }

    public string? EndTitle { get; private set; }
    public string? EndText { get; private set; }

    /// <summary>v0.58: who won, as End Game said it (<see cref="WhoWonEnum.NotSaid"/> while playing).</summary>
    public WhoWon Won { get; private set; } = WhoWon.NotSaid;

    /// <summary>v0.59: what End Game shows over the whole screen (null: automatic, see <see cref="Endings"/>).</summary>
    public string? Ending { get; private set; }

    public void End(string title, string text, WhoWon? won = null, string? ending = null)
    {
        Ending = ending;
        Ended = true;
        EndTitle = title;
        EndText = text;
        Won = won ?? WhoWon.NotSaid;
    }

    /// <summary>Play again / Restart: the saved game, set up again and started (Game Start runs).</summary>
    public List<string> Restart()
    {
        var problems = SetUpAgain();
        RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        return problems;
    }

    /// <summary>
    /// First half of <see cref="Restart"/>: the saved game set up again, every card back in the starting pile, and
    /// one motion per pile that had cards (all in one step) so the board shows the cards being collected before
    /// Game Start deals. The motions are only for the eye: no action ran, so no rule sees them. Started stays true
    /// because Game Start follows right away (the table, not the lobby, shows the collected cards).
    /// </summary>
    public List<string> SetUpAgain()
    {
        if (SavedGame == null) throw new InvalidOperationException("There is no game to restart.");
        var collect = CollectMotions(SavedGame.StartingPosition);
        var problems = new List<string>();
        Table.Across(() => problems = LoadGame(SavedGame), () => MotionStep);
        PendingMotions.AddRange(collect);
        Started = true;
        return problems;
    }

    /// <summary>
    /// Every pile with cards (other than the starting pile) flying back to it, as each viewer sees the pile now:
    /// its top card face up to whoever sees it there, a card back to everyone else.
    /// </summary>
    private List<RecordedMotion> CollectMotions(int startingPosition)
    {
        var motions = new List<RecordedMotion>();
        if (Grid.Count == 0 || startingPosition < 0 || startingPosition >= Grid.Count) return motions;
        var step = ++MotionStep;
        MotionPart = 0;
        for (var position = 0; position < Grid.Count; position++)
        {
            var cell = Grid[position];
            if (position == startingPosition || cell.Cards.Count == 0) continue;
            var top = cell.Cards[0];
            motions.Add(new RecordedMotion
            {
                Kind = CardMotionKindEnum.Move, Step = step, From = position, To = startingPosition,
                Count = cell.Cards.Count, Flying = MotionTiming.Flying(cell.Cards.Count, cell.Layout, Grid[startingPosition].Layout),
                CardIds = cell.Cards.Select(card => card.Id).Reverse().ToList(),
                TopCard = CardTransfer.Of(top),
                SeenBy = PlayersWhoSee(top, cell),
                SeenBySpectators = CanSee(top, cell, null),
                Spread = CellLayouts.ShowsSeveral(cell.Layout),
            });
        }

        return motions;
    }

    /// <summary>Multi-word names formulas may use without quotes ("Seat 1", "Round over"); set by LoadGame.</summary>
    public IReadOnlyList<string> FormulaNames { get; set; } = Array.Empty<string>();

    /// <summary>
    /// Puts every variable back to its starting value (at game creation and at Game Start). An option starts with
    /// the value chosen in the lobby; a Player option set to Random gets a random seat each time.
    /// </summary>
    /// <param name="starting">The game starts now: a starting value that asks chance (v0.61, random(1, 6)) is worked out, once.</param>
    public void ResetVariables(bool starting = false)
    {
        PlainStarts();
        StartValues.WorkOut(this, starting);
    }

    /// <summary>Every variable at its plain starting value, the options at what the host chose.</summary>
    private void PlainStarts()
    {
        VariableValues = VariableStore.Initial(Variables, Players, Teams);
        foreach (var def in Variables.Where(Asking.IsOption))
        {
            var value = ChosenOption(def);
            if (value == Asking.RandomSeat)
                value = Players.Count > 0 ? Players[Random.Next(Players.Count)].Id.ToString() : "";
            VariableValues.Set(def.Id, VariableStore.GameOwner, value);
        }
    }

    /// <summary>
    /// v0.41: the options the host chose in the lobby, by variable id (stored values, or Asking.RandomSeat). Kept
    /// by Play again, Restart and Save &amp; play of the same game; a value no longer allowed falls back to the default.
    /// </summary>
    public Dictionary<int, string> Options { get; } = new();

    /// <summary>The host chooses an option (before the game starts or after it ended). Null, or why not.</summary>
    public string? SetOption(int variableId, string? text)
    {
        if (Started && !Ended) return "Options can only be changed before the game starts.";
        var def = GetVariable(variableId);
        if (def == null || !Asking.IsOption(def)) return "That isn't one of this game's options.";
        try
        {
            Options[def.Id] = Asking.Check(def, text, Players, allowRandomSeat: true);
            // In the lobby the panels show what the game will start with (after it ended, its last values stay)
            if (!Started) ResetVariables();
            return null;
        }
        catch (ArgumentException e)
        {
            return e.Message;
        }
    }

    /// <summary>An option's value as chosen: the host's pick while it is allowed, else the starting value.</summary>
    public string ChosenOption(VariableDefinition def) =>
        Options.TryGetValue(def.Id, out var chosen) && Asking.Allowed(def, chosen, Players, allowRandomSeat: true)
            ? Asking.Check(def, chosen, Players, allowRandomSeat: true)
            : Card_Game_Engine.Engine.Variables.VariableValues.Initial(def, Players);

    /// <summary>The options as the lobby shows them, each with its chosen value.</summary>
    public List<AskField> OptionFields() => Variables.Where(Asking.IsOption)
        .Select(def => Asking.Field(def, ChosenOption(def), Players, withRandomSeat: def.Type == VariableTypeEnum.Player))
        .ToList();

    public VariableDefinition? GetVariable(int id) => Variables.FirstOrDefault(v => v.Id == id);

    /// <summary>Whether a viewer (null = a spectator) may read this variable's value for this owner (the game, a player or a team).</summary>
    public bool SeesVariable(VariableDefinition def, int owner, int? viewer) => def.Visibility.CanSee(viewer, def.Scope switch
    {
        VariableScopeEnum.Player => new List<int> { owner },
        VariableScopeEnum.Team => Players.Where(p => p.TeamId == owner).Select(p => p.Id).ToList(),
        _ => new List<int>(),
    }, GetTeamOf);

    /// <summary>The team id of a player, or null if unknown.</summary>
    public int? GetTeamOf(int playerId) => Players.FirstOrDefault(p => p.Id == playerId)?.TeamId;
    public RuleService RuleService { get; private set; }
    public CardContainerService CardContainerService { get; private set; }
    public PlayerService PlayerService { get; private set; }

    public List<GridTransferItem> GetTransferGrid(string userId)
    {
        var playerId = GetPlayerIdForUser(userId);
        CardShows?.Refresh();

        return Grid.Select(item =>
        {
            var cards = CardsOf(item, playerId);
            return new GridTransferItem
            {
                Id = item.Id,
                Mine = ShowsBigger(item, playerId),
                OwnerId = OwnerOf(item),
                TopCard = cards.TopCard,
                Cards = cards.Cards,
                Under = cards.Under,
                Count = cards.Count,
                Label = item.Label,
                Unused = item.Unused,
                SpanColumns = item.SpanColumns,
                SpanRows = item.SpanRows,
                CoveredBy = item.CoveredBy,
                Layout = item.Layout == CellLayoutEnum.Pile ? null : CellLayouts.Name(item.Layout),
                LastCard = item.Spots == null ? null : CellLayouts.Name(item.LastCard),
                Take = item.Take == CellTakeEnum.Top ? null : CellLayouts.Name(item.Take),
                CanReorder = CanReorder(item, playerId),
                Quiet = !item.Unused && IsQuiet(item),
                Hidden = !item.Unused && !CellShown.For(this, item, playerId),
            };
        }).ToList();
    }

    /// <summary>
    /// A cell's cards as one viewer sees them (null = a spectator). The board and every step of an update are made
    /// here and nowhere else, so a step can't show a card the board would hide.
    /// </summary>
    private CellCards CardsOf(GridItem item, int? playerId)
    {
        // A face-down card is sent without anything that identifies it (not even its id, which would let
        // a player follow a card they saw earlier): the browser only learns there is a card.
        CardTransfer Seen(Card card)
        {
            var seen = DetermineCardVisibility(card, item, playerId) ? CardTransfer.Of(card) : CardTransfer.FaceDown();
            seen.At = item.Spots?.Of(card.Id); // (it says where a card lies, never which one: CardSpots)
            return seen;
        }

        var topCard = item.Cards.FirstOrDefault();
        // Layouts that spread the cards out get as many as they show, from the top (each by the same rule).
        var shown = CellLayouts.ShowsSeveral(item.Layout)
            ? item.Cards.Take(CellLayouts.ShownCount(item.Layout)).Select(Seen).ToList()
            : null;
        // v0.61: of a pile those that show through the cards on them
        var through = shown == null ? ShownPlaces(item, playerId) : 1;
        return new CellCards(item.Id, topCard == null ? null : shown?[0] ?? Seen(topCard), shown, item.Cards.Count)
        {
            Under = through > 1 ? item.Cards.Take(through).Skip(1).Select(Seen).ToList() : null,
        };
    }

    /// <summary>
    /// v0.55: the table after each pending step as one user sees it: only the cells whose look changes for them, so a
    /// step never even tells that something happened to cards they can't see.
    /// </summary>
    public List<TableStepView> GetTransferSteps(string userId)
    {
        var playerId = GetPlayerIdForUser(userId);
        var played = Card_Game_Engine.Engine.Looks.Staging.Of(this);
        var moved = played.Motions.Select(m => m.Step).ToHashSet();
        var steps = new List<TableStepView>(played.Steps.Count);
        foreach (var step in played.Steps)
        {
            var cells = new List<CellCards>();
            var sorted = false;
            var had = new Dictionary<int, CardTransfer>();
            List<int>? opens = null;
            foreach (var change in step.Cells)
            {
                var before = CardsOf(change.Before, playerId);
                var after = CardsOf(change.After, playerId);
                if (after.LooksLike(before)) continue;
                cells.Add(after);
                sorted |= after.SortedFrom(before, Pictures);
                foreach (var card in before.Seen) had[card.Id] = card;
                if (Opens(change)) (opens ??= new()).Add(change.After.Id);
            }

            var scores = step.Values.Count == 0 ? null : GetScores(playerId, step.Now, step.Values);
            if (cells.Count == 0 && scores is not { Count: > 0 }) continue;
            // Values that change one after another with nothing to watch in between change at once
            if (cells.Count == 0 && steps.Count > 0 && steps[^1] is { Cells.Count: 0 } last &&
                !Enumerable.Range(last.Step, step.Step - last.Step + 1).Any(moved.Contains))
            {
                last.Scores!.RemoveAll(old => scores!.Any(now => now.VariableId == old.VariableId && now.OwnerId == old.OwnerId));
                last.Scores.AddRange(scores!);
                steps[^1] = last with { Step = step.Step };
                continue;
            }

            // A card this viewer saw before the step and still sees, telling other numbers
            var changes = CardShows is not { Shows.Count: > 0 } shows ? new() : cells.SelectMany(c => c.Seen)
                .Where(card => had.ContainsKey(card.Id)).Select(card => shows.ChangeOf(had[card.Id].Shows, card.Shows)).ToList();
            steps.Add(new TableStepView(step.Step, cells, sorted, changes.Select(c => c.Ms).DefaultIfEmpty(0).Max(), opens, scores is { Count: > 0 } ? scores : null,
                step.Sorting?.Animation ?? 0, sorted ? step.Sorting?.Sound : null, changes.Any(c => c.Later)));
        }

        return MotionTiming.ValueTimes(steps);
    }

    /// <summary>
    /// The values outside the cards a viewer (null = a spectator) may see, ready to show: all of them as they are, or
    /// <paramref name="only"/> these, as they were in <paramref name="then"/> (a step on the way).
    /// </summary>
    public List<VariableValueDto> GetScores(int? viewer, VariableStore? then = null, HashSet<(int Variable, int Owner)>? only = null)
    {
        if (StillReads(viewer) is { } still) then = still;
        var result = new List<VariableValueDto>();
        foreach (var def in Variables)
        {
            foreach (var owner in VariableStore.OwnersOf(def, Players, Teams))
            {
                if (only != null && !only.Contains((def.Id, owner)) || !SeesVariable(def, owner, viewer)) continue;
                var value = (then ?? VariableValues).Get(def.Id, owner) ?? "";
                result.Add(new VariableValueDto(def.Id, def.Shown, def.Scope, owner,
                    Card_Game_Engine.Engine.Variables.VariableValues.Display(def, value, Players)));
            }
        }

        return result;
    }

    /// <summary>
    /// v0.56: a hand that was dealt from nothing: a fan, or a row only some players see, that was empty and now holds three
    /// cards or more. Its cards come one by one (MoveTiming.DealGap).
    /// </summary>
    private static bool Opens(Card_Game_Engine.Engine.Running.CellChange change) =>
        change.Before.Cards.Count == 0 && change.After.Cards.Count >= 3 &&
        (change.After.Layout == CellLayoutEnum.Fan ||
         (change.After.Layout == CellLayoutEnum.Row && change.After.Visibility == GridItemVisibility.Specific));

    /// <summary>v0.58: whose hand a cell is (null: nobody's), worked out once: a cell's viewers don't change while playing.</summary>
    internal int? HandOf(GridItem item)
    {
        if (_hands == null || _hands.Length != Grid.Count) _hands = Grid.Select(OwnerOf).ToArray();
        return _hands[item.Id];
    }

    private int?[]? _hands;

    /// <summary>The one player who sees a cell's cards when no one else does (a hand), or null.</summary>
    private int? OwnerOf(GridItem item)
    {
        if (item.Visibility != GridItemVisibility.Specific) return null;
        var seers = Players.Where(p => item.VisibleTo.Contains(p.Id) || (GetTeamOf(p.Id) is { } team && item.VisibleToTeams.Contains(team)))
            .Select(p => p.Id).ToList();
        return seers.Count == 1 ? seers[0] : null;
    }

    /// <summary>
    /// v0.39, Fill the table: whether this viewer's board draws the cell's cards bigger (BoardSettings.BiggerCards):
    /// a cell only they may see ("mine", the default), or one they may see with other named players or a team
    /// ("group"). A cell everyone sees never counts. Sent whether or not the game fills the table (v0.41): each player
    /// may switch Fill the table on or off on their own screen, and the board uses it only when filling.
    /// </summary>
    private bool ShowsBigger(GridItem item, int? playerId)
    {
        if (playerId is not int me || item.Visibility != GridItemVisibility.Specific)
            return false;
        var seers = Players.Where(p => item.VisibleTo.Contains(p.Id) || (GetTeamOf(p.Id) is { } team && item.VisibleToTeams.Contains(team)))
            .Select(p => p.Id).ToHashSet();
        if (!seers.Contains(me)) return false;
        return (Board?.BiggerCards ?? "mine") switch
        {
            "group" => true,
            "none" => false,
            _ => seers.Count == 1,
        };
    }

    /// <summary>
    /// The pending motions as one user may see them. A motion names the card only when it is now on top of its
    /// destination and face up for this user, exactly what their board shows anyway.
    /// </summary>
    public List<CardMotion> GetTransferMotions(string userId)
    {
        // Too much to watch: the board jumps to the end, so there is nothing to play
        if (Table.TooMany) return new();
        var playerId = GetPlayerIdForUser(userId);
        var played = Card_Game_Engine.Engine.Looks.Staging.Of(this);
        var motions = new List<CardMotion>(played.Motions.Count);
        foreach (var motion in played.Motions)
        {
            if (motion.Kind == CardMotionKindEnum.Flip)
            {
                // A turned card is news only to those whose view of it changes; they know its face either way
                var before = playerId is { } b ? motion.SeenBefore.Contains(b) : motion.SeenBeforeBySpectators;
                var after = playerId is { } a ? motion.SeenBy.Contains(a) : motion.SeenBySpectators;
                if (before != after)
                    motions.Add(new CardMotion(motion.Kind, motion.Step, motion.From, motion.To, 1, motion.Under ? null : motion.TopCard,
                        Index: motion.Index, FaceUp: after, Sound: motion.Look.Sound, Animation: motion.Look.Animation));
                continue;
            }

            if (motion.Kind == CardMotionKindEnum.Peek)
            {
                // Only for those who see the card neither before nor after: that it was looked at, never what it is
                if (playerId is { } o ? !motion.SeenBefore.Contains(o) && !motion.SeenBy.Contains(o)
                        : !motion.SeenBeforeBySpectators && !motion.SeenBySpectators)
                    motions.Add(new CardMotion(motion.Kind, motion.Step, motion.From, motion.To, 1, null, Index: motion.Index, Animation: motion.Look.Animation));
                continue;
            }

            if (motion.Effect is { } effect)
            {
                if (effect.View(this, playerId, on => LaysAt(on, motion.Step, played.Steps)) is { } view)
                    motions.Add(new CardMotion(motion.Kind, motion.Step, -1, null, 0, null, Part: motion.Part, Effect: view));
                continue;
            }

            // The face only for someone who could see the card when it landed (decided then, by the same rule
            // as the board); everyone else sees a card back fly.
            var saw = playerId is { } p ? motion.SeenBy.Contains(p) : motion.SeenBySpectators;
            var card = motion.TopCard != null && saw ? motion.TopCard : null;
            var cards = motion.Landed?.Select(landed =>
                (playerId is { } id ? landed.SeenBy.Contains(id) : landed.SeenBySpectators)
                    ? landed.Card
                    : CardTransfer.FaceDown()).ToList();
            var (places, landsAt) = PlacesOf(motion, played.Steps);
            motions.Add(new CardMotion(motion.Kind, motion.Step, motion.From, motion.To, motion.Count, card,
                motion.Seconds, cards, Places: places, LandsAt: landsAt, Flying: motion.Flying,
                Leaves: motion.Look.Leaves, Travels: motion.Look.Travels, Lands: motion.Look.Lands, Part: motion.Part,
                Spread: motion.Spread, OffPile: motion.OffPile, Swap: motion.Swap,
                Faces: motion.Shown?.Select(shown =>
                    (playerId is { } v ? shown.SeenBy.Contains(v) : shown.SeenBySpectators) ? shown.Card : CardTransfer.FaceDown()).ToList(),
                Picker: motion.Picker, Sound: motion.Look.Sound, Animation: motion.Look.Animation, Hushed: motion.Look.Hushed,
                GlideMs: motion.Look.Animation == Card_Game_Engine.Engine.Looks.MoveLooks.Glides ? motion.GlideMs : 0));
        }

        return motions;
    }

    /// <summary>v0.59: where the card of an effect lay before its step: the effect plays first, then what else the step does.</summary>
    private static (int Cell, int Place) LaysAt(Card_Game_Engine.Engine.Effects.EffectOn on, int step, IReadOnlyList<Card_Game_Engine.Engine.Running.TableStep> steps)
    {
        foreach (var change in steps.FirstOrDefault(s => s.Step == step)?.Cells ?? new())
            if (change.Before.Cards.FindIndex(card => card.Id == on.CardId) is var place && place >= 0) return (change.Before.Id, place);
        return (on.Cell!.Value, on.Place);
    }

    /// <summary>
    /// Where a move's cards lay before its step and lie after it (places in the cell, 0 = top, never which cards they
    /// are). One action may make several moves, so this is read off the table around the whole step.
    /// </summary>
    private static (List<int>? From, List<int>? To) PlacesOf(RecordedMotion motion, IReadOnlyList<Card_Game_Engine.Engine.Running.TableStep> steps)
    {
        var changes = steps.FirstOrDefault(s => s.Step == motion.Step)?.Cells;
        List<int>? Find(GridItem? cell) => cell == null
            ? null
            : motion.CardIds.Select(id => cell.Cards.FindIndex(card => card.Id == id)).ToList();

        var from = Find(changes?.FirstOrDefault(c => c.Before.Id == motion.From)?.Before)
                   ?? (motion.Places.Count > 0 ? motion.Places : null);
        var to = changes?.FirstOrDefault(c => c.After.Id == motion.To)?.After;
        return (from, to != null && CellLayouts.ShowsSeveral(to.Layout) ? Find(to) : null);
    }

    /// <summary>
    /// How many cards of a cell, from the top, are on this viewer's board (null = a spectator): every card of a spread-out cell
    /// (up to its most), the top card of a pile and what shows through it (v0.61, <see cref="SeeThrough"/>). What lies under
    /// them the viewer is not shown, whatever its visibility (see CardsOf).
    /// </summary>
    public int ShownPlaces(GridItem cell, int? playerId)
    {
        if (cell.Cards.Count < 2 || CellLayouts.ShowsSeveral(cell.Layout)) return Math.Min(cell.Cards.Count, CellLayouts.ShownCount(cell.Layout));
        return !SeeThrough.May(cell.Cards[0], Pictures) ? 1 : SeeThrough.Shown(cell.Cards, Pictures, card => CanSee(card, cell, playerId));
    }

    /// <summary>v0.61: the most cards of a cell that anybody may be shown now.</summary>
    public int MostPlaces(GridItem cell) => CellLayouts.ShowsSeveral(cell.Layout)
        ? Math.Min(cell.Cards.Count, CellLayouts.ShownCount(cell.Layout)) : SeeThrough.MayShow(cell.Cards, Pictures);

    /// <summary>v0.60: how fast cards move for this person: a player's own choice, else the game's (who only watches keeps nobody waiting).</summary>
    public string? MoveSpeedOf(string userId) =>
        GetPlayerIdForUser(userId) != null && GetUser(userId)?.MoveSpeed is { } own ? own : Appearance?.AnimationSpeed;

    /// <summary>Whether this player (null = a spectator) sees the card face up where it lies.</summary>
    public bool CanSee(Card card, GridItem cell, int? playerId) => DetermineCardVisibility(card, cell, playerId);

    /// <summary>v0.56: whether this player (null = a spectator) sees the cards a cell shows by itself (a card may say otherwise).</summary>
    public bool SeesCell(GridItem cell, int? playerId) => cell.Visibility switch
    {
        GridItemVisibility.Visible => true,
        GridItemVisibility.Hidden => false,
        _ => SeesSpecific(cell.VisibleTo, cell.VisibleToTeams, playerId),
    };

    /// <summary>
    /// v0.56: whose board shows the card's face where it lies in the cell (<paramref name="place"/>, 0 = top): of a pile only the
    /// top card and what shows through it are there to see, whatever the visibility of those under them.
    /// </summary>
    public (HashSet<int> Players, bool Spectators) ShownTo(Card card, GridItem cell, int place)
    {
        bool Shown(int? viewer) => place < ShownPlaces(cell, viewer) && CanSee(card, cell, viewer);
        return place < 0 || place >= MostPlaces(cell) ? (new(), false) : (Players.Where(p => Shown(p.Id)).Select(p => p.Id).ToHashSet(), Shown(null));
    }

    /// <summary>The players who see the card face up where it lies.</summary>
    public HashSet<int> PlayersWhoSee(Card card, GridItem cell)
    {
        return Players.Where(p => DetermineCardVisibility(card, cell, p.Id)).Select(p => p.Id).ToHashSet();
    }

    /// <summary>
    /// Whether a viewer sees a card face up: Visible / Hidden, Specific (listed players or members of listed
    /// teams), or Cell (whatever the cell it lies in says). Spectators only see what is visible to all.
    /// </summary>
    private bool DetermineCardVisibility(Card card, GridItem gridItem, int? playerId)
    {
        return card.Visibility switch
        {
            CardVisibilityEnum.Visible => true,
            CardVisibilityEnum.Hidden => false,
            CardVisibilityEnum.Specific => SeesSpecific(card.VisibleTo, card.VisibleToTeams, playerId),
            CardVisibilityEnum.Cell => gridItem.Visibility switch
            {
                GridItemVisibility.Visible => true,
                GridItemVisibility.Hidden => false,
                _ => SeesSpecific(gridItem.VisibleTo, gridItem.VisibleToTeams, playerId),
            },
            _ => true,
        };
    }

    /// <summary>
    /// v0.39: a player may drag the cards of a cell into their own order when the cell lets players reorder, spreads
    /// its cards (a pile shows only its top) and the player sees the cell's cards.
    /// </summary>
    public bool CanReorder(GridItem cell, int? playerId) =>
        cell.Reorder && playerId is int p && CellLayouts.ShowsSeveral(cell.Layout) && cell.Visibility switch
        {
            GridItemVisibility.Visible => true,
            GridItemVisibility.Hidden => false,
            _ => SeesSpecific(cell.VisibleTo, cell.VisibleToTeams, p),
        };

    /// <summary>
    /// v0.39: a player drags one card of a cell to another place in it (0 = the top). Not a move: no rule sees
    /// it and it isn't undone on its own. False (nothing changed) when the player may not, or the card isn't there.
    /// </summary>
    public bool ReorderCard(int playerId, int cellId, int cardId, int toIndex)
    {
        if (cellId < 0 || cellId >= Grid.Count || !CanReorder(Grid[cellId], playerId)) return false;
        var cards = Grid[cellId].Cards;
        var from = cards.FindIndex(c => c.Id == cardId);
        if (from < 0) return false;
        var to = Math.Clamp(toIndex, 0, cards.Count - 1);
        if (to == from) return false;
        var card = cards[from];
        cards.RemoveAt(from);
        cards.Insert(to, card);
        ThrowAnew(Grid[cellId]);
        LayLastCards();
        return true;
    }

    /// <summary>
    /// v0.61: after every change of the table: where another card is the last one of a cell now, it lies somewhere else
    /// (<see cref="CardSpots"/>). Nobody looks at a pretend room.
    /// </summary>
    public void LayLastCards()
    {
        if (IsPretend || !CardContainerService.HasSpots) return;
        foreach (var cell in Grid) cell.Spots?.Lay(cell.Cards);
    }

    /// <summary>
    /// v0.61: the cards of this cell were put in another order where they lie. When somebody may not see them all, every one
    /// gets a new spot, whatever the order is now: one that stayed where it was would be known again.
    /// </summary>
    public void ThrowAnew(GridItem cell)
    {
        if (cell.Spots != null && !cell.Cards.All(card => CanSee(card, cell, null))) cell.Spots.Forget();
    }

    private bool SeesSpecific(List<int> players, List<int> teams, int? playerId) =>
        playerId is { } p && (players.Contains(p) || (GetTeamOf(p) is { } team && teams.Contains(team)));

    public List<ManualTrigger> GetManualTriggersByUser(string userId)
    {
        // If the user has no assigned player, they see nothing (e.g., spectators)
        var playerId = GetPlayerIdForUser(userId);
        if (playerId == null)
            return new List<ManualTrigger>();

        return GetManualTriggersByPlayer(playerId.Value);
    }

    public List<ManualTrigger> GetManualTriggersByPlayer(int playerId)
    {
        // Copies, each saying whether the button works for this player right now. Buttons not shown right now
        // (Shown when is false) and buttons set to hide while unavailable are left out, so the player never sees them.
        return ManualTriggers
            .Where(t => IsManualTriggerFor(t, playerId) && IsManualTriggerShown(t, playerId))
            .Select(t => new ManualTrigger
            {
                Id = t.Id, Name = t.Name, Description = t.Description, VisibleTo = WorkedOut(t, playerId),
                AvailableWhen = t.AvailableWhen, ShownWhen = t.ShownWhen, WhenUnavailable = t.WhenUnavailable,
                BotsPress = t.BotsPress, StartsWith = t.StartsWith, Picks = WorkedOutPicks(t, playerId), ReadyWhen = t.ReadyWhen,
                AlwaysConfirm = t.AlwaysConfirm, Keys = Card_Game_Engine.Engine.Picks.KeyNames.Usable(t.Keys), HideKeys = t.HideKeys,
                Available = IsManualTriggerAvailable(t, playerId),
            })
            .Where(t => t.Available == true || t.WhenUnavailable != ButtonWhenUnavailableEnum.Hide)
            .ToList();
    }

    /// <summary>
    /// Whether a button is one of this player's: they are in its "visible to", by number or worked out (v0.45:
    /// "[Dealer]", a table's column).
    /// </summary>
    public bool IsManualTriggerFor(ManualTrigger trigger, int playerId) =>
        trigger.VisibleTo.Contains(playerId) ||
        (trigger.VisibleTo.Texts.Count > 0 && WorkedOut(trigger, playerId).Contains(playerId));

    private Card_Game_Engine.Engine.Tables.RefList WorkedOut(ManualTrigger trigger, int playerId) =>
        trigger.VisibleTo.Texts.Count == 0
            ? trigger.VisibleTo
            : new(Card_Game_Engine.Engine.Tables.RefLists.Players(trigger.VisibleTo,
                new ExpressionContext(this, GameSnapshot.LiveOf(this), playerId), $"Button \"{trigger.Name}\" (visible to)"));

    /// <summary>A player action's picks as this player gets them: where a pick is from as numbers only.</summary>
    private List<CardPick> WorkedOutPicks(ManualTrigger trigger, int playerId)
    {
        if (trigger.Picks.All(p => p.From.Texts.Count == 0)) return trigger.Picks;
        return trigger.Picks.Select((pick, i) =>
        {
            if (pick.From.Texts.Count == 0) return pick;
            var copy = pick.Copy();
            copy.From = new(Card_Game_Engine.Engine.Picks.PickEngine.From(this, playerId, trigger, i));
            return copy;
        }).ToList();
    }

    /// <summary>
    /// Whether a button may be pressed by a player now: it is visible to them and its "available when"
    /// formula holds ("me" = that player). A broken formula is reported to the host and leaves the button usable.
    /// </summary>
    public bool IsManualTriggerAvailable(ManualTrigger trigger, int playerId)
    {
        if (!Started || Ended || IsPaused || !IsManualTriggerFor(trigger, playerId) || !IsManualTriggerShown(trigger, playerId))
            return false;
        if (string.IsNullOrWhiteSpace(trigger.AvailableWhen)) return true;
        try
        {
            var context = new ExpressionContext(this, GameSnapshot.LiveOf(this), playerId);
            return Expression.Evaluate(trigger.AvailableWhen, context).AsBool();
        }
        catch (ExpressionException e)
        {
            ReportFormulaProblem($"Button \"{trigger.Name}\"", trigger.AvailableWhen, e.Message);
            return true;
        }
    }

    /// <summary>Whether a button is shown to a player now (its optional "shown when" formula; broken = shown).</summary>
    public bool IsManualTriggerShown(ManualTrigger trigger, int playerId)
    {
        if (string.IsNullOrWhiteSpace(trigger.ShownWhen)) return true;
        try
        {
            var context = new ExpressionContext(this, GameSnapshot.LiveOf(this), playerId);
            return Expression.Evaluate(trigger.ShownWhen, context).AsBool();
        }
        catch (ExpressionException e)
        {
            ReportFormulaProblem($"Button \"{trigger.Name}\" (shown when)", trigger.ShownWhen, e.Message);
            return true;
        }
    }

    /// <summary>v0.59: some question of the game has a Back button.</summary>
    public bool AsksWithBack { get; private set; }

    /// <summary>
    /// v0.59: the values as they were before a button or move that its player may still take back: until then the others don't
    /// read what the player answered. Null: this viewer (null = a spectator) reads them as they are.
    /// </summary>
    private VariableStore? StillReads(int? viewer) =>
        RuleService.Current is { WayBack: { } way } && RuleService.MayGoBack(way.Player) && viewer != way.Player ? way.Start.Values : null;

    public void UpdateRules(List<Rule> newRules)
    {
        // (a new list, never the old one changed: bots may still be playing pretend games by the old rules)
        Rules = new List<Rule>(newRules);
        _timedBySteps = null;
        _rulePaths = AllRules().ToDictionary(r => r.Rule, r => r.Path,
            (IEqualityComparer<Rule>)ReferenceEqualityComparer.Instance);
        KeepRuleRows();
        AsksWithBack = Rules.SelectMany(RuleItems.AllSteps).Any(Card_Game_Engine.Engine.Actions.AskAction.HasBack);
        _ruleNumbers = FileNumbers(Rules, "").ToDictionary(r => r.Rule, r => r.Number,
            (IEqualityComparer<Rule>)ReferenceEqualityComparer.Instance);
    }

    public void UpdateGrid(List<GridItem> newGrid)
    {
        Grid.Clear();
        Grid.AddRange(newGrid);
    }

    // Get the PlayerId for a given UserId
    public int? GetPlayerIdForUser(string userId)
    {
        if (BotSeat.PlayerIdOf(userId) is { } botPlayer)
            return GetBot(botPlayer) != null ? botPlayer : null;
        if (SeatUser.PlayerIdOf(userId) is { } seat) return GetPlayer(seat) != null ? seat : null;

        return UserPlayerAssociations
            .FirstOrDefault(a => a.UserId == userId)
            ?.PlayerId;
    }

    // Get the UserId for a given PlayerId
    public string? GetUserIdForPlayer(int playerId)
    {
        return UserPlayerAssociations
            .FirstOrDefault(a => a.PlayerId == playerId)
            ?.UserId;
    }

    public override string ToString()
    {
        var gridItems = string.Join(", ", Grid.Select(g => g.ToString()));
        var users = string.Join(", ", Users.Select(u => u.ToString()));
        var manualTriggers = string.Join(", ", ManualTriggers.Select(mt => mt.ToString()));
        var rules = string.Join(", ", Rules.Select(r => r.ToString()));

        return
            $"RoomId: {Id}, Grid: [{gridItems}], Users: [{users}], ManualTriggers: [{manualTriggers}], Rules: [{rules}], RuleService: {RuleService}, CardContainerService: {CardContainerService}";
    }

    public Player? GetPlayer(int id)
    {
        return Players.FirstOrDefault(p => p.Id == id);
    }

    public User? GetUser(string id)
    {
        return Users.FirstOrDefault(u => u.Id == id);
    }

    // Assign a player to a user
    public void AssignPlayerToUser(string userId, int playerId)
    {
        // Remove any existing assignment for this user
        UnassignPlayerFromUser(userId);

        // Remove any existing assignment for this player
        var existingAssignment = UserPlayerAssociations.FirstOrDefault(a => a.PlayerId == playerId);
        if (existingAssignment != null)
        {
            UserPlayerAssociations.Remove(existingAssignment);
        }

        Seats.Taken(playerId, GetUser(userId), Started && !Ended);

        // Create new assignment
        UserPlayerAssociations.Add(new RoomUserPlayer
        {
            RoomId = Id,
            UserId = userId,
            PlayerId = playerId
        });

        // Update user role
        var user = GetUser(userId);
        if (user != null)
        {
            user.Role = RoleEnum.Player;
        }
    }

    // Unassign player from a user
    public void UnassignPlayerFromUser(string userId)
    {
        var assignment = UserPlayerAssociations.FirstOrDefault(a => a.UserId == userId);
        if (assignment != null)
        {
            UserPlayerAssociations.Remove(assignment);
        }

        // Update user role to spectator
        var user = GetUser(userId);
        if (user != null)
        {
            user.Role = RoleEnum.Spectator;
        }
    }

    // Get room state with all participants
    public RoomState GetRoomState()
    {
        var participants = Users.Select(user =>
        {
            var playerId = GetPlayerIdForUser(user.Id);
            Player? assignedPlayer = playerId.HasValue ? GetPlayer(playerId.Value) : null;
            return new RoomParticipant(user.Id, user.Name, user.IsRoomOwner, assignedPlayer)
                { IsConnected = user.DisconnectedAt == null };
        }).Concat(Guests.Select(guest => new RoomParticipant(guest.Id, guest.Name, false, SeatOf(guest)))).ToList();

        var assignedPlayerIds = participants.Where(p => p.AssignedPlayer != null).Select(p => p.AssignedPlayer!.Id).ToHashSet();
        var availablePlayers = Players.Where(p => !assignedPlayerIds.Contains(p.Id)).ToList();

        return new RoomState(Id, participants, availablePlayers)
        {
            BotPlayerIds = Bots.Where(b => b.Guest == null).Select(b => b.PlayerId).ToList(),
            KeptSeats = Seats.All.Select(s => new KeptSeatView(s.PlayerId, s.Name, s.ByBot)).ToList(),
            SeatsOpen = SeatsOpen,
            BotLevels = Bots.Where(b => b.Guest == null).ToDictionary(b => b.PlayerId, b => Card_Game_Engine.Engine.Bots.BotLevels.Get(b.Level).Name),
        };
    }
}
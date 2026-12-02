using Card_Game_Engine.Models.CreateGame.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;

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
    }

    public string Id { get; private set; }
    public List<GridItem> Grid { get; private set; }
    public List<User> Users { get; private set; }
    public List<Player> Players { get; set; }
    public List<ManualTrigger> ManualTriggers { get; set; }
    public List<Rule> Rules { get; private set; }
    public List<RoomUserPlayer> UserPlayerAssociations { get; set; } = new List<RoomUserPlayer>();

    /// <summary>Player seats played by bots (room owner's test tool). Not users: they don't count toward the limit.</summary>
    public List<BotSeat> Bots { get; } = new();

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

    /// <summary>Broken formulas found while playing, waiting to be shown to the host (each one once per game).</summary>
    public List<string> PendingProblems { get; } = new();

    private readonly HashSet<string> _reportedProblems = new();

    /// <summary>
    /// A formula failed while the game ran (a condition, permission or button that can't be worked out). It counts
    /// as false (a button stays usable), and the host is told once, with the formula and why, instead of the game
    /// silently doing nothing.
    /// </summary>
    public void ReportFormulaProblem(string where, string formula, string problem)
    {
        Console.WriteLine($"Room {Id}: {where}: \"{formula}\": {problem}");
        if (_reportedProblems.Add(where + "|" + formula))
            PendingProblems.Add($"{where} has a formula that doesn't work: \"{formula}\". {problem}");
    }

    /// <summary>
    /// A rule's action or condition failed while the game ran (e.g. a Move Cards with no target cell). The game
    /// goes on without it, and the host is told once what broke and why, instead of the room crashing.
    /// </summary>
    public void ReportRuleProblem(string where, string problem)
    {
        Console.WriteLine($"Room {Id}: {where}: {problem}");
        if (_reportedProblems.Add(where + "|" + problem))
            PendingProblems.Add($"{where} doesn't work, so it was skipped: {problem}");
    }

    /// <summary>Card moves, shuffles and pauses since the last broadcast, for the board to animate (then cleared).</summary>
    public List<RecordedMotion> PendingMotions { get; } = new();

    /// <summary>Counts the actions rules run: each one is a step the board animates on its own.</summary>
    public int MotionStep { get; set; }

    /// <summary>Until when people are still watching the last update's animation (bots wait for it).</summary>
    public DateTime AnimationBusyUntil { get; set; } = DateTime.MinValue;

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

    /// <summary>
    /// False from Save &amp; play until the host presses Start game (Game Start runs once). Until then players see
    /// the lobby, and nobody (bots included) can press buttons or move cards.
    /// </summary>
    public bool Started { get; set; }

    public Card_Game_Engine.Engine.Appearance.GameAppearance? Appearance { get; set; }

    /// <summary>Who may move cards by hand (permissions module; empty when the module is off).</summary>
    public Card_Game_Engine.Engine.Permissions.MovePermissionSettings Permissions { get; set; } = new();

    /// <summary>
    /// Sets the room up for a game (Save &amp; play): board and starting deck, players, buttons, rules, modules,
    /// teams, variables, permissions, look; not started yet. Returns the card value problems to report.
    /// </summary>
    public List<string> LoadGame(global::CreateGame createGame)
    {
        // The grid first, then the starting deck on it
        CardContainerService.ClearAndCreateEmptyGrid(createGame.Width, createGame.Height, createGame.Grid);
        CardContainerService.SetStartingDeck(createGame.StartingDeck, createGame.StartingPosition);
        PendingMotions.Clear();
        AnimationBusyUntil = DateTime.MinValue;

        Players = createGame.Players;
        ManualTriggers = createGame.ManualTriggers;
        UpdateRules(createGame.Rules);
        Modules = EngineModules.Resolve(createGame.Modules, createGame.Rules, EngineModules.UsedBySetup(createGame));
        Teams = Team.Resolve(Modules.Contains(Card_Game_Engine.Engine.Modules.Teams), createGame.Teams, Players);
        Variables = Modules.Contains(Card_Game_Engine.Engine.Modules.Variables) ? createGame.Variables ?? new() : new();
        Permissions = Modules.Contains(Card_Game_Engine.Engine.Modules.Permissions)
            ? createGame.Permissions ?? new Card_Game_Engine.Engine.Permissions.MovePermissionSettings()
            : new Card_Game_Engine.Engine.Permissions.MovePermissionSettings();
        GameName = string.IsNullOrWhiteSpace(createGame.Name) ? null : createGame.Name.Trim();
        Started = false;
        Ended = false;
        EndTitle = null;
        EndText = null;
        SavedGame = createGame;
        _reportedProblems.Clear();
        PendingProblems.Clear();
        Appearance = createGame.Appearance;
        FormulaNames = Expression.MultiWordNames(Players, Teams, Variables);
        ResetVariables();
        (CardValues, var problems) = CardValueTable.Build(this);
        return problems;
    }

    /// <summary>The game as Save &amp; play sent it: Restart / Play again rebuild from it.</summary>
    public global::CreateGame? SavedGame { get; private set; }

    /// <summary>The game ended (End Game action): the win card shows, buttons and moves stop.</summary>
    public bool Ended { get; private set; }

    public string? EndTitle { get; private set; }
    public string? EndText { get; private set; }

    public void End(string title, string text)
    {
        Ended = true;
        EndTitle = title;
        EndText = text;
    }

    /// <summary>Play again / Restart: the saved game, set up again and started (Game Start runs).</summary>
    public List<string> Restart()
    {
        if (SavedGame == null) throw new InvalidOperationException("There is no game to restart.");
        var problems = LoadGame(SavedGame);
        RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        return problems;
    }

    /// <summary>Multi-word names formulas may use without quotes ("Seat 1", "Round over"); set by LoadGame.</summary>
    public IReadOnlyList<string> FormulaNames { get; private set; } = Array.Empty<string>();

    /// <summary>Puts every variable back to its starting value (at game creation and at Game Start).</summary>
    public void ResetVariables()
    {
        VariableValues = VariableStore.Initial(Variables, Players, Teams);
    }

    public VariableDefinition? GetVariable(int id) => Variables.FirstOrDefault(v => v.Id == id);

    /// <summary>The team id of a player, or null if unknown.</summary>
    public int? GetTeamOf(int playerId) => Players.FirstOrDefault(p => p.Id == playerId)?.TeamId;
    public RuleService RuleService { get; private set; }
    public CardContainerService CardContainerService { get; private set; }
    public PlayerService PlayerService { get; private set; }

    public List<GridTransferItem> GetTransferGrid(string userId)
    {
        var playerId = GetPlayerIdForUser(userId);

        return Grid.Select(item =>
        {
            var topCard = item.Cards.FirstOrDefault();
            CardTransfer? topCardTransfer = null;

            if (topCard != null)
            {
                bool isFaceUp = DetermineCardVisibility(topCard, item, playerId);

                // A face-down card is sent without anything that identifies it (not even its id, which would let
                // a player follow a card they saw earlier): the browser only learns there is a card.
                topCardTransfer = isFaceUp
                    ? new CardTransfer(topCard.Id, topCard.FaceValue, topCard.Suit, topCard.Name, true)
                    : CardTransfer.FaceDown();
            }

            return new GridTransferItem
            {
                Id = item.Id,
                TopCard = topCardTransfer,
                Label = item.Label,
                Unused = item.Unused,
            };
        }).ToList();
    }

    /// <summary>
    /// The pending motions as one user may see them. A motion names the card only when it is now on top of its
    /// destination and face up for this user, exactly what their board shows anyway.
    /// </summary>
    public List<CardMotion> GetTransferMotions(string userId)
    {
        var playerId = GetPlayerIdForUser(userId);
        var motions = new List<CardMotion>(PendingMotions.Count);
        foreach (var motion in PendingMotions)
        {
            // The face only for someone who could see the card when it landed (decided then, by the same rule
            // as the board); everyone else sees a card back fly.
            var saw = playerId is { } p ? motion.SeenBy.Contains(p) : motion.SeenBySpectators;
            var card = motion.TopCard != null && saw ? motion.TopCard : null;
            motions.Add(new CardMotion(motion.Kind, motion.Step, motion.From, motion.To, motion.Count, card,
                motion.Seconds));
        }

        return motions;
    }

    /// <summary>Whether this player (null = a spectator) sees the card face up where it lies.</summary>
    public bool CanSee(Card card, GridItem cell, int? playerId) => DetermineCardVisibility(card, cell, playerId);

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
            .Where(t => t.VisibleTo.Contains(playerId) && IsManualTriggerShown(t, playerId))
            .Select(t => new ManualTrigger
            {
                Id = t.Id, Name = t.Name, Description = t.Description, VisibleTo = t.VisibleTo,
                AvailableWhen = t.AvailableWhen, ShownWhen = t.ShownWhen, WhenUnavailable = t.WhenUnavailable,
                Available = IsManualTriggerAvailable(t, playerId),
            })
            .Where(t => t.Available == true || t.WhenUnavailable != ButtonWhenUnavailableEnum.Hide)
            .ToList();
    }

    /// <summary>
    /// Whether a button may be pressed by a player now: it is visible to them and its "available when"
    /// formula holds ("me" = that player). A broken formula is reported to the host and leaves the button usable.
    /// </summary>
    public bool IsManualTriggerAvailable(ManualTrigger trigger, int playerId)
    {
        if (!Started || Ended || !trigger.VisibleTo.Contains(playerId) || !IsManualTriggerShown(trigger, playerId))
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

    public void UpdateRules(List<Rule> newRules)
    {
        Rules.Clear();
        Rules.AddRange(newRules);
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
            return new RoomParticipant(user.Id, user.Name, user.IsRoomOwner, assignedPlayer);
        }).ToList();

        var assignedPlayerIds = UserPlayerAssociations.Select(a => a.PlayerId).ToHashSet();
        var availablePlayers = Players.Where(p => !assignedPlayerIds.Contains(p.Id)).ToList();

        return new RoomState(Id, participants, availablePlayers)
        {
            BotPlayerIds = Bots.Select(b => b.PlayerId).ToList(),
        };
    }
}
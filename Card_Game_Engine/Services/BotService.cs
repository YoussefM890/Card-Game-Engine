using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.CreateGame.Classes;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Services;

/// <summary>
/// Plays bot seats. After every change each bot chooses what to do, a hand move or one of its player's available
/// buttons, and shows it as its intention: an Easy bot at once and at random, a bot of a higher level after thinking
/// beside the game (<see cref="BotThinking"/>, v0.58). Manual bots wait for the owner to approve it, Auto bots act by
/// themselves after their delay (one bot at a time), Paused bots do nothing. Every intention is checked again just
/// before it runs.
/// </summary>
public class BotService
{
    private readonly RoomsService _rooms;
    private readonly GameBroadcaster _broadcast;

    /// <summary>The pending Auto turn of each room, cancelled whenever the room changes.</summary>
    private readonly Dictionary<string, CancellationTokenSource> _pending = new();

    /// <summary>v0.61: for whom, and for which question, each room's bots were set going last (<see cref="KeepGoing"/>).</summary>
    private readonly Dictionary<string, Plan> _plans = new();

    /// <param name="Busy">The seats of the bots that had something to do.</param>
    /// <param name="Turn">The pending Auto turn (null: no bot plays by itself now).</param>
    private sealed record Plan(int? Question, HashSet<int> Busy, Task? Turn);

    /// <summary>The bot that acted last in each room, so Auto bots take turns fairly.</summary>
    private readonly Dictionary<string, int> _lastActed = new();

    /// <summary>What the bots of each room are thinking about, cancelled whenever the room changes.</summary>
    private readonly Dictionary<string, CancellationTokenSource> _thinking = new();

    /// <summary>v0.60: the rooms' timers.</summary>
    private readonly RoomClocks _clocks;

    private readonly object _sync = new();

    /// <summary>v0.62: what is counted of the games (null: nothing, in a test).</summary>
    private readonly Stats.AppCounts? _counts;

    public BotService(RoomsService rooms, GameBroadcaster broadcast, Stats.AppCounts? counts = null)
    {
        _counts = counts;
        _rooms = rooms;
        _broadcast = broadcast;
        _clocks = new RoomClocks(rooms, Publish, room => Publish(room, onlyUnknown: true));
        rooms.Closed += room =>
        {
            lock (_sync) _plans.Remove(room.Id);
        };
    }

    /// <summary>
    /// Call after every change to a room, while holding its gate: bots pick new intentions, everyone gets
    /// their view of the game (a player seated with a bot gets its intention too), the owner gets the bot
    /// panel, and the next Auto turn is planned.
    /// </summary>
    public Task Publish(Room room) => Publish(room, onlyUnknown: false);

    /// <param name="onlyUnknown">v0.61: nobody did anything, only timers no player knows of ended: bots that are about to act stay at it.</param>
    private async Task Publish(Room room, bool onlyUnknown)
    {
        // A question asked of a seat only a bot plays (a bot added while the rules wait): it answers now.
        room.RuleService.TellSeatChanges(); // v0.58: a player left, came back, or a bot plays on
        room.RuleService.VoteWithoutWhoLeft(); // v0.60
        room.RuleService.AnswerBots();
        room.RuleService.TellSeatChanges();
        room.RuleService.TellTimerEnds(); // v0.60: a time that was over while the rules waited
        _counts?.Seen(room);
        var keepsGoing = onlyUnknown && KeepGoing(room);
        foreach (var bot in room.Bots.Where(b => !keepsGoing || !BotLevels.Get(b.Level).TakesTime))
        {
            bot.Thinking = false;
            bot.Wait = 0;
            if (!BotLevels.Get(bot.Level).TakesTime)
                bot.Intention = room.RuleService.PeopleVote && room.RuleService.Asking!.Waiting.Contains(bot.PlayerId) &&
                                room.GetUserIdForPlayer(bot.PlayerId) == null ? Answers : Pick(room, bot);
            else (bot.Intention, bot.Thinking) = (null, bot.Mode != BotModeEnum.Paused && HasSomethingToDo(room, bot));
        }

        await _broadcast.GameObject(room);
        await _broadcast.SeatNews(room);
        await _broadcast.BotPanel(room, Panel(room));
        await _broadcast.Debug(room);
        if (!keepsGoing) ScheduleNext(room, StartThinking(room));
        _clocks.Plan(room);
    }

    /// <summary>
    /// v0.61: a timer that ends again and again, the beat of a game that goes on by itself, must not make every bot start over: it
    /// would never come to an end with its delay or its thoughts. As long as the same bots have something to do, about the same
    /// question, they stay at it; what one means to do is checked again when it does it. One that runs longer than a bot takes
    /// leaves it the time to look at the table again.
    /// </summary>
    private bool KeepGoing(Room room)
    {
        if (room.RuleService.ToldOnlyUnknown is not { } beat || PlanOf(room) is not { } plan || plan.Question != room.RuleService.Asking?.Number) return false;
        var busy = Busy(room).ToHashSet();
        if (beat >= Card_Game_Engine.Engine.Timers.TimerDefinition.ShortUnder * 1000 && beat > LongestTurn(room, busy)) return false;
        // (a turn that is over without anything done, or a bot that had nothing to do a moment ago: they start over)
        return plan.Busy.SetEquals(busy) && (plan.Turn is { } turn ? !turn.IsCompleted : !room.Bots.Any(b => b.Mode == BotModeEnum.Auto && busy.Contains(b.PlayerId)));
    }

    /// <summary>About how long the bots with something to do take until one acts, in milliseconds: the slowest one's delay, or all their thoughts.</summary>
    private static double LongestTurn(Room room, IReadOnlySet<int> busy)
    {
        var bots = room.Bots.Where(b => b.Mode == BotModeEnum.Auto && busy.Contains(b.PlayerId)).ToList();
        return bots.Count == 0 ? 0 : Math.Max(bots.Max(b => WaitOf(room, b).TotalMilliseconds), bots.Count(b => BotLevels.Get(b.Level).TakesTime) * MostThought) + 250;
    }

    /// <summary>About as long as the level that thinks longest thinks.</summary>
    private const double MostThought = 1250;

    private Plan? PlanOf(Room room)
    {
        lock (_sync) return _plans.GetValueOrDefault(room.Id);
    }

    private static IEnumerable<int> Busy(Room room) =>
        room.Bots.Where(b => b.Mode != BotModeEnum.Paused && HasSomethingToDo(room, b)).Select(b => b.PlayerId);

    /// <summary>A thinking bot's turn, or a question it is asked (a seat with a person on it answers for itself).</summary>
    private static bool HasSomethingToDo(Room room, BotSeat bot) =>
        room.RuleService.Asking is { } question
            ? bot.ThinksAboutAnswers && question.Waiting.Contains(bot.PlayerId) && room.GetUserIdForPlayer(bot.PlayerId) == null
            : SeatOptions.Any(room, bot.PlayerId);

    /// <summary>
    /// Lets the bots that think do so beside the game, one after the other, the next to act first. Gives each one's
    /// thought to wait for.
    /// </summary>
    private Dictionary<int, Task<BotIntention?>> StartThinking(Room room)
    {
        var thoughts = new Dictionary<int, Task<BotIntention?>>();
        lock (_sync)
            if (_thinking.Remove(room.Id, out var old)) old.Cancel();
        var bots = room.Bots.Where(b => b.Thinking).ToList();
        if (room.BotsStopped || bots.Count == 0) return thoughts;
        var table = BotThinking.Look(room);
        lock (_sync)
        {
            var cancel = _thinking[room.Id] = new CancellationTokenSource();
            var last = room.Bots.FindIndex(b => b.PlayerId == _lastActed.GetValueOrDefault(room.Id, int.MinValue));
            Task before = Task.CompletedTask;
            foreach (var bot in bots.OrderBy(b => (room.Bots.IndexOf(b) - last - 1 + room.Bots.Count) % room.Bots.Count))
                before = thoughts[bot.PlayerId] = Think(room, table, bot, before, cancel.Token);
        }

        return thoughts;
    }

    private async Task<BotIntention?> Think(Room room, BotThinking.TableNow table, BotSeat bot, Task before, CancellationToken cancel)
    {
        BotIntention? choice = null;
        double wait = 0;
        try
        {
            await Task.WhenAny(before);
            var thought = await BotThinking.Choose(table, bot.PlayerId, BotLevels.Get(bot.Level), cancel);
            choice = thought.Choice is { Answer: { } answer }
                ? new BotIntention(BotIntentionKindEnum.Answer, "Answer the question", Answer: answer)
                : thought.Choice?.Intention;
            wait = thought.Wait;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception e)
        {
            _rooms.Report("A bot couldn't think", e, room);
        }

        // The host's panel shows what it means to do (unless the game went on meanwhile)
        try
        {
            await room.Gate.WaitAsync(cancel);
        }
        catch (OperationCanceledException)
        {
            return null;
        }

        try
        {
            if (cancel.IsCancellationRequested) return null;
            bot.Thinking = false;
            bot.Wait = wait;
            // The maker's formula of what counts doesn't work: the host hears it once, as of any formula
            if (room.Judge is { IsCompletedSuccessfully: true } judge && judge.Result.CountsProblem is { } problem)
                room.ReportRuleProblem($"What counts for bots ({string.Join("; ", room.BotGoal)})", problem);
            bot.Intention = choice != null ? choice with { Text = Told(room, choice) } : room.IsAsking ? null : Pick(room, bot);
            if (room.IsAsking && choice == null) bot.Intention = Answers;
            await _broadcast.BotPanel(room, Panel(room));
            return bot.Intention;
        }
        finally
        {
            room.Gate.Release();
        }
    }

    /// <summary>A person acted: Auto bots may make another full run of moves.</summary>
    public static void PersonActed(Room room) => room.AutoBotMovesInARow = 0;

    /// <summary>Runs a bot's current intention now (the owner approved it). Null on success, else why not.</summary>
    public string? Act(Room room, BotSeat bot)
    {
        if (bot.Intention is not { } intention)
            return bot.Thinking ? "This bot is still thinking." : "This bot has nothing to do right now.";
        var problem = Perform(room, bot.PlayerId, intention);
        if (problem != null) return problem;
        lock (_sync) _lastActed[room.Id] = bot.PlayerId;
        return null;
    }

    /// <summary>
    /// Plays an intention for a seat, checked again first (the game may have changed). Null on success, else why
    /// not. Also used by Simulate, where no hub or timer is involved.
    /// </summary>
    public static string? Perform(Room room, int playerId, BotIntention intention)
    {
        if (intention.Kind == BotIntentionKindEnum.Answer)
            return room.RuleService.Answer(playerId, intention.Answer ?? room.RuleService.UsualAnswer(playerId));
        if (room.IsPaused) return room.IsAsking ? "The game waits for an answer." : "The rules are paused in the debugger.";
        var userId = BotSeat.UserIdFor(playerId);
        if (intention.Kind == BotIntentionKindEnum.Move)
        {
            var problem = MovePermissionEngine.CheckMove(room, playerId, intention.From, intention.To,
                intention.Visibility, intention.CardId);
            if (problem != null) return problem;
            room.RuleService.ProcessActions(
                new List<Action> { HandMove(intention.From, intention.To, intention.Visibility, intention.CardId) },
                userId, $"{room.GetPlayer(playerId)?.Role ?? "A bot"} (bot): {Told(room, intention)}");
        }
        else
        {
            var button = room.ManualTriggers.FirstOrDefault(t => t.Id == intention.ButtonId);
            if (button == null || !room.IsManualTriggerAvailable(button, playerId))
                return "That button can't be used right now.";
            if (button.Picks.Count > 0)
            {
                // A player action that asks for cards: the bot's selection, checked again like a person's
                if (intention.Picks == null || !PickEngine.Valid(room, playerId, button, intention.Picks))
                    return $"\"{button.Name}\" can't be done with those cards any more.";
                room.RuleService.FireAction(button, userId, intention.Picks,
                    $"{room.GetPlayer(playerId)?.Role ?? "A bot"} (bot): {Told(room, intention)}");
                return null;
            }

            room.RuleService.FireTriggerIfFound(button.Id, userId);
        }

        return null;
    }

    /// <summary>
    /// v0.63: does one player action for a seat; cards it asks for are any that may be picked. Null on success, else why not.
    /// </summary>
    public static string? DoAction(Room room, int playerId, int actionId)
    {
        var action = room.ManualTriggers.FirstOrDefault(t => t.Id == actionId);
        var picks = action is { Picks.Count: > 0 } ? PickEngine.RandomSelection(room, playerId, action, room.Random) : null;
        return Perform(room, playerId, new BotIntention(BotIntentionKindEnum.Button, "", ButtonId: actionId, Picks: picks));
    }

    /// <summary>
    /// v0.63: moves one card by hand for a seat: this one, by its number and suit, or when it isn't there (or none is said) any
    /// that may be moved so. Null on success, else why not.
    /// </summary>
    public static string? DoMove(Room room, int playerId, int from, int to, Engine.Running.KnownCard? card)
    {
        const int asTheCell = 1; // (seen by whoever sees the cell it goes to)
        if (room.IsPaused || room.Grid.ElementAtOrDefault(from)?.Cards is not { Count: > 0 } cards) return "There is no card to move now.";
        var said = card == null ? null : cards.Find(c => c.FaceValue == card.Value && c.Suit == card.Suit);
        string? why = null;
        foreach (var one in cards.OrderBy(c => c == said ? -1 : room.Random.Next()).ToList())
        {
            why = MovePermissionEngine.CheckMove(room, playerId, from, to, asTheCell, one.Id);
            if (why != null) continue;
            room.RuleService.ProcessActions(new List<Action> { HandMove(from, to, asTheCell, one.Id) }, BotSeat.UserIdFor(playerId));
            return null;
        }
        return why;
    }

    /// <summary>
    /// v0.58: does what a pretend game chose for a seat, without asking again whether it may (it was chosen from what it
    /// may do) and without words for a log nobody reads.
    /// </summary>
    internal static void Do(Room pretend, int playerId, BotIntention intention)
    {
        var userId = BotSeat.UserIdFor(playerId);
        if (intention.Kind == BotIntentionKindEnum.Move)
            pretend.RuleService.ProcessActions(
                new List<Action> { HandMove(intention.From, intention.To, intention.Visibility, intention.CardId) }, userId, "");
        else if (intention.Picks != null)
            pretend.RuleService.FireAction(pretend.ManualTriggers.First(t => t.Id == intention.ButtonId), userId, intention.Picks, "");
        else
            pretend.RuleService.FireTriggerIfFound(intention.ButtonId, userId, "");
    }

    public BotPanelDto Panel(Room room) => new(
        room.Bots.Where(b => b.Guest == null).Select(b => new BotStateDto(
            b.PlayerId,
            room.GetPlayer(b.PlayerId)?.Role ?? $"Player {b.PlayerId}",
            b.Mode,
            b.DelaySeconds,
            b.Intention?.Text,
            b.Level,
            b.Thinking,
            b.Intention != null)).ToList(),
        room.AutoBotMovesInARow,
        room.BotMoveLimit,
        room.BotsStopped,
        BotLevels.All.Select(l => new BotLevelDto(l.Key, l.Name, l.About)).ToList(),
        room.BotLevel,
        room.Judge is { IsCompletedSuccessfully: true } judge && judge.Result.NoTurns,
        room.Judge is { IsCompletedSuccessfully: true } known && known.Result.ByWhatCounts);

    /// <summary>
    /// The move a person or bot makes by hand: one card of a cell onto another: the named card (a cell where any
    /// card may be taken) or the top card.
    /// </summary>
    public static Action HandMove(int from, int to, int visibility, int? cardId = null, int? place = null)
    {
        var action = new Action { Id = (int)ActionEnum.MoveCard };
        action.Parameters.Add(new Parameter { Id = (int)ActionParameterEnum.FromPosition, Value = from.ToString() });
        action.Parameters.Add(new Parameter { Id = (int)ActionParameterEnum.ToPosition, Value = to.ToString() });
        action.Parameters.Add(new Parameter { Id = (int)ActionParameterEnum.CardCount, Value = "1" });
        action.Parameters.Add(new Parameter { Id = (int)ActionParameterEnum.Visibility, Value = visibility.ToString() });
        if (cardId != null)
            action.Parameters.Add(new Parameter { Id = (int)ActionParameterEnum.Card, Value = cardId.Value.ToString() });
        if (place != null)
            action.Parameters.Add(new Parameter { Id = (int)ActionParameterEnum.Place, Value = place.Value.ToString() });
        return action;
    }

    /// <summary>
    /// A random legal option. When the bot can both press a button and move a card, it first picks one of the
    /// two at even odds (so buttons such as "End turn" aren't drowned out by the many possible moves), then a
    /// random button, or a random card and destination. Where any visibility is allowed the card follows the
    /// cell (Cell). A button set to "bots press it only when there's nothing else to do" is left alone while the
    /// bot has a card to move or another button.
    /// </summary>
    private static BotIntention? Pick(Room room, BotSeat bot) => Pick(room, bot.PlayerId);

    /// <summary>A random legal option for a seat (null: nothing it can do now, or the rules are paused).</summary>
    public static BotIntention? Pick(Room room, int playerId)
    {
        if (room.IsPaused) return null;
        // Choosing changes nothing in the game: the answers of its own functions are kept the whole time (v0.47;
        // Rummy 51 asks isPlus() of the same cards for every try)
        using var look = Expression.Look();
        var usable = room.GetManualTriggersByPlayer(playerId).Where(t => t.Available == true).ToList();
        // An action that asks for cards is an option only with a whole selection found for it (a few tries)
        var selections = new Dictionary<int, PickSet>();
        usable = usable.Where(t =>
        {
            if (t.Picks.Count == 0) return true;
            var action = room.ManualTriggers.First(x => x.Id == t.Id);
            for (var tries = 0; tries < 8 && !selections.ContainsKey(t.Id); tries++)
                if (PickEngine.RandomSelection(room, playerId, action, room.Random) is { } found)
                    selections[t.Id] = found;
            return selections.ContainsKey(t.Id);
        }).ToList();
        var sources = room.Grid.Count > 0 ? MovePermissionEngine.LegalMoves(room, playerId) : new();
        var buttons = usable.Where(t => t.BotsPress != ButtonBotsPressEnum.LastResort).ToList();
        if (buttons.Count == 0 && sources.Count == 0) buttons = usable;
        if (buttons.Count == 0 && sources.Count == 0) return null;

        var pressButton = sources.Count == 0 || (buttons.Count > 0 && room.Random.Next(2) == 0);
        if (pressButton)
        {
            var button = buttons[room.Random.Next(buttons.Count)];
            var press = new BotIntention(BotIntentionKindEnum.Button, "", ButtonId: button.Id, Picks: selections.GetValueOrDefault(button.Id));
            return press with { Text = Told(room, press) };
        }

        var source = sources[room.Random.Next(sources.Count)];
        var target = source.Targets[room.Random.Next(source.Targets.Count)];
        var visibility = target.Visibilities is { Count: > 0 } allowed
            ? allowed[room.Random.Next(allowed.Count)]
            : (int)VisibilityOptionEnum.Cell;
        int? cardId = source.CardIds is { Count: > 0 } ids ? ids[room.Random.Next(ids.Count)] : null;
        var move = new BotIntention(BotIntentionKindEnum.Move, "", source.From, target.To, visibility, CardId: cardId);
        return move with { Text = Told(room, move) };
    }

    /// <summary>What a bot means to do, in words for the host. The room must stand as it did when the bot chose it.</summary>
    public static string Told(Room room, BotIntention intention)
    {
        if (intention.Text != "") return intention.Text;
        if (intention.Kind == BotIntentionKindEnum.Move) return MoveText(room, intention);
        var name = room.ManualTriggers.FirstOrDefault(t => t.Id == intention.ButtonId)?.Name;
        return intention.Picks is { } picks ? $"\"{name}\" with {PickEngine.Describe(room, picks)}" : $"Press \"{name}\"";
    }

    private static string MoveText(Room room, BotIntention move)
    {
        var cells = room.Grid[move.From].Cards;
        var card = (move.CardId == null ? cells.FirstOrDefault() : cells.FirstOrDefault(c => c.Id == move.CardId))?.Name ?? "a card";
        return $"Move {card} from {MovePermissionEngine.CellName(room, move.From)} to " +
               $"{MovePermissionEngine.CellName(room, move.To)} ({VisibilityName(move.Visibility)})";
    }

    private static string VisibilityName(int visibility) => (VisibilityOptionEnum)visibility switch
    {
        VisibilityOptionEnum.Keep => "keep visibility",
        VisibilityOptionEnum.Cell => "cell's visibility",
        VisibilityOptionEnum.Visible => "face up",
        VisibilityOptionEnum.Hidden => "face down",
        VisibilityOptionEnum.Private => "only the bot sees it",
        VisibilityOptionEnum.MoversTeam => "the bot's team sees it",
        _ => "visibility " + visibility,
    };

    /// <summary>Plans the next Auto turn: the next Auto bot (after the one that acted last) with something to do.</summary>
    private void ScheduleNext(Room room, Dictionary<int, Task<BotIntention?>> thoughts)
    {
        lock (_sync)
        {
            if (_pending.Remove(room.Id, out var old)) old.Cancel();
            _plans.Remove(room.Id);
            if (room.BotsStopped) return; // until the host continues or a person acts

            // (only for a game with a timer no player knows of, else nobody asks)
            if (room.Timers.All.Any(t => !Card_Game_Engine.Engine.Timers.ClockView.IsKnown(room, t))) _plans[room.Id] = new Plan(room.RuleService.Asking?.Number, Busy(room).ToHashSet(), null);
            var ready = room.Bots.Where(b => b.Mode == BotModeEnum.Auto && (b.Intention != null || b.Thinking)).ToList();
            if (ready.Count == 0) return;

            var last = _lastActed.GetValueOrDefault(room.Id, int.MinValue);
            var lastIndex = room.Bots.FindIndex(b => b.PlayerId == last);
            var order = room.Bots.Skip(lastIndex + 1).Concat(room.Bots.Take(lastIndex + 1)).Where(ready.Contains).ToList();

            var cancel = new CancellationTokenSource();
            _pending[room.Id] = cancel;
            var turn = RunAutoTurn(room, order, thoughts, cancel.Token);
            if (_plans.TryGetValue(room.Id, out var plan)) _plans[room.Id] = plan with { Turn = turn };
        }
    }

    /// <summary>How many times its usual delay a bot waits longer when what it means to do would surely make things worse.</summary>
    private const double LongestWait = 8;

    /// <summary>v0.60: so many milliseconds before a timer ends an Auto bot acts at the latest.</summary>
    private const double BeforeTheEnd = 500;

    /// <summary>v0.60: so long the bots leave a vote to the people it still waits for, before they give their own.</summary>
    private static readonly TimeSpan PeopleFirst = TimeSpan.FromSeconds(8);

    /// <summary>
    /// How long a bot waits before it acts: its own delay, and until people have seen the last moves play out on their boards.
    /// v0.60, while a timer runs: it acts before the time is over, however slow it was set (once it is over, it doesn't hurry any
    /// more), and never the moment the cards lie still: time stands while they move, so the clock would never go on.
    /// </summary>
    public static TimeSpan WaitOf(Room room, BotSeat bot)
    {
        var delay = TimeSpan.FromSeconds(Math.Clamp(bot.DelaySeconds, 0.2, 60));
        if (room.RuleService.PeopleVote) delay += PeopleFirst;
        var watching = room.AnimationBusyUntil - room.Timers.Time.Wall;
        if (RoomClocks.NextEnd(room) == null) return watching > delay ? watching : delay;
        if (RoomClocks.NextEnd(room, bot.PlayerId) is > 0 and var end) delay = TimeSpan.FromMilliseconds(Math.Clamp(end - BeforeTheEnd, 200, delay.TotalMilliseconds));
        var still = watching + TimeSpan.FromMilliseconds(200);
        return still > delay ? still : delay;
    }

    /// <param name="bots">The Auto bots with something to do, the next to act first.</param>
    private async Task RunAutoTurn(Room room, IReadOnlyList<BotSeat> bots, Dictionary<int, Task<BotIntention?>> thoughts, CancellationToken cancel)
    {
        if (room.IsAsking)
        {
            await AnswerTogether(room, bots, thoughts, cancel);
            return;
        }

        var playerId = bots[0].PlayerId;
        try
        {
            await Task.Delay(WaitOf(room, bots[0]), cancel);
            if (thoughts.TryGetValue(playerId, out var thought)) await thought.WaitAsync(cancel); // (it thinks while the others watch)
            if (bots[0].Wait > 0)
            {
                // Several act at once here and it would rather wait: somebody else first, else a longer wait the more it
                // minds (people have the time to act before it; what they do starts everything afresh)
                await Task.WhenAll(thoughts.Values).WaitAsync(cancel);
                var goes = BotSeat.WhoGoes(bots);
                playerId = goes.PlayerId;
                var longer = Math.Clamp(goes.DelaySeconds * LongestWait * goes.Wait, 0, 60) * 1000;
                if (RoomClocks.NextEnd(room, goes.PlayerId) is > 0 and var last) longer = Math.Min(longer, Math.Max(0, last - BeforeTheEnd));
                await Task.Delay(TimeSpan.FromMilliseconds(longer), cancel);
            }

            // v0.61: the game went on by itself meanwhile: people first see what that moved
            while (PlanOf(room) != null && room.AnimationBusyUntil - room.Timers.Time.Wall is var still && still.TotalMilliseconds > 50)
                await Task.Delay(still, cancel);
            await room.Gate.WaitAsync(cancel);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            // The room may have closed, or changed in a way that cancelled this turn.
            if (cancel.IsCancellationRequested || _rooms.GetRoomById(room.Id) != room) return;
            var bot = room.GetBot(playerId);
            if (bot is not { Mode: BotModeEnum.Auto } || room.IsDebugPaused || room.IsAsking) return;

            var problem = Act(room, bot);
            if (problem != null) Console.WriteLine($"Bot {playerId} skipped its turn: {problem}");
            else room.AutoBotMovesInARow++;
            await Publish(room);
        }
        catch (Exception e)
        {
            _rooms.Report("A bot's turn failed", e, room);
        }
        finally
        {
            room.Gate.Release();
        }
    }

    /// <summary>
    /// v0.60: a question for several is answered by all bots whose delay is over, in one go: one after the other, each would
    /// think and wait afresh, and with a time limit the last ones would never answer. Shortly before the time is over those that
    /// still think take the usual answer.
    /// </summary>
    private async Task AnswerTogether(Room room, IReadOnlyList<BotSeat> bots, Dictionary<int, Task<BotIntention?>> thoughts, CancellationToken cancel)
    {
        var number = room.RuleService.Asking?.Number;
        var first = bots.MinBy(b => b.DelaySeconds)!;
        var wait = WaitOf(room, first);
        var now = bots.Where(b => WaitOf(room, b) <= wait).ToList();
        var late = RoomClocks.NextEnd(room, first.PlayerId) is { } end
            ? TimeSpan.FromMilliseconds(Math.Max(0, end - BeforeTheEnd / 2))
            : Timeout.InfiniteTimeSpan;
        try
        {
            var over = Task.Delay(late, cancel);
            await Task.Delay(wait, cancel);
            await Task.WhenAny(Task.WhenAll(now.Select(b => (Task)thoughts.GetValueOrDefault(b.PlayerId, Task.FromResult<BotIntention?>(null)))), over);
            await room.Gate.WaitAsync(cancel);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            if (cancel.IsCancellationRequested || _rooms.GetRoomById(room.Id) != room || room.IsDebugPaused) return;
            foreach (var bot in now)
            {
                // (a vote is over as soon as nothing can change it, and the next question is another one)
                if (room.RuleService.Asking is not { } question || question.Number != number || !question.Waiting.Contains(bot.PlayerId)) continue;
                if (room.GetBot(bot.PlayerId) != bot || bot.Mode != BotModeEnum.Auto) continue;
                if (bot.Intention?.Kind != BotIntentionKindEnum.Answer) bot.Intention = Answers;
                var problem = Act(room, bot);
                if (problem != null) Console.WriteLine($"Bot {bot.PlayerId} skipped its answer: {problem}");
                else room.AutoBotMovesInARow++;
            }

            await Publish(room);
        }
        catch (Exception e)
        {
            _rooms.Report("The bots couldn't answer", e, room);
        }
        finally
        {
            room.Gate.Release();
        }
    }

    /// <summary>The usual answer (what is picked for the seat).</summary>
    private static readonly BotIntention Answers = new(BotIntentionKindEnum.Answer, "Answer the question");
}

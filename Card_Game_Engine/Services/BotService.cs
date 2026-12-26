using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Models.CreateGame.Classes;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Services;

/// <summary>
/// Plays bot seats (a test tool for the room owner). After every change each bot picks a random legal
/// option, a hand move or one of its player's available buttons, and shows it as its intention. Manual
/// bots wait for the owner to approve it, Auto bots act by themselves after their delay (one bot at a time),
/// Paused bots do nothing. Every intention is checked again just before it runs.
/// </summary>
public class BotService
{
    /// <summary>Auto bot moves in a row (no person acting) before all bots are paused.</summary>
    public const int AutoMoveCap = 200;

    private readonly RoomsService _rooms;
    private readonly GameBroadcaster _broadcast;

    /// <summary>The pending Auto turn of each room, cancelled whenever the room changes.</summary>
    private readonly Dictionary<string, CancellationTokenSource> _pending = new();

    /// <summary>The bot that acted last in each room, so Auto bots take turns fairly.</summary>
    private readonly Dictionary<string, int> _lastActed = new();

    private readonly object _sync = new();

    public BotService(RoomsService rooms, GameBroadcaster broadcast)
    {
        _rooms = rooms;
        _broadcast = broadcast;
    }

    /// <summary>
    /// Call after every change to a room, while holding its gate: bots pick new intentions, everyone gets
    /// their view of the game (a player seated with a bot gets its intention too), the owner gets the bot
    /// panel, and the next Auto turn is planned.
    /// </summary>
    public async Task Publish(Room room)
    {
        // A question asked of a seat only a bot plays (a bot added while the rules wait): it answers now.
        room.RuleService.AnswerBots();
        foreach (var bot in room.Bots)
            bot.Intention = Pick(room, bot);

        await _broadcast.GameObject(room);
        await _broadcast.BotPanel(room, Panel(room));
        await _broadcast.Debug(room);
        ScheduleNext(room);
    }

    /// <summary>A person acted: Auto bots may make another full run of moves.</summary>
    public static void PersonActed(Room room) => room.AutoBotMovesInARow = 0;

    /// <summary>Runs a bot's current intention now (the owner approved it). Null on success, else why not.</summary>
    public string? Act(Room room, BotSeat bot)
    {
        if (bot.Intention is not { } intention) return "This bot has nothing to do right now.";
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
        if (room.IsPaused) return room.IsAsking ? "The game waits for an answer." : "The rules are paused in the debugger.";
        var userId = BotSeat.UserIdFor(playerId);
        if (intention.Kind == BotIntentionKindEnum.Move)
        {
            var problem = MovePermissionEngine.CheckMove(room, playerId, intention.From, intention.To,
                intention.Visibility, intention.CardId);
            if (problem != null) return problem;
            room.RuleService.ProcessActions(
                new List<Action> { HandMove(intention.From, intention.To, intention.Visibility, intention.CardId) },
                userId, $"{room.GetPlayer(playerId)?.Role ?? "A bot"} (bot): {intention.Text}");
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
                    $"{room.GetPlayer(playerId)?.Role ?? "A bot"} (bot): {intention.Text}");
                return null;
            }

            room.RuleService.FireTriggerIfFound(button.Id, userId);
        }

        return null;
    }

    public BotPanelDto Panel(Room room) => new(
        room.Bots.Select(b => new BotStateDto(
            b.PlayerId,
            room.GetPlayer(b.PlayerId)?.Role ?? $"Player {b.PlayerId}",
            b.Mode,
            b.DelaySeconds,
            b.Intention?.Text)).ToList(),
        room.AutoBotMovesInARow,
        AutoMoveCap);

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
            return selections.TryGetValue(button.Id, out var selection)
                ? new BotIntention(BotIntentionKindEnum.Button,
                    $"\"{button.Name}\" with {PickEngine.Describe(room, selection)}", ButtonId: button.Id, Picks: selection)
                : new BotIntention(BotIntentionKindEnum.Button, $"Press \"{button.Name}\"", ButtonId: button.Id);
        }

        var source = sources[room.Random.Next(sources.Count)];
        var target = source.Targets[room.Random.Next(source.Targets.Count)];
        var visibility = target.Visibilities is { Count: > 0 } allowed
            ? allowed[room.Random.Next(allowed.Count)]
            : (int)VisibilityOptionEnum.Cell;
        var cells = room.Grid[source.From].Cards;
        int? cardId = source.CardIds is { Count: > 0 } ids ? ids[room.Random.Next(ids.Count)] : null;
        var card = (cardId == null ? cells.FirstOrDefault() : cells.FirstOrDefault(c => c.Id == cardId))?.Name ?? "a card";
        var text = $"Move {card} from {MovePermissionEngine.CellName(room, source.From)} to " +
                   $"{MovePermissionEngine.CellName(room, target.To)} ({VisibilityName(visibility)})";
        return new BotIntention(BotIntentionKindEnum.Move, text, source.From, target.To, visibility, CardId: cardId);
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
    private void ScheduleNext(Room room)
    {
        lock (_sync)
        {
            if (_pending.Remove(room.Id, out var old)) old.Cancel();

            var ready = room.Bots.Where(b => b.Mode == BotModeEnum.Auto && b.Intention != null).ToList();
            if (ready.Count == 0) return;

            var last = _lastActed.GetValueOrDefault(room.Id, int.MinValue);
            var lastIndex = room.Bots.FindIndex(b => b.PlayerId == last);
            var next = room.Bots.Skip(lastIndex + 1).Concat(room.Bots.Take(lastIndex + 1))
                .First(b => ready.Contains(b));

            var cancel = new CancellationTokenSource();
            _pending[room.Id] = cancel;
            _ = RunAutoTurn(room, next.PlayerId, next.DelaySeconds, cancel.Token);
        }
    }

    private async Task RunAutoTurn(Room room, int playerId, double delaySeconds, CancellationToken cancel)
    {
        try
        {
            // A bot also waits until people have seen the last moves play out on their boards.
            var delay = TimeSpan.FromSeconds(Math.Clamp(delaySeconds, 0.2, 60));
            var watching = room.AnimationBusyUntil - DateTime.UtcNow;
            await Task.Delay(watching > delay ? watching : delay, cancel);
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
            if (bot is not { Mode: BotModeEnum.Auto } || room.IsPaused) return;

            if (room.AutoBotMovesInARow >= AutoMoveCap)
            {
                foreach (var b in room.Bots.Where(b => b.Mode == BotModeEnum.Auto)) b.Mode = BotModeEnum.Paused;
                foreach (var owner in room.Users.Where(u => u.IsRoomOwner))
                    await _broadcast.Alert(owner.Id, new Alert(
                        $"Bots made {AutoMoveCap} moves in a row, so they were paused.", AlertTypeEnum.Warning));
            }
            else
            {
                var problem = Act(room, bot);
                if (problem != null) Console.WriteLine($"Bot {playerId} skipped its turn: {problem}");
                else room.AutoBotMovesInARow++;
            }

            await Publish(room);
        }
        catch (Exception e)
        {
            Console.WriteLine($"Bot {playerId} in room {room.Id} failed: {e}");
        }
        finally
        {
            room.Gate.Release();
        }
    }
}

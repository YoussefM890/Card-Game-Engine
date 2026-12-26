using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Services;

/// <summary>v0.59: a question's Back (<see cref="WayBack"/> says what it is and when it is gone).</summary>
public partial class RuleService
{
    /// <summary>A person presses a button or moves a card, in a game with such a question: the way back starts here.</summary>
    private WayBack? StartOfWayBack(string? userId)
    {
        if (!_room.AsksWithBack || _room.IsPretend || _room.Observer != null || OnlyToFirstMove) return null;
        if (userId == null || BotSeat.PlayerIdOf(userId) != null || SeatUser.PlayerIdOf(userId) != null || _room.GetPlayerIdForUser(userId) is not { } player) return null;
        var now = _room.AllowUndo && _room.LastUndo is { Text: "" } saved ? saved.State : GameState.Capture(_room);
        return new WayBack(player, now, now, WayBack.FacesOn(_room), new());
    }

    /// <summary>While it is disposed of, it is known whether chance was used or something read that the player can't see.</summary>
    /// <param name="button">What was pressed: that it could be is no secret to its player.</param>
    private IDisposable? WatchWayBack(RunState run, Card_Game_Engine.Models.CreateGame.Classes.ManualTrigger? button = null) =>
        run.WayBack is { } way ? new WayBackWatch(_room, run, way, button) : null;

    private sealed class WayBackWatch : IDisposable
    {
        private readonly Room _room;
        private readonly RunState _run;
        private readonly Random _random;
        private readonly ChanceWatch _chance;
        private readonly SecretWatch _secrets;

        public WayBackWatch(Room room, RunState run, WayBack way, Card_Game_Engine.Models.CreateGame.Classes.ManualTrigger? button)
        {
            (_room, _run, _random) = (room, run, room.Random);
            _room.Random = _chance = new ChanceWatch(_random);
            _secrets = new SecretWatch(room, way.Player, way.Known) { RuleByRule = true };
            _secrets.Knows(button?.AvailableWhen);
            _secrets.Knows(button?.ShownWhen);
        }

        public void Dispose()
        {
            _room.Random = _random;
            _secrets.Dispose();
            if (_chance.Used || _secrets.Seen) _run.WayBack = null;
        }
    }

    /// <summary>A step has run: whether the way back is still there after it.</summary>
    /// <param name="values">The values before it.</param>
    private bool KeepsWayBack(RunState run, WayBack way, QueuedAction step, VariableStore values)
    {
        if (_room.Ended) return false;
        // The hand move itself, which Back takes back: it may not have shown a card to anybody
        if (step.Rule == null) return !WayBack.FacesOn(_room).Except(way.Faces).Any();
        switch ((ActionEnum)step.Action.Id)
        {
            case ActionEnum.Ask:
                return run.Question is not { } question || question.Waiting is [var asked] && asked == way.Player &&
                    (question.Cards == null || CardChoice.ShownTo(_room, question).All(way.Faces.Contains));
            case ActionEnum.SetVariable or ActionEnum.ChangeVariable or ActionEnum.AdvanceVariable or ActionEnum.ChangePlayerList:
                return _room.VariableValues.Frozen().ChangedSince(values).All(changed =>
                    _room.GetVariable(changed.Variable) is { Scope: not VariableScopeEnum.Card } def &&
                    !_room.Players.Where(p => p.Id != way.Player).Select(p => (int?)p.Id).Append(null).Any(other => _room.SeesVariable(def, changed.Owner, other)));
            default:
                return step.Action.Id == NothingChosen.Id;
        }
    }

    /// <summary>
    /// Whether this player may go back from the question the rules wait on. A person only: bots are never offered it (they
    /// could go back and forth for ever).
    /// </summary>
    public bool MayGoBack(int? playerId) => Current is { WayBack: { } way, Question: { Back: true } question } && playerId == way.Player &&
        question.Waiting is [var asked] && asked == way.Player && _room.GetUserIdForPlayer(way.Player) != null &&
        LimitsOf(question).All(t => t.LeftAt(_room.Timers.Time.Now) > 0);

    /// <summary>
    /// The player takes the last thing they did back: their answer to the question before this one, or the button or move that
    /// started it all; then it is their move again. Time that was used stays used. Null on success (or when it comes late), else why not.
    /// </summary>
    /// <param name="number">The question it is for (null: the one asked now).</param>
    public string? GoBack(int playerId, int? number = null)
    {
        if (Current is not { Question: { } question } run || number != null && number != question.Number) return null;
        if (!MayGoBack(playerId)) return "You can't go back from this question.";
        var to = run.WayBack!.To;
        KeepTimeUsed(question);
        EndLimit(question, null);
        to.Restore(_room, timers: false);
        if (Current is { Question: { } earlier })
        {
            earlier.Number = ++_room.QuestionNumber;
            earlier.Limits.Clear();
            BeginLimit(earlier);
        }
        else _room.ForgetUndo(to);

        _room.Log.Event($"{PlayerName(playerId)} went back");
        return null;
    }

    /// <summary>The player answers: from the next question Back leads to this one. Every other answer (a bot's, the default when the time is up) ends the way.</summary>
    private WayBack? BackToThis(RunState run, Question question, int playerId)
    {
        if (run.WayBack is not { } way || question.Waiting is not [var asked] || asked != playerId || playerId != way.Player || _room.GetUserIdForPlayer(playerId) == null) return null;
        if (LimitsOf(question).Any(t => t.LeftAt(_room.Timers.Time.Now) <= 0)) return null;
        KeepTimeUsed(question);
        var now = GameState.Capture(_room);
        // (a question without Back told the others all there was: what came before it is final)
        return way with { To = now, Start = question.Back ? way.Start : now, Known = new(way.Known), Answered = true };
    }

    // ---- what the others know meanwhile

    /// <summary>
    /// Whether this viewer (null = a spectator) isn't told yet what the asked player did: an answer, or a value set on the way to
    /// this question, may still be taken back.
    /// </summary>
    public bool KeepsFrom(int? viewer) => Current is { WayBack: { } way } && viewer != way.Player && MayGoBack(way.Player) &&
        (way.Answered || OpenValues(way).Count > 0);

    /// <summary>The values that go back with the way (variable, owner).</summary>
    private HashSet<(int, int)> OpenValues(WayBack way) => _room.VariableValues.ChangedSince(way.Start.Values).ToHashSet();

    /// <summary>For the rules that show or play something while this question is open: whether they read what may still be taken back.</summary>
    private SecretWatch? WatchOpenValues(RunState? waiting) =>
        waiting is { WayBack: { } way } && MayGoBack(way.Player) && OpenValues(way) is { Count: > 0 } open ? new SecretWatch(_room, way.Player) { Only = open } : null;

    /// <summary>
    /// A question is open: whether the others' boards show that values changed on the way to it. They are compared with what they
    /// would be with the values the others know, as a whole, so whatever a game lets hang on a value counts.
    /// </summary>
    private bool OthersNotice(WayBack way)
    {
        if (!MayGoBack(way.Player) || OpenValues(way).Count == 0) return false;
        var others = _room.Players.Where(p => p.Id != way.Player).Select(p => SeatUser.IdFor(p.Id)).Append("").ToList();
        List<string> Boards() => others.Select(other =>
        {
            var board = GameBroadcaster.Build(_room, other, acting: new());
            // (time goes on between the two looks; and of the question KeepsFrom tells them nothing)
            board.Clocks = new();
            board.Question = null;
            return System.Text.Json.JsonSerializer.Serialize(board);
        }).ToList();

        // (this look is nobody's: the player learns nothing from it)
        var watch = SecretWatch.Now;
        if (watch != null) watch.Off = true;
        var values = _room.VariableValues;
        try
        {
            List<string> known;
            try
            {
                _room.VariableValues = way.Start.Values;
                known = Boards();
            }
            finally
            {
                _room.VariableValues = values;
            }

            return !Boards().SequenceEqual(known);
        }
        finally
        {
            if (watch != null) watch.Off = false;
        }
    }

    // ---- the time of a question that is asked again

    /// <summary>What was left (milliseconds) when a player answered a question or went back from it, by the step that asks it and whose timer it is.</summary>
    private readonly Dictionary<(Action Step, int Owner, int Player), double> _timeLeft = new();

    private IEnumerable<Engine.Timers.RunningTimer> LimitsOf(Question question) =>
        question.TimerId is not { } id ? Array.Empty<Engine.Timers.RunningTimer>()
            : question.Waiting.Select(p => (int?)p).Append(null).Select(owner => _room.Timers.Of(id, owner)).OfType<Engine.Timers.RunningTimer>();

    /// <summary>The timer this question started isn't fresh when the question comes again.</summary>
    private void KeepTimeUsed(Question question)
    {
        if (question is not { TimerId: { } id, Step: { } step, Waiting: [var player] }) return;
        foreach (var (owner, _) in question.Limits.Where(l => l.Value == LimitEnum.Started))
            if (_room.Timers.Of(id, owner == 0 ? null : owner) is { } timer) _timeLeft[(step, owner, player)] = timer.LeftAt(_room.Timers.Time.Now);
    }

    /// <summary>What is left for a question that was asked before (null: all of its time).</summary>
    private double? TimeLeft(Question question, int? owner) =>
        question is { Step: { } step, Waiting: [var player] } && _timeLeft.TryGetValue((step, owner ?? 0, player), out var left) ? left : null;

    /// <summary>
    /// The game goes on by what somebody did: the next questions have all their time. Not by a timer: a clock that warns would
    /// give the time back again and again.
    /// </summary>
    private void ForgetTimeUsed(RunState run)
    {
        if (!run.ByTimer) _timeLeft.Clear();
    }

    /// <summary>A game is set up, another one or this one again: no rules run and no time is used yet.</summary>
    public void StartOver()
    {
        Current = null;
        _timeLeft.Clear();
    }
}

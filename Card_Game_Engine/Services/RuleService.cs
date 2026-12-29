using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Functions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Services;

/// <summary>
/// Runs rules: fires event triggers, executes actions through the <see cref="EngineRegistry"/>, and after
/// each action checks which rules' triggers now match (comparing the state before and after the action).
/// A rule marked <see cref="Rule.FinishFirst"/> runs as one step: no checks between its actions, then one check
/// comparing the state before its first action with the state after its last.
///
/// Each event (Game Start, a button, a hand move) becomes a <see cref="RunState"/> on the room. It normally runs to
/// the end at once; with the debugger on it can stop between two actions and carry on later (<see cref="Step"/>,
/// <see cref="Continue"/>). Everything is logged in <see cref="Room.Log"/>.
/// </summary>
public partial class RuleService
{
    /// <summary>v0.56, a try on a copy (Rehearsal): the rules run only until cards move, or for so many actions.</summary>
    public bool OnlyToFirstMove { get; set; }
    private const int MostRehearsed = 40;

    private readonly Room _room;
    private readonly ActionFunctions _actionFunctions;

    public RuleService(Room room)
    {
        _room = room;
        _actionFunctions = new ActionFunctions(room);
    }

    /// <summary>The event whose rules are still running: only set while the debugger has stopped it.</summary>
    public RunState? Current { get; internal set; }

    /// <summary>
    /// The rules stopped partway, in the debugger or for a question (Ask): nobody may act until the host steps or
    /// continues, or the asked players answer.
    /// </summary>
    public bool IsPaused => Current != null;

    /// <summary>The question the rules wait on (v0.41), or null.</summary>
    public Question? Asking => Current?.Question;

    /// <summary>
    /// v0.51: what started the rule whose step is running, or whose inner rules are being decided (the cards that
    /// moved, whose variable changed): formulas read it as moved and changed. Null between steps.
    /// </summary>
    public Happened? Happening { get; private set; }

    /// <summary>Most actions one event may set off (its own and every rule they trigger) before the chain is stopped.</summary>
    public const int MaxChainedActions = 1000;

    public void FireTriggerIfFound(int trigger, string? userId = null, string? eventText = null)
    {
        BeforeEvent(userId);

        // Starting the game puts variables back to their starting values before its rules run.
        GameSnapshot? startBefore = null;
        if (trigger == (int)TriggerEnum.GameStart)
        {
            // v0.58: bots practise from here, and each seat's memory of the cards starts with the deal
            if (!_room.IsPretend && (_room.Observer == null || _room.KeepsMemory))
            {
                _room.Opening = GameState.Capture(_room);
                _room.Memory = new Card_Game_Engine.Engine.Bots.SeatMemory(_room);
            }

            if (!_room.IsPretend) _room.Seats.GameStarts();
            _room.ResetVariables(starting: true);
            _room.Started = true;
            startBefore = GameSnapshot.CopyOf(_room);
        }

        var run = new RunState(BySeat(userId), eventText ?? EventText(trigger, userId)) { StartBefore = startBefore, Pressed = trigger < 0, WayBack = StartOfWayBack(userId) };
        using var watch = WatchWayBack(run, _room.ManualTriggers.FirstOrDefault(t => t.Id == trigger));

        // Rule by rule, each rule's list in order. Its inner rules are checked when they are reached (v0.52), as an
        // event check: "on change" conditions count as changed.
        var live = GameSnapshot.LiveOf(_room);
        var eventContext = new TriggerContext(_room, live, live) { IsEventCheck = true };
        var families = new Dictionary<string, object>();
        foreach (var rule in _room.Rules)
        {
            if (rule.Triggers.Any(t => t.Id == trigger))
                run.Queue.AddRange(ActionsOf(rule, eventContext, FamilyGroup(rule, families), run));
        }

        Start(run);
    }

    /// <summary>
    /// A player action is done (v0.38): the rules that start with it run, and for as long as this event runs
    /// the variables its picks fill read as what the player picked.
    /// </summary>
    public void FireAction(Card_Game_Engine.Models.CreateGame.Classes.ManualTrigger action, string? userId,
        Card_Game_Engine.Engine.Picks.PickSet picks, string? eventText = null)
    {
        BeforeEvent(userId);
        var what = eventText != null ? "" : Card_Game_Engine.Engine.Picks.PickEngine.Describe(_room, picks);
        var run = new RunState(BySeat(userId), eventText ?? $"{Sentences.Who(_room, userId)}: \"{action.Name}\"" +
            (what.Length > 0 ? $" with {what}" : "")) { Picks = picks, Pressed = true, WayBack = StartOfWayBack(userId) };
        using var watch = WatchWayBack(run, action);

        // The picks must be readable while the inner rules are decided, before anything runs
        Current = run;
        var live = GameSnapshot.LiveOf(_room);
        var eventContext = new TriggerContext(_room, live, live) { IsEventCheck = true };
        var families = new Dictionary<string, object>();
        foreach (var rule in _room.Rules)
        {
            if (rule.Triggers.Any(t => t.Id == action.Id))
                run.Queue.AddRange(ActionsOf(rule, eventContext, FamilyGroup(rule, families), run));
        }

        Start(run);
    }

    /// <summary>Runs actions from outside the rules (a hand move): each one is checked on its own.</summary>
    public void ProcessActions(List<Action> actions, string? userId = null, string? eventText = null)
    {
        BeforeEvent(userId);
        var run = new RunState(BySeat(userId), eventText ?? $"{Sentences.Who(_room, userId)}: " +
            string.Join("; ", actions.Select(a => Sentences.Describe(a, _room)))) { WayBack = StartOfWayBack(userId) };
        using var watch = WatchWayBack(run);
        run.Queue.AddRange(actions.Select(a => new QueuedAction(a, null)));
        Start(run);
    }

    /// <summary>Runs the next waiting action and stops again (debugger). False: nothing was waiting.</summary>
    public bool Step()
    {
        if (Current is not { } run || run.Question != null) return false;
        using var watch = WatchWayBack(run);
        Drive(run, singleStep: true, resuming: true);
        return true;
    }

    /// <summary>Carries on until the event is done or the next breakpoint (debugger).</summary>
    public bool Continue()
    {
        if (Current is not { } run || run.Question != null) return false;
        run.RunToEnd = true;
        using var watch = WatchWayBack(run);
        Drive(run, singleStep: false, resuming: true);
        return true;
    }

    /// <summary>
    /// v0.58: who acted, by their seat: "me" stays this player to the end of the event, also when a bot takes over the seat
    /// or its player comes back while the rules wait for an answer.
    /// </summary>
    private string? BySeat(string? userId) =>
        userId != null && _room.GetPlayerIdForUser(userId) is { } player ? SeatUser.IdFor(player) : userId;

    /// <summary>Saves what the undo and the debugger's Step back need, before an event changes anything.</summary>
    private void BeforeEvent(string? userId)
    {
        if (Current != null)
            throw new InvalidOperationException("The rules are paused in the debugger: step or continue first.");
        _room.Debugger?.Save(_room);
        if (_room.AllowUndo && userId != null && _room.Started)
            _room.SaveUndo(userId);
    }

    private string EventText(int trigger, string? userId)
    {
        if (trigger == (int)TriggerEnum.GameStart) return "The game starts";
        var button = _room.ManualTriggers.FirstOrDefault(t => t.Id == trigger);
        return button != null
            ? $"{Sentences.Who(_room, userId)} pressed \"{button.Name}\""
            : $"Trigger {trigger}";
    }

    private void Start(RunState run)
    {
        Current = run;
        _room.Log.Event(run.EventText);
        _room.NameLastUndo(run.EventText);
        if (run.Queue.Count == 0 && !_room.IsPretend && !OnlyToFirstMove)
            Console.WriteLine($"Room {_room.Id}: nothing to run for \"{run.EventText}\".");

        ExpandFront(run);

        // Step mode stops as soon as an event starts, so the host sees everything it queued.
        if (_room.Debugger is { Mode: DebugModeEnum.Step } debugger && run.Queue.Count > 0 && !run.OnlyTells)
        {
            debugger.PauseReason = "Step";
            _room.Log.Pause($"Paused: {run.EventText}");
            return;
        }

        Drive(run, singleStep: false, resuming: false);
    }

    /// <summary>
    /// Runs waiting actions until none are left (the event is done) or the debugger stops. Resuming, the first action
    /// runs without asking the debugger again (it already stopped there).
    /// </summary>
    private void Drive(RunState run, bool singleStep, bool resuming)
    {
        var ran = 0;
        while (true)
        {
            // v0.52: an inner rule or a block at the front is decided now, everything above it has run
            if (run.Question == null) ExpandFront(run);
            if (run.Queue.Count == 0) break;
            var debugger = run.OnlyTells ? null : _room.Debugger;
            if (debugger != null)
            {
                if (singleStep && ran == 1) return;
                if (!singleStep && !(resuming && ran == 0) && debugger.StopsBefore(_room, run, run.Queue[0]))
                {
                    _room.Log.Pause($"Paused: {debugger.PauseReason}");
                    return;
                }

                debugger.Save(_room);
            }

            if (!RunNext(run, out var before)) break;
            ran++;
            if (OnlyToFirstMove && (_room.PendingMotions.Count > 0 || run.Question != null || ran >= MostRehearsed))
            {
                Current = null;
                return;
            }

            // An Ask: bots answer at once; the rules wait here for the people.
            if (run.Question != null)
            {
                AnswerBots(run);
                AnswerLate(run); // v0.60: its time was over before it was asked
                if (run.Question != null)
                {
                    if (run.WayBack is { } way && OthersNotice(way)) run.WayBack = null; // v0.59
                    return;
                }
            }

            if (debugger != null && !singleStep && run.Queue.Count > 0 && debugger.WatchHit(_room, before))
            {
                _room.Log.Pause($"Paused: {debugger.PauseReason}");
                return;
            }
        }

        Finish(run);
    }

    private void Finish(RunState run)
    {
        Current = null;
        if (run.WayBack is not { Answered: false }) ForgetTimeUsed(run); // (nothing came of it, nothing was answered: not yet)
        TrapDetector.AfterGameStart(_room, run);
    }

    /// <summary>Runs the first waiting action and queues what it sets off. False: the chain was stopped.</summary>
    private bool RunNext(RunState run, out GameSnapshot before)
    {
        // A rule whose action keeps its own condition true (e.g. a continuous check that sets a variable)
        // would run forever and freeze the room: stop the chain and tell the players instead.
        before = null!;
        if (++run.Executed > MaxChainedActions)
        {
            if (_room.IsPretend)
            {
                run.Queue.Clear();
                return false;
            }

            // v0.52: name the rules that kept starting each other (those that ran again and again at the end)
            var looping = LoopingRules(run);
            Console.WriteLine($"Room {_room.Id}: more than {MaxChainedActions} chained actions, stopped: {looping}.");
            _room.Say(new Card_Game_Engine.Engine.Actions.GameMessage(
                "Rules stopped",
                $"The rules ran more than {MaxChainedActions} actions in a row: {looping}, so they were stopped. " +
                "Make one of them wait for a value the others' changes can't give (the checker names such rules).",
                Card_Game_Engine.Engine.Actions.MessageStyleEnum.Banner, null));
            _room.ReportRuleProblem("A chain of rules", $"more than {MaxChainedActions} actions in a row: {looping}");
            run.Queue.Clear();
            return false;
        }

        var next = run.Queue[0];
        run.Queue.RemoveAt(0);
        if (next.Secret) SecretWatch.Now?.See();
        if (next.Rule != null)
        {
            run.Recent.Add(next.Rule);
            if (run.Recent.Count > 300) run.Recent.RemoveAt(0);
        }
        run.Waiting.Remove(RunState.WaitKey(next));
        if (next.Group == null || next.Group != run.Group)
        {
            run.Group = next.Group;
            run.GroupBefore = null;
        }

        // (v0.61: only what a rule or the debugger compares with later is worth a copy of everything)
        var watched = _room.Debugger != null || AnyRuleWatches();
        before = run.GroupBefore ?? (watched ? GameSnapshot.CopyOf(_room) : GameSnapshot.LiveOf(_room));
        if (run.Group != null) run.GroupBefore = before;

        // Each action is its own animation step on the board; those of one "at the same time" block are one step (v0.56)
        if (next.Together != null && ReferenceEquals(next.Together, run.Together))
        {
            _room.MotionPart++;
        }
        else
        {
            _room.MotionStep++;
            _room.MotionPart = 0;
        }

        run.Together = next.Together;
        _room.Log.ActionRun(next.Action, next.Rule);
        _room.Observer?.ActionRun(next.Action, next.Rule);
        var endedBefore = _room.Ended;
        var valuesBefore = run.WayBack == null ? null : _room.VariableValues.Frozen();
        _room.Table.Before();
        ExecuteAction(next, run.UserId);
        _room.LayLastCards();
        if (run.WayBack is { } way && !KeepsWayBack(run, way, next, valuesBefore!)) run.WayBack = null; // v0.59
        if (run.WayBack == null) ForgetTimeUsed(run);
        _room.Table.After(_room.MotionStep);
        _room.Memory?.Follow(_room);
        if (OnlyToFirstMove && _room.PendingMotions.Count > 0) return true; // (what the move sets off isn't asked for)

        // End Game ends the rules too: what was still waiting (the rest of this rule, other rules the same event
        // set off) doesn't run, so the table stays as it was when the game was won.
        if (_room.Ended && !endedBefore)
        {
            run.Queue.Clear();
            run.Waiting.Clear();
            run.Group = null;
            run.GroupBefore = null;
            return true;
        }

        // Inside a "finish first" rule, the others wait until its last action has run (an inner rule or block
        // next in it is decided first: it may add nothing).
        if (run.Question == null) ExpandFront(run);
        if (run.Group != null && run.Queue.Count > 0 && run.Queue[0].Group == run.Group) return true;
        run.Group = null;
        run.GroupBefore = null;

        if (!run.OnlyTells && watched) QueueTriggered(run, before);
        return true;
    }

    /// <summary>
    /// v0.61: whether any rule starts by itself when something changes. Where all of them start with the game or a player's
    /// action, a step sets off nothing. (Rules inside others are looked at when they are reached, without the state before.)
    /// </summary>
    private bool AnyRuleWatches()
    {
        foreach (var rule in _room.Rules)
        foreach (var trigger in rule.Triggers)
            if (trigger.Id != (int)TriggerEnum.GameStart && EngineRegistry.GetTrigger(trigger.Id) != null)
                return true;
        return false;
    }

    /// <summary>Queues the rules whose triggers match the change from <paramref name="before"/> to now.</summary>
    private void QueueTriggered(RunState run, GameSnapshot before)
    {
        var context = new TriggerContext(_room, before, GameSnapshot.LiveOf(_room));
        var families = new Dictionary<string, object>();
        var watch = SecretWatch.Now;
        var secret = watch is { Seen: true };
        foreach (var rule in _room.Rules)
        {
            if (watch is { RuleByRule: true }) watch.Asked(secret);
            // v0.51: once for each occasion (each player whose Score changed), each with what happened
            foreach (var happened in Occasions(rule, context))
            foreach (var triggered in ActionsOf(rule, context, FamilyGroup(rule, families), run, happened))
            {
                if (run.Waiting.Add(RunState.WaitKey(triggered)))
                    run.Queue.Add(watch is { Seen: true } ? triggered with { Secret = true } : triggered);
            }
        }

        watch?.Asked(secret);
    }

    // ------------------------------------------------------------------ questions (v0.41)

    /// <summary>The Ask action stops the rules after it with this question.</summary>
    public void Ask(Question question)
    {
        if (Current is not { } run) throw new InvalidOperationException("Ask: no rules are running.");
        // v0.60: a vote nobody is asked in, or whose result is clear already
        if (question.Vote is { } vote && !vote.Open(question.Waiting))
        {
            Count(question);
            return;
        }

        if (question.Waiting.Count == 0) return;
        BeginLimit(question); // (a time that can't be worked out: the step fails as a whole, nobody is asked)
        run.Question = question;
        question.Number = ++_room.QuestionNumber;
        _room.Log.Pause($"Waiting for {string.Join(", ", question.Waiting.Select(PlayerName))} to " +
                        (question.Vote != null ? "vote" : $"choose {_room.GetVariable(question.VariableId)?.Name ?? "a value"}"));
    }

    /// <summary>
    /// A player answers the question: the value is checked, stored, and once nobody is left to answer the rules carry
    /// on with the next action. Null on success, else why not (the player is asked again).
    /// </summary>
    /// <param name="number">v0.60: the question it answers (null: the one asked now). A late answer to an earlier one is left out.</param>
    public string? Answer(int playerId, string? text, int? number = null)
    {
        if (Current is not { Question: { } question } run) return number != null ? null : "Nobody is being asked anything right now.";
        if (number != null && number != question.Number) return null;
        if (!question.Waiting.Contains(playerId)) return number != null ? null : "You aren't being asked anything right now.";
        if (question.Def(_room, playerId) is not { } def)
        {
            question.Waiting.Clear();
        }
        else
        {
            string value;
            try
            {
                value = question.Cards != null ? Card_Game_Engine.Engine.Variables.CardChoice.Check(question, text)
                    : Card_Game_Engine.Engine.Variables.Asking.Check(def, text, _room.Players);
            }
            catch (ArgumentException e)
            {
                return e.Message;
            }

            run.WayBack = BackToThis(run, question, playerId); // v0.59
            using var watch = WatchWayBack(run);
            Store(run, question, def, playerId, value);
            AnswerBots(run);
            if (run.Question == null) Drive(run, singleStep: false, resuming: false);
            return null;
        }

        AnswerBots(run);
        if (run.Question == null) Drive(run, singleStep: false, resuming: false);
        return null;
    }

    /// <summary>
    /// Bots answer the question now, for every asked seat a bot plays with no person on it (a seat whose player
    /// left and got a bot too): the default, or a random allowed value in Simulate's Vary the options and in its votes. Then, if
    /// nobody is left, the rules carry on.
    /// </summary>
    public void AnswerBots()
    {
        if (Current is not { Question: not null } run) return;
        AnswerBots(run);
        if (run.Question == null) Drive(run, singleStep: false, resuming: false);
    }

    /// <summary>
    /// v0.60: a vote still waits for a person. Bots leave them the first word for a while: several quick bots would decide it
    /// before anybody has read the question.
    /// </summary>
    public bool PeopleVote => !_room.IsPretend && _room.Observer == null &&
        Asking is { Vote: not null } question && question.Waiting.Any(p => _room.GetUserIdForPlayer(p) != null);

    /// <summary>
    /// What a bot answers that doesn't think about it: what is picked for the seat. (v0.60: in a vote an Easy bot says yes, so the
    /// game goes on; among choices or players it has no favourite.)
    /// </summary>
    public string? UsualAnswer(int player) =>
        Asking is not { } question ? null
        : question.Vote is { On: not VoteOnEnum.YesOrNo } && question.Def(_room, player) is { } def
            ? Card_Game_Engine.Engine.Variables.Asking.RandomValue(def, _room.Players, _room.Random)
            : question.Defaults.GetValueOrDefault(player);

    private void AnswerBots(RunState run)
    {
        if (run.Question is not { } question) return;
        foreach (var player in question.Waiting.ToList())
        {
            var def = question.Def(_room, player);
            if (run.Question != question) return; // v0.60: a vote is over as soon as nothing can change it
            if (_room.GetBot(player) is not { } bot || _room.GetUserIdForPlayer(player) != null) continue;
            if (bot.ThinksAboutAnswers && !_room.IsPretend) continue; // v0.58: it answers when it has thought
            if (bot.Mode == BotModeEnum.Auto && PeopleVote) continue; // v0.60: BotService has it answer after them
            run.WayBack = null; // (v0.59: not the player's own answer)
            if (def == null)
            {
                question.Waiting.Remove(player);
                continue;
            }

            var value = UsualAnswer(player) ?? "";
            if (question.Cards is { } cards) // v0.59: one of the cards
            {
                if (_room.BotsAnswerAtRandom) value = (_room.Random.Next(cards.Count) + 1).ToString();
                Store(run, question, def, player, Card_Game_Engine.Engine.Variables.CardChoice.Nearest(_room, question, value));
                continue;
            }

            // (v0.60: a vote in Simulate goes both ways, so both are tried; nor does a bot that thinks know what another will vote)
            if ((_room.BotsAnswerAtRandom || question.Vote != null && (_room.Observer != null || _room.IsPretend)) &&
                Card_Game_Engine.Engine.Variables.Asking.RandomValue(def, _room.Players, _room.Random) is { } random)
                value = random;
            if (!Card_Game_Engine.Engine.Variables.Asking.Allowed(def, value, _room.Players))
                value = Card_Game_Engine.Engine.Variables.Asking.Nearest(def, value, _room.Players);
            Store(run, question, def, player, value);
        }

        if (question.Waiting.Count == 0) run.Question = null;
    }

    /// <summary>Stores one answer and queues the rules it sets off (they run once everyone answered). Null: no vote was given.</summary>
    private void Store(RunState run, Question question, Card_Game_Engine.Engine.Variables.VariableDefinition def,
        int playerId, string? value)
    {
        _room.Debugger?.Save(_room);
        var before = GameSnapshot.CopyOf(_room);
        if (question.Vote != null)
        {
            Cast(run, question, playerId, value);
            if (question.Waiting.Count == 0) Count(question);
        }
        else
        {
            var owner = question.EachOwn ? playerId : Card_Game_Engine.Engine.Variables.VariableStore.GameOwner;
            _room.VariableValues.Set(def.Id, owner, value!);
            if (question.Cards != null) _room.Memory?.Chose(def.Id, owner, playerId, _room.VariableValues.Get(def.Id, owner)!, question.Cards);
            question.Waiting.Remove(playerId);
            // An answer each player gives for themselves may be secret (a bid): the log says only that they answered
            // (nor which card was taken: it may lie face down).
            _room.Log.Event(question.EachOwn || question.Cards != null
                ? $"{PlayerName(playerId)} answered \"{question.Text}\""
                : $"{PlayerName(playerId)} chose {Card_Game_Engine.Engine.Variables.VariableValues.Display(def, value!, _room.Players)} " +
                  $"for {def.Name}");
        }

        EndLimit(question, question.Waiting.Count == 0 ? null : playerId);
        if (question.Waiting.Count == 0) run.Question = null;

        // Inside a "finish first" rule the change is checked with the rest of the rule, at its end.
        if (run.Question == null) ExpandFront(run);
        if (run.Group != null && run.Queue.Count > 0 && run.Queue[0].Group == run.Group) return;
        run.Group = null;
        run.GroupBefore = null;
        QueueTriggered(run, before);
    }

    private string PlayerName(int playerId) => _room.GetPlayer(playerId)?.Role ?? $"Player {playerId}";

    /// <summary>
    /// Runs one action. An action that can't run (a setting missing or out of the board) is skipped and reported to
    /// the host: a broken game must never crash the room.
    /// </summary>
    private void ExecuteAction(QueuedAction queued, string? userId = null)
    {
        var action = queued.Action;
        if (action.Id == NothingChosen.Id) return; // a step with nothing chosen yet (v0.49): nothing to do
        var handler = EngineRegistry.GetAction(action.Id);
        if (handler == null)
        {
            Console.WriteLine($"Unknown action id {action.Id}; skipped.");
            return;
        }

        var outer = Happening;
        Happening = queued.Happened;
        try
        {
            handler.Execute(action, new ActionContext(_room, _actionFunctions, userId));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or InvalidCastException
                                      or FormatException or Card_Game_Engine.Engine.Expressions.ExpressionException)
        {
            _room.ReportRuleProblem($"{RuleName(queued.Rule)}: {handler.Definition.Display}", e.Message);
        }
        finally
        {
            Happening = outer;
        }
    }

    private string RuleName(Rule? rule) => RuleName(_room, rule);

    /// <summary>
    /// v0.52: the rules of a loop, in the order they ran: those (counted by their number in the file, inner rules with
    /// their rule) that ran at least a quarter as often as the busiest one in the last actions, in file order.
    /// </summary>
    private string LoopingRules(RunState run)
    {
        var byTop = run.Recent.Select(r => (Rule: r, Top: (_room.RuleNumber(r) ?? "?").Split('.')[0])).ToList();
        if (byTop.Count == 0) return "a rule keeps starting itself or another rule";
        var counts = byTop.GroupBy(x => x.Top).ToDictionary(g => g.Key, g => g.Count());
        var most = counts.Values.Max();
        var tops = byTop.Select(x => x.Top).Distinct().Where(t => counts[t] * 4 >= most)
            .OrderBy(t => int.TryParse(t, out var n) ? n : int.MaxValue).ToList();
        string Name(string top) => byTop.FirstOrDefault(x => (_room.RuleNumber(x.Rule) ?? "") == top).Rule is { } own
            ? RuleName(own)
            : $"Rule {top}";
        return tops.Count == 1
            ? $"{Name(tops[0])} keeps starting itself"
            : $"{string.Join(", ", tops.Take(tops.Count - 1).Select(Name))} and {Name(tops[^1])} keep starting each other";
    }

    /// <summary>How problems name a rule: its path and description, e.g. Rule 15.9 "Count the card".</summary>
    private static string RuleName(Room room, Rule? rule) => rule == null ? "An action" : $"Rule {room.RuleNumber(rule) ?? "?"}" +
        (string.IsNullOrWhiteSpace(rule.Description) ? "" : $" \"{rule.Description}\"");

    /// <summary>
    /// A rule that fired: its list, in order (v0.52: actions, inner rules and blocks; an inner rule or block is decided
    /// when it reaches the front of the queue, <see cref="ExpandFront"/>). A "finish first" rule (or one inside it)
    /// makes one group.
    /// </summary>
    /// <param name="context">The event the rule fired on; its inner rules are checked against the state before it.</param>
    /// <param name="happened">v0.51: what started the rule (moved, changed); its inner rules inherit it.</param>
    private List<QueuedAction> ActionsOf(Rule rule, TriggerContext context, object? group, RunState run,
        Happened? happened = null)
    {
        run.Fired.Add(rule);
        _room.Observer?.RuleFired(rule);
        // v0.54: its inner rules know who acts, as its steps do (ExecuteAction gets the run's user)
        if (context.Me == null && run.UserId != null && _room.GetPlayerIdForUser(run.UserId) is { } me)
            context = new TriggerContext(_room, context.Before, context.After) { IsEventCheck = context.IsEventCheck, Me = me };
        var own = group ?? (rule.FinishFirst ? new object() : null);
        // The rule's list starts now: what comes before its first action (inner rules, blocks) is decided now
        var items = Items(rule.Actions, rule, own, happened, context);
        Expand(items, run);
        return items;
    }

    private static List<QueuedAction> Items(List<Action>? list, Rule rule, object? group, Happened? happened,
        TriggerContext context)
    {
        var firing = new object();
        return (list ?? new()).Select(a => new QueuedAction(a, group, rule, happened, context, list, Firing: firing)).ToList();
    }

    /// <summary>
    /// v0.56: what an "at the same time" block's items share: the block's own object, one for all its rows (the copies one
    /// block was opened into stand next to each other in the same run of their list). Inside another such block: that one's.
    /// </summary>
    private static object? TogetherOf(QueuedAction item, RunState run)
    {
        if (item.Together != null || item.Action.AtOnce != true) return item.Together;
        if (item.Action.Family is { } family && run.LastTogether is { } last && ReferenceEquals(last.Firing, item.Firing) && last.Family == family)
            return last.Items;
        var items = new object();
        run.LastTogether = (item.Firing, item.Action.Family, items);
        return items;
    }

    /// <summary>
    /// v0.52: while the front of the queue is an inner rule or a block, decide it now (everything above it in its list
    /// has run; a rule's list starts when the rule fires, so what comes before its first action is decided then) and put what it runs in its place. An inner rule is checked as inner rules always were, as an event
    /// check ("on change" counts as changed) against the state before its rule's event and the game as it is now;
    /// with "Otherwise" only when the inner rule above it did not run (no trigger: always then). A block (one row's,
    /// once opened) runs its list when its where holds now.
    /// </summary>
    private void ExpandFront(RunState run) => Expand(run.Queue, run);

    /// <summary>As <see cref="ExpandFront"/>, for a list of waiting items (the run's queue, or a rule's list as it fires).</summary>
    private void Expand(List<QueuedAction> queue, RunState run)
    {
        while (queue.Count > 0 && !queue[0].Action.IsStep)
        {
            var item = queue[0];
            queue.RemoveAt(0);
            if (ReferenceEquals(queue, run.Queue)) run.Waiting.Remove(RunState.WaitKey(item));
            var rule = item.Rule!;
            var context = item.Context ?? new TriggerContext(_room, GameSnapshot.LiveOf(_room), GameSnapshot.LiveOf(_room));
            var added = new List<QueuedAction>();
            var outer = Happening;
            Happening = item.Happened;
            try
            {
                if (item.Action.Rule is { } inner)
                {
                    var ran = item.AboveRan && inner.Otherwise;
                    if (!ran)
                    {
                        var now = new TriggerContext(_room, context.Before, GameSnapshot.LiveOf(_room)) { IsEventCheck = true, Me = context.Me };
                        var occasions = inner.Triggers.Count == 0
                            ? inner.Otherwise ? new List<Happened> { new() } : new List<Happened>()
                            : Occasions(inner, now);
                        foreach (var occasion in occasions)
                            added.AddRange(ActionsOf(inner, context, item.Group, run, occasion.Over(item.Happened)));
                        ran = occasions.Count > 0;
                    }

                    // The next item of the same list, if it is "otherwise" to this one, needs to know
                    if (queue.Count > 0 && ReferenceEquals(queue[0].In, item.In) && queue[0].Action.Rule is { Otherwise: true })
                        queue[0] = queue[0] with { AboveRan = ran };
                }
                else if (WhereHolds(item.Action, rule, context.Me))
                {
                    added = Items(item.Action.Actions, rule, item.Group, item.Happened, context);
                }
            }
            finally
            {
                Happening = outer;
            }

            if (TogetherOf(item, run) is { } together) added = added.Select(a => a with { Together = together }).ToList();
            queue.InsertRange(0, added);
        }
    }

    /// <summary>
    /// A block's where (one row's, once opened) on the game as it is now; none: every row. It reads what the steps inside
    /// read: moved and changed (Happening), and who acts as me.
    /// </summary>
    private bool WhereHolds(Action block, Rule rule, int? me)
    {
        if (string.IsNullOrWhiteSpace(block.Where)) return true;
        try
        {
            return Card_Game_Engine.Engine.Expressions.Expression.Evaluate(block.Where,
                new Card_Game_Engine.Engine.Expressions.ExpressionContext(_room, GameSnapshot.LiveOf(_room), me)).AsBool();
        }
        catch (Card_Game_Engine.Engine.Expressions.ExpressionException e)
        {
            _room.ReportRuleProblem($"{RuleName(rule)}: For each row, where", e.Message);
            return false;
        }
    }

    /// <summary>
    /// The copies of one "for each row" rule (v0.45) that fire together and have Finish first on run as one group:
    /// every row's actions, then the other rules react once to the whole result. Null: the rule groups as always.
    /// </summary>
    private static object? FamilyGroup(Rule rule, Dictionary<string, object> families)
    {
        if (!rule.FinishFirst || string.IsNullOrEmpty(rule.Family)) return null;
        if (!families.TryGetValue(rule.Family, out var group)) families[rule.Family] = group = new object();
        return group;
    }

    /// <summary>A rule's triggers are OR-ed: one matching trigger is enough.</summary>
    internal static bool AreTriggersSatisfied(Rule rule, TriggerContext context) => Occasions(rule, context).Count > 0;

    /// <summary>
    /// v0.51: each time the rule runs now, with what happened (empty: none of its triggers matches). A trigger that
    /// tells nothing (a Condition) gives one occasion with nothing in it; triggers matching together are merged.
    /// </summary>
    internal static List<Happened> Occasions(Rule rule, TriggerContext context)
    {
        // Manual triggers (negative ids) and unknown ids have no handler and never match here.
        var occasions = new List<Happened>();
        foreach (var trigger in rule.Triggers)
        {
            var handler = EngineRegistry.GetTrigger(trigger.Id);
            if (handler == null) continue;
            try
            {
                if (handler is IGivesWhatHappened gives) occasions.AddRange(gives.Occasions(trigger, context));
                else if (handler.IsSatisfied(trigger, context)) occasions.Add(new Happened());
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or InvalidCastException
                                          or FormatException or Card_Game_Engine.Engine.Expressions.ExpressionException)
            {
                // A condition that can't be worked out counts as false; the host is told once.
                context.Room.ReportRuleProblem($"{RuleName(context.Room, rule)}: {handler.Definition.Display}", e.Message);
            }
        }

        return Happened.Merge(occasions);
    }
}

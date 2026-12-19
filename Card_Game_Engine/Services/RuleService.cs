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
public class RuleService
{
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
            _room.ResetVariables();
            _room.Started = true;
            startBefore = GameSnapshot.CopyOf(_room);
        }

        var run = new RunState(userId, eventText ?? EventText(trigger, userId)) { StartBefore = startBefore };

        // Rule by rule: a rule's own actions, then the actions of its inner rules that match, in order.
        // Inner rules are checked against the state at the moment of the event (before any action runs),
        // and as an event check: "on change" conditions count as changed (nothing has run yet).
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
        var what = Card_Game_Engine.Engine.Picks.PickEngine.Describe(_room, picks);
        var run = new RunState(userId, eventText ?? $"{Sentences.Who(_room, userId)}: \"{action.Name}\"" +
            (what.Length > 0 ? $" with {what}" : "")) { Picks = picks };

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
        var run = new RunState(userId, eventText ?? $"{Sentences.Who(_room, userId)}: " +
            string.Join("; ", actions.Select(a => Sentences.Describe(a, _room))));
        run.Queue.AddRange(actions.Select(a => new QueuedAction(a, null)));
        Start(run);
    }

    /// <summary>Runs the next waiting action and stops again (debugger). False: nothing was waiting.</summary>
    public bool Step()
    {
        if (Current is not { } run || run.Question != null) return false;
        Drive(run, singleStep: true, resuming: true);
        return true;
    }

    /// <summary>Carries on until the event is done or the next breakpoint (debugger).</summary>
    public bool Continue()
    {
        if (Current is not { } run || run.Question != null) return false;
        run.RunToEnd = true;
        Drive(run, singleStep: false, resuming: true);
        return true;
    }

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
        if (run.Queue.Count == 0)
            Console.WriteLine($"Room {_room.Id}: nothing to run for \"{run.EventText}\".");

        // Step mode stops as soon as an event starts, so the host sees everything it queued.
        if (_room.Debugger is { Mode: DebugModeEnum.Step } debugger && run.Queue.Count > 0)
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
        while (run.Queue.Count > 0)
        {
            var debugger = _room.Debugger;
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

            // An Ask: bots answer at once; the rules wait here for the people.
            if (run.Question != null)
            {
                AnswerBots(run);
                if (run.Question != null) return;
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
            // v0.51: name the rule that was about to run again (a rule that changes what it watches sets itself off)
            var looping = run.Queue.FirstOrDefault()?.Rule is { } rule ? RuleName(rule) : "a rule";
            Console.WriteLine($"Room {_room.Id}: more than {MaxChainedActions} chained actions, stopped at {looping}.");
            _room.PendingMessages.Add(new Card_Game_Engine.Engine.Actions.GameMessage(
                "Rules stopped",
                $"The rules ran more than {MaxChainedActions} actions in a row ({looping} keeps setting off itself " +
                "or another rule), so they were stopped. Check rules that fire continuously or whenever a variable " +
                "changes, and change what they watch.",
                Card_Game_Engine.Engine.Actions.MessageStyleEnum.Banner, null));
            _room.ReportRuleProblem("The rules", $"more than {MaxChainedActions} actions in a row, stopped at {looping}");
            run.Queue.Clear();
            return false;
        }

        var next = run.Queue[0];
        run.Queue.RemoveAt(0);
        run.Waiting.Remove(RunState.WaitKey(next));
        if (next.Group == null || next.Group != run.Group)
        {
            run.Group = next.Group;
            run.GroupBefore = null;
        }

        before = run.GroupBefore ?? GameSnapshot.CopyOf(_room);
        if (run.Group != null) run.GroupBefore = before;

        // Each action is its own animation step on the board.
        _room.MotionStep++;
        _room.Log.ActionRun(next.Action, next.Rule);
        _room.Observer?.ActionRun(next.Action, next.Rule);
        var endedBefore = _room.Ended;
        ExecuteAction(next, run.UserId);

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

        // A rule's last action: were its inner rules decided too early?
        if (next.Ends != null)
            foreach (var batch in next.Ends)
                TrapDetector.AfterRule(_room, batch);

        // Inside a "finish first" rule, the others wait until its last action has run.
        if (run.Group != null && run.Queue.Count > 0 && run.Queue[0].Group == run.Group) return true;
        run.Group = null;
        run.GroupBefore = null;

        QueueTriggered(run, before);
        return true;
    }

    /// <summary>Queues the rules whose triggers match the change from <paramref name="before"/> to now.</summary>
    private void QueueTriggered(RunState run, GameSnapshot before)
    {
        var context = new TriggerContext(_room, before, GameSnapshot.LiveOf(_room));
        var families = new Dictionary<string, object>();
        foreach (var rule in _room.Rules)
        {
            // v0.51: once for each occasion (each player whose Score changed), each with what happened
            foreach (var happened in Occasions(rule, context))
            foreach (var triggered in ActionsOf(rule, context, FamilyGroup(rule, families), run, happened))
            {
                if (run.Waiting.Add(RunState.WaitKey(triggered)))
                    run.Queue.Add(triggered);
            }
        }
    }

    // ------------------------------------------------------------------ questions (v0.41)

    /// <summary>The Ask action stops the rules after it with this question.</summary>
    public void Ask(Question question)
    {
        if (Current is not { } run) throw new InvalidOperationException("Ask: no rules are running.");
        if (question.Waiting.Count == 0) return;
        run.Question = question;
        var def = _room.GetVariable(question.VariableId);
        _room.Log.Pause($"Waiting for {string.Join(", ", question.Waiting.Select(PlayerName))} to choose " +
                        $"{def?.Name ?? "a value"}");
    }

    /// <summary>
    /// A player answers the question: the value is checked, stored, and once nobody is left to answer the rules carry
    /// on with the next action. Null on success, else why not (the player is asked again).
    /// </summary>
    public string? Answer(int playerId, string? text)
    {
        if (Current is not { Question: { } question } run) return "Nobody is being asked anything right now.";
        if (!question.Waiting.Contains(playerId)) return "You aren't being asked anything right now.";
        if (_room.GetVariable(question.VariableId) is not { } def)
        {
            question.Waiting.Clear();
        }
        else
        {
            string value;
            try
            {
                value = Card_Game_Engine.Engine.Variables.Asking.Check(def, text, _room.Players);
            }
            catch (ArgumentException e)
            {
                return e.Message;
            }

            Store(run, question, def, playerId, value);
        }

        AnswerBots(run);
        if (run.Question == null) Drive(run, singleStep: false, resuming: false);
        return null;
    }

    /// <summary>
    /// Bots answer the question now, for every asked seat a bot plays with no person on it (a seat whose player
    /// left and got a bot too): the default, or a random allowed value in Simulate's Vary the options. Then, if
    /// nobody is left, the rules carry on.
    /// </summary>
    public void AnswerBots()
    {
        if (Current is not { Question: not null } run) return;
        AnswerBots(run);
        if (run.Question == null) Drive(run, singleStep: false, resuming: false);
    }

    private void AnswerBots(RunState run)
    {
        if (run.Question is not { } question) return;
        var def = _room.GetVariable(question.VariableId);
        foreach (var player in question.Waiting.ToList())
        {
            if (_room.GetBot(player) == null || _room.GetUserIdForPlayer(player) != null) continue;
            if (def == null)
            {
                question.Waiting.Remove(player);
                continue;
            }

            var value = question.Defaults.GetValueOrDefault(player, "");
            if (_room.BotsAnswerAtRandom &&
                Card_Game_Engine.Engine.Variables.Asking.RandomValue(def, _room.Players, _room.Random) is { } random)
                value = random;
            if (!Card_Game_Engine.Engine.Variables.Asking.Allowed(def, value, _room.Players))
                value = Card_Game_Engine.Engine.Variables.Asking.Nearest(def, value, _room.Players);
            Store(run, question, def, player, value);
        }

        if (question.Waiting.Count == 0) run.Question = null;
    }

    /// <summary>Stores one answer and queues the rules it sets off (they run once everyone answered).</summary>
    private void Store(RunState run, Question question, Card_Game_Engine.Engine.Variables.VariableDefinition def,
        int playerId, string value)
    {
        _room.Debugger?.Save(_room);
        var before = GameSnapshot.CopyOf(_room);
        _room.VariableValues.Set(def.Id,
            question.EachOwn ? playerId : Card_Game_Engine.Engine.Variables.VariableStore.GameOwner, value);
        question.Waiting.Remove(playerId);
        // An answer each player gives for themselves may be secret (a bid): the log says only that they answered.
        _room.Log.Event(question.EachOwn
            ? $"{PlayerName(playerId)} answered \"{question.Text}\""
            : $"{PlayerName(playerId)} chose {Card_Game_Engine.Engine.Variables.VariableValues.Display(def, value, _room.Players)} " +
              $"for {def.Name}");
        if (question.Waiting.Count == 0) run.Question = null;

        // Inside a "finish first" rule the change is checked with the rest of the rule, at its end.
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

    /// <summary>How problems name a rule: its path and description, e.g. Rule 15.9 "Count the card".</summary>
    private static string RuleName(Room room, Rule? rule) => rule == null ? "An action" : $"Rule {room.RuleNumber(rule) ?? "?"}" +
        (string.IsNullOrWhiteSpace(rule.Description) ? "" : $" \"{rule.Description}\"");

    /// <summary>
    /// A rule that fired: its actions, then those of its inner rules that match. Inner rules are branches of the rule
    /// that just fired: they test the state as it is now, so "on change" conditions count as changed (the same as
    /// inner rules of buttons and Game Start). A "finish first" rule (or one inside it) makes one group. The last
    /// action carries how the inner rules were decided, to be checked again after it (<see cref="TrapDetector"/>).
    /// </summary>
    /// <param name="happened">v0.51: what started the rule (moved, changed); its inner rules inherit it.</param>
    private List<QueuedAction> ActionsOf(Rule rule, TriggerContext context, object? group, RunState run,
        Happened? happened = null)
    {
        run.Fired.Add(rule);
        _room.Observer?.RuleFired(rule);
        var own = group ?? (rule.FinishFirst ? new object() : null);
        var actions = rule.Actions.Select(a => new QueuedAction(a, own, rule, Happened: happened)).ToList();

        var inner = rule.Rules ?? new();
        if (inner.Count == 0) return actions;

        var innerContext = new TriggerContext(context.Room, context.Before, context.After) { IsEventCheck = true };
        var decisions = new List<(Rule, bool)>(inner.Count);
        var families = new Dictionary<string, object>();
        // An inner rule's condition may read what started its rule (moved.first.Suit = Hearts)
        var outer = Happening;
        Happening = happened;
        try
        {
            foreach (var innerRule in inner)
            {
                var occasions = Occasions(innerRule, innerContext);
                decisions.Add((innerRule, occasions.Count > 0));
                foreach (var occasion in occasions)
                    actions.AddRange(ActionsOf(innerRule, innerContext, own ?? FamilyGroup(innerRule, families), run,
                        occasion.Over(happened)));
            }
        }
        finally
        {
            Happening = outer;
        }

        if (actions.Count > 0)
        {
            var last = actions[^1];
            var batch = new RuleBatch(rule, decisions, context.After.Variables.DeepCopy());
            actions[^1] = last with { Ends = (last.Ends ?? Array.Empty<RuleBatch>()).Append(batch).ToList() };
        }

        return actions;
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

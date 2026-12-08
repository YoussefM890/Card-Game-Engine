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

    /// <summary>The debugger stopped the rules partway: nobody may act until the host steps or continues.</summary>
    public bool IsPaused => Current != null;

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
        foreach (var rule in _room.Rules)
        {
            if (rule.Triggers.Any(t => t.Id == trigger))
                run.Queue.AddRange(ActionsOf(rule, eventContext, null, run));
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
        foreach (var rule in _room.Rules)
        {
            if (rule.Triggers.Any(t => t.Id == action.Id))
                run.Queue.AddRange(ActionsOf(rule, eventContext, null, run));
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
        if (Current is not { } run) return false;
        Drive(run, singleStep: true, resuming: true);
        return true;
    }

    /// <summary>Carries on until the event is done or the next breakpoint (debugger).</summary>
    public bool Continue()
    {
        if (Current is not { } run) return false;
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
            Console.WriteLine($"Room {_room.Id}: more than {MaxChainedActions} chained actions, stopped.");
            _room.PendingMessages.Add(new Card_Game_Engine.Engine.Actions.GameMessage(
                "Rules stopped",
                $"The rules ran more than {MaxChainedActions} actions in a row (a rule keeps setting off itself " +
                "or another rule), so they were stopped. Check rules that fire continuously.",
                Card_Game_Engine.Engine.Actions.MessageStyleEnum.Banner, null));
            _room.ReportRuleProblem("The rules", $"more than {MaxChainedActions} actions in a row, stopped");
            run.Queue.Clear();
            return false;
        }

        var next = run.Queue[0];
        run.Queue.RemoveAt(0);
        run.Waiting.Remove(next.Action);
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

        var context = new TriggerContext(_room, before, GameSnapshot.LiveOf(_room));
        foreach (var rule in _room.Rules)
        {
            if (!AreTriggersSatisfied(rule, context)) continue;
            foreach (var triggered in ActionsOf(rule, context, null, run))
            {
                if (run.Waiting.Add(triggered.Action))
                    run.Queue.Add(triggered);
            }
        }

        return true;
    }

    /// <summary>
    /// Runs one action. An action that can't run (a setting missing or out of the board) is skipped and reported to
    /// the host: a broken game must never crash the room.
    /// </summary>
    private void ExecuteAction(QueuedAction queued, string? userId = null)
    {
        var action = queued.Action;
        var handler = EngineRegistry.GetAction(action.Id);
        if (handler == null)
        {
            Console.WriteLine($"Unknown action id {action.Id}; skipped.");
            return;
        }

        try
        {
            handler.Execute(action, new ActionContext(_room, _actionFunctions, userId));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or InvalidCastException
                                      or FormatException or Card_Game_Engine.Engine.Expressions.ExpressionException)
        {
            _room.ReportRuleProblem($"{RuleName(queued.Rule)}: {handler.Definition.Display}", e.Message);
        }
    }

    private string RuleName(Rule? rule) => RuleName(_room, rule);

    /// <summary>How problems name a rule: its path and description, e.g. Rule 15.9 "Count the card".</summary>
    private static string RuleName(Room room, Rule? rule) => rule == null ? "An action" : $"Rule {room.RulePath(rule) ?? "?"}" +
        (string.IsNullOrWhiteSpace(rule.Description) ? "" : $" \"{rule.Description}\"");

    /// <summary>
    /// A rule that fired: its actions, then those of its inner rules that match. Inner rules are branches of the rule
    /// that just fired: they test the state as it is now, so "on change" conditions count as changed (the same as
    /// inner rules of buttons and Game Start). A "finish first" rule (or one inside it) makes one group. The last
    /// action carries how the inner rules were decided, to be checked again after it (<see cref="TrapDetector"/>).
    /// </summary>
    private List<QueuedAction> ActionsOf(Rule rule, TriggerContext context, object? group, RunState run)
    {
        run.Fired.Add(rule);
        _room.Observer?.RuleFired(rule);
        var own = group ?? (rule.FinishFirst ? new object() : null);
        var actions = rule.Actions.Select(a => new QueuedAction(a, own, rule)).ToList();

        var inner = rule.Rules ?? new();
        if (inner.Count == 0) return actions;

        var innerContext = new TriggerContext(context.Room, context.Before, context.After) { IsEventCheck = true };
        var decisions = new List<(Rule, bool)>(inner.Count);
        foreach (var innerRule in inner)
        {
            var ran = AreTriggersSatisfied(innerRule, innerContext);
            decisions.Add((innerRule, ran));
            if (ran) actions.AddRange(ActionsOf(innerRule, innerContext, own, run));
        }

        if (actions.Count > 0)
        {
            var last = actions[^1];
            var batch = new RuleBatch(rule, decisions, context.After.Variables.DeepCopy());
            actions[^1] = last with { Ends = (last.Ends ?? Array.Empty<RuleBatch>()).Append(batch).ToList() };
        }

        return actions;
    }

    /// <summary>A rule's triggers are OR-ed: one matching trigger is enough.</summary>
    internal static bool AreTriggersSatisfied(Rule rule, TriggerContext context)
    {
        // Manual triggers (negative ids) and unknown ids have no handler and never match here.
        return rule.Triggers.Any(trigger =>
        {
            var handler = EngineRegistry.GetTrigger(trigger.Id);
            if (handler == null) return false;
            try
            {
                return handler.IsSatisfied(trigger, context);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or InvalidCastException
                                          or FormatException or Card_Game_Engine.Engine.Expressions.ExpressionException)
            {
                // A condition that can't be worked out counts as false; the host is told once.
                context.Room.ReportRuleProblem($"{RuleName(context.Room, rule)}: {handler.Definition.Display}", e.Message);
                return false;
            }
        });
    }
}

using Card_Game_Engine.Engine;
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

    public void FireTriggerIfFound(int trigger, string? userId = null)
    {
        // Starting the game puts variables back to their starting values before its rules run.
        if (trigger == (int)TriggerEnum.GameStart)
        {
            _room.ResetVariables();
            _room.Started = true;
        }

        // Rule by rule: a rule's own actions, then the actions of its inner rules that match, in order.
        // Inner rules are checked against the state at the moment of the event (before any action runs),
        // and as an event check: "on change" conditions count as changed (nothing has run yet).
        var live = GameSnapshot.LiveOf(_room);
        var eventContext = new TriggerContext(_room, live, live) { IsEventCheck = true };
        var allActions = new List<QueuedAction>();
        foreach (var rule in _room.Rules)
        {
            if (rule.Triggers.Any(t => t.Id == trigger))
                allActions.AddRange(ActionsOf(rule, eventContext, null));
        }

        if (allActions.Any())
        {
            ProcessActions(allActions, userId);
        }
        else
        {
            Console.WriteLine($"No Trigger Found Or Trigger Has No Actions to Process, Trigger: {trigger}");
        }
    }

    /// <summary>Most actions one event may set off (its own and every rule they trigger) before the chain is stopped.</summary>
    public const int MaxChainedActions = 1000;

    /// <summary>Runs actions from outside the rules (a hand move): each one is checked on its own.</summary>
    public void ProcessActions(List<Action> actions, string? userId = null) =>
        ProcessActions(actions.Select(a => new QueuedAction(a, null)).ToList(), userId);

    private void ProcessActions(List<QueuedAction> actions, string? userId)
    {
        var actionQueue = new Queue<QueuedAction>();

        // Actions listed by a rule or button all run, even identical ones (e.g. +1 point for two reasons).
        // Actions fired automatically by state checks are not queued twice while one is waiting
        // (protection against trigger loops).
        var actionSet = new HashSet<Action>();

        foreach (var action in actions)
            actionQueue.Enqueue(action);

        var executed = 0;
        // A "finish first" rule being run: the state before its first action, compared once after its last.
        object? group = null;
        GameSnapshot? groupBefore = null;
        while (actionQueue.Count > 0)
        {
            // A rule whose action keeps its own condition true (e.g. a continuous check that sets a variable)
            // would run forever and freeze the room: stop the chain and tell the players instead.
            if (++executed > MaxChainedActions)
            {
                Console.WriteLine($"Room {_room.Id}: more than {MaxChainedActions} chained actions, stopped.");
                _room.PendingMessages.Add(new Card_Game_Engine.Engine.Actions.GameMessage(
                    "Rules stopped",
                    $"The rules ran more than {MaxChainedActions} actions in a row (a rule keeps setting off itself " +
                    "or another rule), so they were stopped. Check rules that fire continuously.",
                    Card_Game_Engine.Engine.Actions.MessageStyleEnum.Banner, null));
                break;
            }

            var next = actionQueue.Dequeue();
            actionSet.Remove(next.Action);
            if (next.Group == null || next.Group != group)
            {
                group = next.Group;
                groupBefore = null;
            }

            var before = groupBefore ?? GameSnapshot.CopyOf(_room);
            if (group != null) groupBefore = before;

            // Each action is its own animation step on the board.
            _room.MotionStep++;
            ExecuteAction(next, userId);

            // Inside a "finish first" rule, the others wait until its last action has run.
            if (group != null && actionQueue.Count > 0 && actionQueue.Peek().Group == group) continue;
            group = null;
            groupBefore = null;

            var context = new TriggerContext(_room, before, GameSnapshot.LiveOf(_room));
            foreach (var triggered in GetTriggeredActions(_room.Rules, context, null))
            {
                if (actionSet.Add(triggered.Action))
                    actionQueue.Enqueue(triggered);
            }
        }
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

    private static string RuleName(Rule? rule) =>
        rule == null ? "An action" : $"Rule \"{(string.IsNullOrWhiteSpace(rule.Description) ? "(no description)" : rule.Description)}\"";

    /// <summary>
    /// An action waiting to run, the "finish first" rule it belongs to (null: checked on its own) and the rule that
    /// listed it (for problem reports).
    /// </summary>
    private record QueuedAction(Action Action, object? Group, Rule? Rule = null);

    private static List<QueuedAction> GetTriggeredActions(List<Rule> rules, TriggerContext context, object? group)
    {
        var triggeredActions = new List<QueuedAction>();
        foreach (var rule in rules)
        {
            if (AreTriggersSatisfied(rule, context))
                triggeredActions.AddRange(ActionsOf(rule, context, group));
        }

        return triggeredActions;
    }

    /// <summary>
    /// A rule that fired: its actions, then those of its inner rules that match. Inner rules are branches of the rule
    /// that just fired: they test the state as it is now, so "on change" conditions count as changed (the same as
    /// inner rules of buttons and Game Start). A "finish first" rule (or one inside it) makes one group.
    /// </summary>
    private static IEnumerable<QueuedAction> ActionsOf(Rule rule, TriggerContext context, object? group)
    {
        var own = group ?? (rule.FinishFirst ? new object() : null);
        return rule.Actions.Select(a => new QueuedAction(a, own, rule))
            .Concat(GetTriggeredActions(rule.Rules ?? new(),
                new TriggerContext(context.Room, context.Before, context.After) { IsEventCheck = true }, own))
            .ToList();
    }

    /// <summary>A rule's triggers are OR-ed: one matching trigger is enough.</summary>
    private static bool AreTriggersSatisfied(Rule rule, TriggerContext context)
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
                context.Room.ReportRuleProblem($"{RuleName(rule)}: {handler.Definition.Display}", e.Message);
                return false;
            }
        });
    }
}

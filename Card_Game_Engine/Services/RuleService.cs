using Card_Game_Engine.Engine;
using Card_Game_Engine.Functions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Services;

/// <summary>
/// Runs rules: fires event triggers, executes actions through the <see cref="EngineRegistry"/>, and after
/// each action checks which rules' triggers now match (comparing the state before and after the action).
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
            _room.ResetVariables();

        // Rule by rule: a rule's own actions, then the actions of its inner rules that match, in order.
        // Inner rules are checked against the state at the moment of the event (before any action runs),
        // and as an event check: "on change" conditions count as changed (nothing has run yet).
        var live = GameSnapshot.LiveOf(_room);
        var eventContext = new TriggerContext(_room, live, live) { IsEventCheck = true };
        var allActions = new List<Action>();
        foreach (var rule in _room.Rules)
        {
            if (rule.Triggers.Any(t => t.Id == trigger))
            {
                allActions.AddRange(rule.Actions);
                allActions.AddRange(GetTriggeredActions(rule.Rules, eventContext));
            }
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

    public void ProcessActions(List<Action> actions, string? userId = null)
    {
        var actionQueue = new Queue<Action>();

        // Actions listed by a rule or button all run, even identical ones (e.g. +1 point for two reasons).
        // Actions fired automatically by state checks are not queued twice while one is waiting
        // (protection against trigger loops).
        var actionSet = new HashSet<Action>();

        foreach (var action in actions)
            actionQueue.Enqueue(action);

        var executed = 0;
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

            var before = GameSnapshot.CopyOf(_room);

            var actionToExecute = actionQueue.Dequeue();
            actionSet.Remove(actionToExecute);

            // Each action is its own animation step on the board.
            _room.MotionStep++;
            ExecuteAction(actionToExecute, userId);

            var context = new TriggerContext(_room, before, GameSnapshot.LiveOf(_room));
            foreach (var triggeredAction in GetTriggeredActions(_room.Rules, context))
            {
                if (actionSet.Add(triggeredAction))
                    actionQueue.Enqueue(triggeredAction);
            }
        }
    }

    private void ExecuteAction(Action action, string? userId = null)
    {
        var handler = EngineRegistry.GetAction(action.Id);
        if (handler == null)
        {
            Console.WriteLine($"Unknown action id {action.Id}; skipped.");
            return;
        }

        handler.Execute(action, new ActionContext(_room, _actionFunctions, userId));
    }

    private static List<Action> GetTriggeredActions(List<Rule> rules, TriggerContext context)
    {
        var triggeredActions = new List<Action>();

        foreach (var rule in rules)
        {
            if (AreTriggersSatisfied(rule.Triggers, context))
            {
                triggeredActions.AddRange(rule.Actions);
                // Inner rules are branches of the rule that just fired: they test the state as it is now, so
                // "on change" conditions count as changed (the same as inner rules of buttons and Game Start).
                triggeredActions.AddRange(GetTriggeredActions(rule.Rules,
                    new TriggerContext(context.Room, context.Before, context.After) { IsEventCheck = true }));
            }
        }

        return triggeredActions;
    }

    /// <summary>A rule's triggers are OR-ed: one matching trigger is enough.</summary>
    private static bool AreTriggersSatisfied(List<Trigger> triggers, TriggerContext context)
    {
        // Manual triggers (negative ids) and unknown ids have no handler and never match here.
        return triggers.Any(trigger => EngineRegistry.GetTrigger(trigger.Id)?.IsSatisfied(trigger, context) == true);
    }
}

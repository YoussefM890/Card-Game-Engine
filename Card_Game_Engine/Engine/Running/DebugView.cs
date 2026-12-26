using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Engine.Running;

/// <summary>An action waiting to run, as the debugger shows it.</summary>
public record DebugAction(string? RulePath, string? RuleDescription, string Text, string? RuleNumber = null, string? RuleRow = null);

public record DebugLogLine(int Step, LogKindEnum Kind, string Text, string? RulePath, string? RuleNumber = null);

/// <summary>A variable value (every owner, hidden ones too: the debugger is the host's).</summary>
public record DebugVariable(int Id, string Name, string Value);

/// <summary>
/// A trigger as it stands now: whether it holds (null: an event such as Game Start or a button, never checked by
/// state), and the values its formula reads, e.g. "game.Cards_Played = 3; cards(82) = 1".
/// </summary>
public record DebugTrigger(string Text, bool? Holds, string? Values);

/// <summary>
/// v0.53: an item of a rule's list as the debugger draws it: a "for each row" block (one per row, as it runs: its
/// head says which row, its where and items have the row put in) or a step's sentence.
/// </summary>
public record DebugItem(string Kind, string? Text, string? Where = null, List<DebugItem>? Items = null);

/// <summary>A rule; <see cref="Items"/> (v0.53) only when its list holds a block, else the rule's steps aren't sent.</summary>
/// <remarks>
/// <c>Path</c> tells a rule from the others (breakpoints); <c>Number</c> is the builder's number, the same for every
/// row's copy of a rule, and <c>Description</c> says which row (v0.54, <see cref="Room.RuleTitle"/>).
/// </remarks>
public record DebugRule(string Path, string? Description, int Depth, List<DebugTrigger> Triggers, List<DebugItem>? Items = null,
    string? Number = null);

/// <summary>Everything the host's debugger panel shows, sent after every change while the debugger is on.</summary>
public record DebugView(
    DebugModeEnum Mode,
    bool Paused,
    string? PauseReason,
    string? Event,
    List<DebugAction> Queue,
    List<DebugLogLine> Log,
    List<DebugVariable> Variables,
    List<DebugRule> Rules,
    int History,
    List<string> RuleBreakpoints,
    List<int> WatchedVariables)
{
    private const int LogLines = 200;

    public static DebugView Build(Room room)
    {
        var debugger = room.Debugger ?? new DebugSession { Mode = DebugModeEnum.Off };
        var run = room.RuleService.Current;
        return new DebugView(
            debugger.Mode,
            run != null,
            run != null ? debugger.PauseReason : null,
            run?.EventText,
            run?.Queue.Select(q => new DebugAction(
                q.Rule == null ? null : room.RulePath(q.Rule), q.Rule == null ? null : room.RuleTitle(q.Rule),
                Sentences.Describe(q.Action, room), q.Rule == null ? null : room.RuleNumber(q.Rule),
                q.Rule == null ? null : room.RuleRow(q.Rule))).ToList()
            ?? new(),
            room.Log.Last(LogLines).Select(e => new DebugLogLine(e.Step, e.Kind, e.Text(room),
                e.Rule == null ? null : room.RulePath(e.Rule), e.Rule == null ? null : room.RuleNumber(e.Rule))).ToList(),
            VariablesOf(room),
            RulesOf(room),
            debugger.HistoryCount,
            debugger.RuleBreakpoints.OrderBy(p => p).ToList(),
            debugger.WatchedVariables.ToList());
    }

    private static List<DebugVariable> VariablesOf(Room room)
    {
        var result = new List<DebugVariable>();
        foreach (var def in room.Variables.Where(v => v.Scope != VariableScopeEnum.Card))
        foreach (var owner in VariableStore.OwnersOf(def, room.Players, room.Teams))
        {
            var value = room.VariableValues.Get(def.Id, owner) ?? "";
            result.Add(new DebugVariable(def.Id, def.Name + Simulation.Simulator.OwnerSuffix(room, def, owner),
                VariableValues.Display(def, value, room.Players)));
        }

        return result;
    }

    /// <summary>Every rule, and whether each of its triggers holds right now (with the values it reads).</summary>
    private static List<DebugRule> RulesOf(Room room)
    {
        var live = GameSnapshot.LiveOf(room);
        var now = new TriggerContext(room, live, live) { IsEventCheck = true };
        return room.AllRules().Select(r => new DebugRule(
            r.Path,
            room.RuleTitle(r.Rule),
            r.Path.Count(c => c == '.'),
            r.Rule.Triggers.Select(t => Trigger(room, t, now)).ToList(),
            r.Rule.Actions.Any(a => a.IsBlock) ? ItemsOf(room, r.Rule.Actions) : null,
            room.RuleNumber(r.Rule))).ToList();
    }

    /// <summary>v0.53: a list's blocks and steps; an inner rule is a line naming it (it is listed as a rule of its own).</summary>
    private static List<DebugItem> ItemsOf(Room room, List<Models.Global.Classes.Action> list) =>
        list.Select(item =>
            item.IsBlock ? new DebugItem("block", item.RowShown ?? (item.AtOnce == true && item.Each == null ? "At the same time" : null), item.Where, ItemsOf(room, item.Actions!))
            : item.Rule != null ? new DebugItem("step", $"Inner rule: {room.RuleTitle(item.Rule) ?? "(no name)"}")
            : new DebugItem("step", Sentences.Describe(item, room))).ToList();

    private static DebugTrigger Trigger(Room room, Trigger trigger, TriggerContext now)
    {
        var text = Sentences.Describe(trigger, room);
        if (trigger.Id < 0 || EngineRegistry.GetTrigger(trigger.Id) is not { } handler
                           || handler.Definition is TriggerDefinition { Kind: TriggerKindEnum.Event })
            return new DebugTrigger(text, null, null);

        // Inner rules are worked out here outside their moment (e.g. a card that isn't there yet), so a failing
        // formula is shown on the trigger, not reported to the host as a game problem.
        var holds = false;
        string? error = null;
        var problems = room.Quietly(() =>
        {
            try
            {
                holds = handler.IsSatisfied(trigger, now);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or FormatException
                                          or ExpressionException)
            {
                error = e.Message;
            }
        });
        error ??= problems.FirstOrDefault();
        // v0.51: a condition reading what started its rule (moved, changed) has a value only while that rule runs
        if (error != null && GivenWordIn(trigger) is { } word)
            return new DebugTrigger(text, false, $"worked out only while its rule runs (it reads {word})");
        if (error != null) return new DebugTrigger(text, false, "doesn't work now: " + error);

        var formula = trigger.Parameters.Where(p => Expression.LooksLikeFormula(p.Value)).Select(p => p.Value)
            .FirstOrDefault();
        return new DebugTrigger(text, holds, formula == null ? null : Explain(room, formula));
    }

    /// <summary>The word a trigger's formulas read that only its rule's start gives (moved, changed), or null.</summary>
    private static string? GivenWordIn(Trigger trigger) =>
        FormulaWords.In(WordGroup.Rule).Where(w => w.Where.StartsWith("a rule started by")).Select(w => w.Word).FirstOrDefault(word => trigger.Parameters.Any(p =>
            Regex.IsMatch(p.Value ?? "", $@"(?<![\p{{L}}\p{{N}}_.]){Regex.Escape(word)}\b", RegexOptions.IgnoreCase)));

    /// <summary>A name with what it belongs to (game.Round, me.Score, cell(7).top.Rank), or a simple function call.</summary>
    private static readonly Regex References = new(
        @"\b[\p{L}_][\p{L}\p{N}_]*(?:\([^()]*\))?(?:\s*\.\s*[\p{L}_][\p{L}\p{N}_]*(?:\([^()]*\))?)+|\b[A-Za-z_]\w*\([^()]*\)");

    /// <summary>The values a formula reads: each name with what it belongs to and simple function call, worked out on its own.</summary>
    public static string? Explain(Room room, string formula)
    {
        var context = new ExpressionContext(room, GameSnapshot.LiveOf(room));
        var parts = new List<string>();
        foreach (var reference in References.Matches(formula).Select(m => m.Value).Distinct().Take(12))
        {
            try
            {
                parts.Add($"{reference} = {Expression.Evaluate(reference, context)}");
            }
            catch (ExpressionException)
            {
                // A reference that only makes sense in its place (e.g. this.Points of the card being worked out).
            }
        }

        return parts.Count == 0 ? null : string.Join("; ", parts);
    }
}

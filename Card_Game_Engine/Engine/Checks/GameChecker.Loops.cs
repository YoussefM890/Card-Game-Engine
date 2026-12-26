using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.52 (n-loop-warning): rules that can keep starting each other with nobody playing. An arrow goes from rule A to
/// rule B when A's steps (in inner rules and blocks too) change a variable B's trigger watches (card variables too).
/// Each cycle (a rule on itself too) is named once, with why.
/// - Values: no arrow when A only sets fixed values B's condition can't accept (A sets Phase to Draw, B waits for
///   Phase = Strike or for Phase &lt;&gt; Draw).
/// - "Becomes true": a Condition trigger fires when its condition turns true, so a rule can start itself again only
///   by changing what it watches twice (false, then true again); one change can't.
/// - Waiting for a player: when a condition along the way (B's other "and" parts, or the inner rule or block a change
///   sits in) reads only things no rule of the cycle changes, the chain waits for something else (a player's move)
///   and is not a loop.
/// - A cycle with no condition left along the way can't end: a Warning. One that ends when a condition along it turns
///   false (the dealer draws while under 17) usually does: a Tip naming that condition.
/// The copies of a "for each row" rule are one rule, with its number in the file.
/// </summary>
public static partial class GameChecker
{
    private const string CardsMoved = "#cards";

    /// <summary>A condition along the way: its words, what it reads, and the fixed values it judges one variable by (if it does).</summary>
    private sealed record Guard(string Text, HashSet<string> Reads, (string Name, HashSet<string>? Allowed, HashSet<string> Excluded)? Judges = null)
    {
        public bool Accepts(string value) => Judges is not { } j || ((j.Allowed == null || j.Allowed.Contains(value)) && !j.Excluded.Contains(value));
    }

    /// <summary>One step that changes something: what, to which fixed value (null: any), under which conditions.</summary>
    private sealed record Change(string Name, string? Value, List<Guard> Guards, bool OwnRow);

    private sealed class Watch
    {
        /// <summary>Starts on every change that meets it (a Variable trigger, a card count), not only when it turns true.</summary>
        public bool EveryChange;
        public bool Continuous;
        public bool OwnRow;
        public readonly HashSet<string> Names = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Per name: the values it must be (Allowed, null: any) and must not be (Excluded).</summary>
        public readonly Dictionary<string, (HashSet<string>? Allowed, HashSet<string> Excluded)> Values = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>The "and" parts of its condition, each with the name it judges by value (null: none, an extra condition).</summary>
        public readonly List<(string? Judges, Guard Guard)> Parts = new();
    }

    private sealed class LoopRule
    {
        public int Index;
        public string Name = "";
        public string Number = "";
        public string? Table;
        public int Copies;
        public readonly List<Change> Changes = new();
        public readonly List<Watch> Watches = new();
    }

    private sealed record Arrow(LoopRule From, LoopRule To, string Name, List<List<Guard>> Ways);

    private static void CheckRuleLoops(Context c, List<GameCheck> checks)
    {
        var variables = c.Game.Variables ?? new();
        var nodes = new List<LoopRule>();
        string? family = null;
        var index = -1;
        foreach (var rule in c.Game.Rules ?? new())
        {
            if (rule.Family != null && rule.Family == family)
            {
                nodes[^1].Copies++;
                continue; // the copies change and watch the same, row by row
            }

            family = rule.Family;
            index++;
            var node = new LoopRule
            {
                Index = index, Number = (index + 1).ToString(), Copies = 1,
                Name = string.IsNullOrWhiteSpace(rule.Description) ? $"Rule {index + 1}" : $"Rule {index + 1} ({rule.Description.Trim()})",
                Table = c.File.Rules?.ElementAtOrDefault(index)?.Each?.Trim(),
            };
            nodes.Add(node);
            Changes(c, rule.Actions, new List<Guard>(), node.Changes, variables);
            foreach (var trigger in rule.Triggers ?? new())
                if (WatchOf(c, trigger, variables) is { } watch) node.Watches.Add(watch);
        }

        var arrows = new List<Arrow>();
        foreach (var from in nodes)
        foreach (var to in nodes)
            if (ArrowOf(from, to) is { } arrow) arrows.Add(arrow);

        // Drop the ways that wait for something the rules around them never change, until nothing more drops
        for (var dropped = true; dropped;)
        {
            dropped = false;
            foreach (var group in Groups(nodes, arrows))
            {
                var changes = group.SelectMany(n => n.Changes).ToList();
                var made = changes.Select(ch => ch.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                // A way waits when a condition on it reads nothing the group changes, or judges a variable the group
                // only ever sets to values it doesn't accept (the chain resets Trick to 1, the rule waits for Trick = 14)
                bool Waits(Guard g) =>
                    (g.Reads.Count > 0 && !g.Reads.Overlaps(made)) ||
                    (g.Judges is { } j && changes.Where(ch => string.Equals(ch.Name, j.Name, StringComparison.OrdinalIgnoreCase)).ToList() is { Count: > 0 } set &&
                     set.All(ch => ch.Value != null && !g.Accepts(ch.Value)));
                foreach (var arrow in arrows.Where(a => group.Contains(a.From) && group.Contains(a.To)).ToList())
                {
                    arrow.Ways.RemoveAll(way => way.Any(Waits));
                    if (arrow.Ways.Count > 0) continue;
                    arrows.Remove(arrow);
                    dropped = true;
                }
            }
        }

        foreach (var cycle in Cycles(nodes, arrows))
        {
            var steps = cycle.Select((n, i) => arrows.First(a => a.From == n && a.To == cycle[(i + 1) % cycle.Count])).ToList();
            var ends = steps.Any(a => a.Ways.All(w => w.Count > 0)); // some arrow happens only under a condition
            var first = cycle[0];
            string message;
            if (cycle.Count == 1)
                message = first.Table != null && first.Copies > 1
                    ? $"{first.Name} can keep starting itself: it changes {steps[0].Name} for each row of {first.Table}, and its own trigger watches {steps[0].Name}."
                    : $"{first.Name} can keep starting itself: it changes {steps[0].Name}, which its own trigger watches.";
            else
            {
                var chain = string.Join(" → ", cycle.Append(first).Select(n => n.Number));
                var reasons = steps.Select(a => $"rule {a.From.Number} changes {a.Name} (watched by rule {a.To.Number})");
                message = $"Rules {chain} can keep starting each other: {string.Join(", ", reasons)}.";
            }

            if (ends)
            {
                var conditions = steps.Where(a => a.Ways.All(w => w.Count > 0)).SelectMany(a => a.Ways.SelectMany(w => w))
                    .Select(g => g.Text.Length > 70 ? g.Text[..67].TrimEnd() + "..." : g.Text).Distinct().Take(2).Select(t => $"\"{t}\"");
                message += $" It goes round while {string.Join(" or ", conditions)} holds: fine when that always ends " +
                           $"(the game stops a chain after {Services.RuleService.MaxChainedActions} steps).";
                checks.Add(new(CheckSeverityEnum.Tip, message, $"/rules/{first.Index}"));
            }
            else
            {
                // v0.53: nothing along the way can stop it, so the engine itself tries it: a loop it really runs into is
                // certain (an Error); a chain that ends at every value tried is no loop (no message)
                var trial = Trial(c, first, steps[^1].Name, cycle.Select(n => n.Number).ToList());
                if (trial is { Loops: false }) continue;
                var fix = cycle.Count == 1
                    ? " Make its trigger wait for a value its change can't give, or put the change in an inner rule with a condition."
                    : " Give one of them a condition the other's change can't meet.";
                if (trial is { Loops: true, Value: var value })
                {
                    var start = value == null ? "As soon as the game starts" : $"As soon as {steps[^1].Name} is {value}";
                    var who = cycle.Count == 1 ? $"{first.Name} starts itself" : $"rules {string.Join(" → ", cycle.Append(first).Select(n => n.Number))} start each other";
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{start}, {who} forever (the engine tried it and stopped it after {Services.RuleService.MaxChainedActions} steps).{fix}",
                        $"/rules/{first.Index}"));
                    continue;
                }

                message += " Nothing along the way stops it: " + char.ToLowerInvariant(fix[1]) + fix[2..];
                checks.Add(new(CheckSeverityEnum.Warning, message, $"/rules/{first.Index}") { Markable = true });
            }
        }
    }

    /// <summary>What the engine's own trial of a loop found: Loops (at Value, null: the start), or ended at every value tried.</summary>
    private sealed record TrialResult(bool Loops, string? Value);

    private sealed class TrialWatch : Running.IGameObserver
    {
        public int Fired;
        /// <summary>The chain stop's words ("... Rule 5 \"row 1\" keeps starting itself"), null: no stop.</summary>
        public string? Stopped;
        public void RuleFired(Rule rule) => Fired++;
        public void Problem(string text)
        {
            if (text.Contains("actions in a row")) Stopped ??= text;
        }
    }

    /// <summary>
    /// v0.53: room loads the loop trials of one check may still make (each loads the game and runs its start), so a
    /// game with many such loops still checks quickly: past it, the checker's guess stands.
    /// </summary>
    private const int TrialBudget = 24;

    private sealed class TrialCount
    {
        public int Left = TrialBudget;
        public readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
    }

    /// <summary>
    /// v0.53 (PO: "if it is for sure that it creates a loop it has to be an error"): the game starts in a room of its
    /// own, then the variable that starts <paramref name="rule"/> is set to each value its trigger waits for (every
    /// choice, yes and no when it compares with a formula). The engine's chain stop says whether it loops. Null: the
    /// engine couldn't try it (a number, a game that won't load, a value that changes nothing): the checker's guess stands.
    /// </summary>
    private static TrialResult? Trial(Context c, LoopRule rule, string name, List<string> cycle)
    {
        // The stop counts only when it names a rule of this cycle: another loop (at the start, or one this change sets
        // off elsewhere) says nothing about this one
        bool Ours(string text) => cycle.Any(n => Regex.IsMatch(text, $@"\bRule {Regex.Escape(n)}(?![\d.])"));
        if ((c.Game.Variables ?? new()).FirstOrDefault(v => string.Equals(v.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)) is not { } variable)
            return null;
        var allowed = rule.Watches.Where(w => w.Names.Contains(name)).Select(w => w.Values.TryGetValue(name, out var v) ? v : default)
            .FirstOrDefault();
        var all = variable.Type switch
        {
            VariableTypeEnum.Enum => variable.Options.Select(o => o.Name).ToList(),
            VariableTypeEnum.Boolean => new List<string> { "true", "false" },
            _ => null,
        };
        if (all == null) return null;
        var values = all.Where(o => (allowed.Allowed == null || allowed.Allowed.Contains(Fixed(variable, o) ?? "")) &&
                                    (allowed.Excluded == null || !allowed.Excluded.Contains(Fixed(variable, o) ?? ""))).Take(12).ToList();
        var tried = 0;
        var count = c.Trials ??= new TrialCount();
        foreach (var value in values)
        {
            if (count.Left-- <= 0 || count.Clock.ElapsedMilliseconds > 1500) return null;
            try
            {
                var watch = new TrialWatch();
                var room = new Room("loop-trial") { Log = new Running.GameLog(50), Observer = watch, AllowUndo = false };
                room.LoadGame(c.File);
                room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
                if (watch.Stopped != null) return Ours(watch.Stopped) ? new TrialResult(true, null) : null;
                if (room.Ended || room.RuleService.IsPaused) continue; // waits for a player or is over: says nothing
                watch.Fired = 0;
                room.RuleService.ProcessActions(new List<Action>
                {
                    new() { Id = (int)ActionEnum.SetVariable, Parameters = new() { new() { Id = 12, Value = variable.Id.ToString() }, new() { Id = 9, Value = value } } },
                });
                if (watch.Stopped != null) return Ours(watch.Stopped) ? new TrialResult(true, value) : null;
                if (watch.Fired > 0 && !room.RuleService.IsPaused) tried++; // it ran and ended by itself
            }
            catch (Exception)
            {
                return null;
            }
        }

        return tried > 0 && tried == values.Count ? new TrialResult(false, null) : null;
    }

    /// <summary>What the steps of a list change, with the conditions they sit under (inner rules, block where).</summary>
    private static void Changes(Context c, List<Action>? items, List<Guard> guards, List<Change> into, List<VariableDefinition> variables)
    {
        List<Guard>? above = null;
        foreach (var item in items ?? new())
        {
            if (item.Rule is { } inner)
            {
                var own = (inner.Triggers ?? new()).Select(t => GuardOf(c, t, variables)).OfType<Guard>().ToList();
                if (inner.Otherwise && above != null) own.AddRange(above); // it runs when the one above didn't: same reads
                above = own;
                Changes(c, inner.Actions, guards.Concat(own).ToList(), into, variables);
                continue;
            }

            above = null;
            if (item.IsBlock)
            {
                var where = string.IsNullOrWhiteSpace(item.Where) ? guards : guards.Append(new Guard(item.Where.Trim(), Reads(c, item.Where))).ToList();
                Changes(c, item.Actions, where, into, variables);
                continue;
            }

            if (item.Id is (int)ActionEnum.MoveCard or (int)ActionEnum.ShuffleDeck or (int)ActionEnum.SwapCards)
                into.Add(new Change(CardsMoved, null, guards, false));
            var ownRow = (item.Parameters ?? new()).Any(p => p.Id != 9 && Regex.IsMatch(p.Value ?? "", @"\brow\s*\."));
            // (v0.53: a formula in the Variable box changes any variable its column can hold)
            foreach (var id in VariablesIn(EngineRegistry.GetAction(item.Id)?.Definition, item.Parameters, c))
            {
                if (variables.FirstOrDefault(v => v.Id == id) is not { } variable) continue;
                var value = item.Id == (int)ActionEnum.SetVariable ? item.Parameters.FirstOrDefault(p => p.Id == 9)?.Value : null;
                into.Add(new Change(variable.Name.Trim(), value == null ? null : Fixed(variable, value), guards, ownRow));
            }
        }
    }

    private static Guard? GuardOf(Context c, Trigger trigger, List<VariableDefinition> variables)
    {
        if (trigger.Id < 0 || EngineRegistry.GetTrigger(trigger.Id)?.Definition is not { } definition) return null;
        if (trigger.Id == (int)TriggerEnum.Variable)
        {
            var names = VariablesIn(definition, trigger.Parameters).Select(id => variables.FirstOrDefault(v => v.Id == id)?.Name.Trim())
                .OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
            return names.Count == 0 ? null : new Guard(string.Join(", ", names), names);
        }

        if (trigger.Id == (int)TriggerEnum.DeckCardCount) return new Guard("the card count", new() { CardsMoved });
        var condition = ConditionOf(trigger, definition);
        return string.IsNullOrWhiteSpace(condition) ? null : new Guard(condition.Trim(), Reads(c, condition));
    }

    private static string? ConditionOf(Trigger trigger, TriggerDefinition definition) =>
        trigger.Parameters?.FirstOrDefault(p => definition.Parameters.Any(d => d.Id == p.Id && d.Key is "condition" or "formula"))?.Value;

    private static Watch? WatchOf(Context c, Trigger trigger, List<VariableDefinition> variables)
    {
        if (trigger.Id < 0 || EngineRegistry.GetTrigger(trigger.Id)?.Definition is not { } definition) return null;
        var behavior = definition.Parameters.FirstOrDefault(p => p.Key == "triggerBehavior");
        var watch = new Watch
        {
            Continuous = behavior != null && (trigger.Parameters?.FirstOrDefault(p => p.Id == behavior.Id)?.Value ?? behavior.Default) == "1",
        };

        if (trigger.Id == (int)TriggerEnum.Variable)
        {
            // "Triggers when the value changes and then meets the condition": every change that meets it starts it
            watch.EveryChange = true;
            watch.OwnRow = (trigger.Parameters ?? new()).Any(p => Regex.IsMatch(p.Value ?? "", @"\brow\s*\."));
            string? Compared(string key) => definition.Parameters.FirstOrDefault(d => d.Key == key) is { } d
                ? trigger.Parameters?.FirstOrDefault(p => p.Id == d.Id)?.Value : null;
            foreach (var id in VariablesIn(definition, trigger.Parameters))
            {
                if (variables.FirstOrDefault(v => v.Id == id) is not { } variable) continue;
                var name = variable.Name.Trim();
                watch.Names.Add(name);
                var equal = Compared("equalTo");
                var notEqual = Compared("notEqualTo");
                var allowed = string.IsNullOrWhiteSpace(equal) || Fixed(variable, equal) is not { } e ? null : new HashSet<string> { e };
                var excluded = string.IsNullOrWhiteSpace(notEqual) || Fixed(variable, notEqual) is not { } n ? new HashSet<string>() : new HashSet<string> { n };
                watch.Values[name] = (allowed, excluded);
            }

            return watch.Names.Count == 0 ? null : watch;
        }

        var condition = ConditionOf(trigger, definition);
        if (string.IsNullOrWhiteSpace(condition)) return null;
        watch.Names.UnionWith(Reads(c, condition));
        if (watch.Names.Count == 0) return null;
        // Its own row: every place it reads a watched variable goes through row (row.Team.Bags)
        var places = Regex.Matches(condition, @"\.\s*([\p{L}_][\p{L}\p{N}_]*)\b").Where(m => watch.Names.Contains(m.Groups[1].Value)).ToList();
        watch.OwnRow = places.Count > 0 && places.All(m => Regex.IsMatch(condition[..m.Index], @"\brow(?:\s*\.\s*[\p{L}_][\p{L}\p{N}_]*)*\s*$"));
        foreach (var part in Split(condition, "and"))
        {
            var judged = Judged(part, variables);
            if (judged is { } j)
            {
                var had = watch.Values.TryGetValue(j.Name, out var v) ? v : (null, new HashSet<string>());
                var allowed = j.Allowed == null ? had.Allowed : had.Allowed == null ? j.Allowed : had.Allowed.Intersect(j.Allowed).ToHashSet();
                had.Excluded.UnionWith(j.Excluded);
                watch.Values[j.Name] = (allowed, had.Excluded);
            }

            watch.Parts.Add((judged?.Name, new Guard(part.Trim(), Reads(c, part), judged)));
        }

        return watch;
    }

    /// <summary>A part that only judges one variable by fixed values: "game.Phase = A or game.Phase = B", "game.Phase &lt;&gt; Over".</summary>
    private static (string Name, HashSet<string>? Allowed, HashSet<string> Excluded)? Judged(string part, List<VariableDefinition> variables)
    {
        string? name = null;
        var allowed = new HashSet<string>();
        var excluded = new HashSet<string>();
        var alternatives = Split(part, "or");
        foreach (var alternative in alternatives)
        {
            var m = Regex.Match(alternative.Trim(), @"^(?:[\p{L}\p{N}_""' ]+?\s*\.\s*)*(?<name>[\p{L}_][\p{L}\p{N}_]*)\s*(?<op><>|=)\s*(?<value>.+)$");
            if (!m.Success) return null;
            var variable = variables.FirstOrDefault(v => string.Equals(v.Name.Trim(), m.Groups["name"].Value, StringComparison.OrdinalIgnoreCase));
            if (variable == null || (name != null && !string.Equals(name, variable.Name.Trim(), StringComparison.OrdinalIgnoreCase))) return null;
            name = variable.Name.Trim();
            if (Fixed(variable, m.Groups["value"].Value) is not { } value) return null;
            if (m.Groups["op"].Value == "=") allowed.Add(value);
            else if (alternatives.Count == 1) excluded.Add(value);
            else return null; // "X <> A or ..." says too little
        }

        return name == null ? null : (name, allowed.Count > 0 ? allowed : null, excluded);
    }

    /// <summary>The arrow from one rule to another (or itself), with the conditions on each way it can happen.</summary>
    private static Arrow? ArrowOf(LoopRule from, LoopRule to)
    {
        Arrow? best = null;
        foreach (var watch in to.Watches)
        {
            if (from == to && watch.Continuous) continue; // the Continuous check speaks of a rule on itself
            var ways = new List<List<Guard>>();
            string? why = null;
            var count = 0;
            // Moving cards starts no rule here: what they change is too broad to follow (a reshuffle empties and fills piles);
            // the cards still count as changed for the conditions along a cycle
            foreach (var change in from.Changes.Where(ch => ch.Name != CardsMoved && watch.Names.Contains(ch.Name)))
            {
                // A copy of a "for each row" rule changing its own row doesn't start the other rows' copies
                count += from == to && from.Copies > 1 && !(change.OwnRow && watch.OwnRow) ? from.Copies : 1;
                if (watch.Values.TryGetValue(change.Name, out var values) && change.Value != null &&
                    ((values.Allowed != null && !values.Allowed.Contains(change.Value)) || values.Excluded.Contains(change.Value)))
                    continue; // never a value it waits for (it may still make it false, counted above)
                why ??= change.Name;
                // A condition that reads nothing (1 = 1) is no condition
                ways.Add(change.Guards.Concat(watch.Parts.Where(p => !string.Equals(p.Judges, change.Name, StringComparison.OrdinalIgnoreCase))
                    .Select(p => p.Guard)).Where(g => g.Reads.Count > 0 || g.Judges != null).ToList());
            }

            // A condition that must turn true again needs two changes: one makes it false, the next true
            if (ways.Count == 0 || (from == to && !watch.EveryChange && count < 2)) continue;
            if (best == null) best = new Arrow(from, to, why!, ways);
            else best.Ways.AddRange(ways);
        }

        return best;
    }

    /// <summary>The groups of rules that can reach each other (strongly connected): the only places a cycle can be.</summary>
    private static List<HashSet<LoopRule>> Groups(List<LoopRule> nodes, List<Arrow> arrows)
    {
        var reach = nodes.ToDictionary(n => n, n =>
        {
            var seen = new HashSet<LoopRule>();
            var todo = new Stack<LoopRule>(arrows.Where(a => a.From == n).Select(a => a.To));
            while (todo.Count > 0)
            {
                var at = todo.Pop();
                if (!seen.Add(at)) continue;
                foreach (var a in arrows.Where(a => a.From == at)) todo.Push(a.To);
            }

            return seen;
        });
        var groups = new List<HashSet<LoopRule>>();
        foreach (var n in nodes.Where(n => reach[n].Contains(n)))
            if (!groups.Any(g => g.Contains(n)))
                groups.Add(nodes.Where(m => reach[n].Contains(m) && reach[m].Contains(n)).ToHashSet());
        return groups;
    }

    /// <summary>Each cycle once: from the smallest rule of a group, the shortest way back to it.</summary>
    private static List<List<LoopRule>> Cycles(List<LoopRule> nodes, List<Arrow> arrows)
    {
        var found = new List<List<LoopRule>>();
        var covered = new HashSet<LoopRule>();
        foreach (var start in nodes)
        {
            if (covered.Contains(start)) continue;
            var back = new Dictionary<LoopRule, LoopRule?> { [start] = null };
            var queue = new Queue<LoopRule>();
            queue.Enqueue(start);
            List<LoopRule>? cycle = null;
            while (queue.Count > 0 && cycle == null)
            {
                var at = queue.Dequeue();
                foreach (var to in arrows.Where(a => a.From == at).Select(a => a.To))
                {
                    if (to == start)
                    {
                        cycle = new List<LoopRule>();
                        for (var n = at; n != null; n = back[n]) cycle.Insert(0, n);
                        break;
                    }

                    if (covered.Contains(to) || back.ContainsKey(to) || to.Index < start.Index) continue;
                    back[to] = at;
                    queue.Enqueue(to);
                }
            }

            if (cycle == null) continue;
            found.Add(cycle);
            foreach (var n in cycle) covered.Add(n);
        }

        return found;
    }

    /// <summary>The variables a formula reads (through the game's functions too), and the cards if it counts or looks at them.</summary>
    private static HashSet<string> Reads(Context c, string? text)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text)) return result;
        var read = Expression.NamesRead(text, c.FormulaNames);
        var all = text;
        var functions = c.Game.Functions ?? new();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var todo = new Queue<string>(new[] { text });
        while (todo.Count > 0)
        {
            var at = todo.Dequeue();
            foreach (var function in functions.Where(f => !string.IsNullOrWhiteSpace(f.Name) &&
                                                          Regex.IsMatch(at, $@"\b{Regex.Escape(f.Name.Trim())}\s*\(") && seen.Add(f.Name.Trim())))
            {
                read.UnionWith(Expression.NamesRead(function.Formula, c.FormulaNames));
                all += " " + function.Formula;
                todo.Enqueue(function.Formula);
            }
        }

        foreach (var variable in c.Game.Variables ?? new())
            if (read.Contains(variable.Name.Trim())) result.Add(variable.Name.Trim());
        if (Regex.IsMatch(all, @"\b(cards|rank|suit|total|adds|find)\s*\(|\.\s*(top|cards|count)\b", RegexOptions.IgnoreCase) ||
            c.CardVariables.Any(read.Contains))
            result.Add(CardsMoved);
        return result;
    }

    /// <summary>A formula's parts joined by a word (and, or) outside brackets and quotes, outer brackets taken off.</summary>
    internal static List<string> Split(string text, string word)
    {
        text = text.Trim();
        while (text.StartsWith('(') && Closing(text, 0) == text.Length - 1) text = text[1..^1].Trim();
        var parts = new List<string>();
        var depth = 0;
        var quote = '\0';
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quote != '\0') { if (ch == quote) quote = '\0'; continue; }
            if (ch is '"' or '\'') quote = ch;
            else if (ch is '(' or '[') depth++;
            else if (ch is ')' or ']') depth--;
            else if (depth == 0 && i + word.Length <= text.Length &&
                     string.Compare(text, i, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0 &&
                     (i == 0 || !char.IsLetterOrDigit(text[i - 1])) &&
                     (i + word.Length == text.Length || !char.IsLetterOrDigit(text[i + word.Length])))
            {
                parts.Add(text[start..i]);
                start = i + word.Length;
                i = start - 1;
            }
        }

        parts.Add(text[start..]);
        return parts.Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
    }

    private static int Closing(string text, int open)
    {
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            if (text[i] == '(') depth++;
            else if (text[i] == ')' && --depth == 0) return i;
        }

        return -1;
    }

    /// <summary>A fixed value as one spelling (a choice by its name, case, quotes and spaces aside); null for a formula.</summary>
    private static string? Fixed(VariableDefinition variable, string value)
    {
        var text = value.Trim();
        if (text.Length >= 2 && text[0] is '"' or '\'' && text[^1] == text[0]) text = text[1..^1];
        else if (Expression.LooksLikeFormula(text) || text.Contains('{')) return null;
        if (variable.Options is { Count: > 0 } options && int.TryParse(text, out var id) && options.FirstOrDefault(o => o.Id == id) is { } option)
            text = option.Name;
        return Regex.Replace(text, @"[\s_]+", " ").Trim().ToLowerInvariant();
    }
}

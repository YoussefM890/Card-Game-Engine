using System.Globalization;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Timers;
using Card_Game_Engine.Engine.Triggers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>v0.60: timers, the steps and questions that use them, and votes.</summary>
public static partial class GameChecker
{
    private static bool IsTimer(CreateGame game, string name) => TimerDefinition.Named(game.Timers ?? new(), name) != null;

    private static string? Given(Action action, P setting) =>
        action.Parameters?.FirstOrDefault(p => p.Id == (int)setting)?.Value?.Trim() is { Length: > 0 } value ? value : null;

    private static void CheckTimers(Context c, List<GameCheck> checks)
    {
        var timers = c.Game.Timers ?? new();
        var steps = c.AllRulesWithPicks().SelectMany(r => r.Rule.Steps.Select(s => (Step: s, r.Rule, r.Path))).ToList();
        CheckVotes(c, steps, checks);
        CheckTimerNames(c, timers, steps, checks);
        if (timers.Count == 0) return;

        foreach (var twice in timers.GroupBy(t => t.Id).Where(g => g.Count() > 1))
            checks.Add(new(CheckSeverityEnum.Error, $"Timers {string.Join(" and ", twice.Select(t => t.Name))} share the id {twice.Key}. Give each timer an id of its own."));
        for (var i = 0; i < timers.Count; i++) CheckTimer(c, timers[i], $"/timers/{i}", steps, checks);
        CheckTimeInConditions(c, timers, checks);
        CheckTimeLeft(c, timers, steps, checks);
        CheckWaitingWithoutALimit(timers, c, steps, checks);
    }

    /// <summary>Steps, questions and rules that name a timer the game doesn't have.</summary>
    private static void CheckTimerNames(Context c, List<TimerDefinition> timers, List<(Action Step, Rule Rule, string Path)> steps, List<GameCheck> checks)
    {
        string Missing(string what, string named) => $"{what} is {named}, which is no timer of the game." +
            (timers.Count == 0 ? " Make it on the Timers page first." : $" Timers: {string.Join(", ", timers.Select(t => t.Name.Trim()))}." +
                                                                        Names.CloseNames.DidYouMean(named, timers.Select(t => t.Name.Trim())));
        foreach (var (step, _, path) in steps)
        {
            var definition = EngineRegistry.GetAction(step.Id)?.Definition;
            foreach (var setting in new[] { P.Timer, P.TimeLimit })
                if (Given(step, setting) is { } named && TimerDefinition.Find(timers, named) == null &&
                    definition?.Parameters.FirstOrDefault(p => p.Id == (int)setting) is { OptionSource: OptionSources.Timers } parameter)
                    checks.Add(new(CheckSeverityEnum.Error, $"{path}: {Missing($"{definition.Display}'s \"{parameter.Display}\"", named)}"));
        }

        foreach (var (rule, path, _) in c.AllRulesWithPicks())
        foreach (var trigger in (rule.Triggers ?? new()).Where(t => t.Id is (int)TriggerEnum.TimerEnds or (int)TriggerEnum.TimeLeft))
        {
            var named = trigger.Parameters?.FirstOrDefault(p => p.Id == (int)TriggerParameterEnum.Timer)?.Value?.Trim();
            // (none chosen: said by CheckParameters, as for every trigger)
            if (!string.IsNullOrEmpty(named) && TimerDefinition.Find(timers, named) == null) checks.Add(new(CheckSeverityEnum.Error, $"{path}: {Missing("the timer it waits for", named)}"));
        }
    }

    private static void CheckTimer(Context c, TimerDefinition timer, string at, List<(Action Step, Rule Rule, string Path)> steps, List<GameCheck> checks)
    {
        var name = $"Timer {(string.IsNullOrWhiteSpace(timer.Name) ? timer.Id.ToString(CultureInfo.InvariantCulture) : timer.Name.Trim())}";
        void Say(CheckSeverityEnum severity, string message, string? setting = null) => checks.Add(new(severity, $"{name}: {message}", setting == null ? at : $"{at}/{setting}"));
        if (string.IsNullOrWhiteSpace(timer.Name)) Say(CheckSeverityEnum.Error, "it has no name.", "name");
        if (string.IsNullOrWhiteSpace(timer.Time)) Say(CheckSeverityEnum.Error, "how long it runs isn't said, e.g. 30 (seconds).", "time");
        else if (timer.PlainSeconds is { } seconds)
        {
            if (seconds < 0) Say(CheckSeverityEnum.Error, "it runs less than 0 seconds. Write how many seconds.", "time");
            else if (seconds == 0 && !timer.HostMaySet && !Actions.TimerActionParams.StepsSayTheTime(timer, steps.Select(s => s.Step))) Say(CheckSeverityEnum.Error, "it runs 0 seconds, so it would never start. Write how many seconds, or let the host choose another time.", "time");
            else if (seconds > TimerDefinition.MostSeconds) Say(CheckSeverityEnum.Warning, "it runs longer than 24 hours, so it runs 24 hours.", "time");
        }
        else
        {
            CheckFormula(c, $"{name}, how long", timer.Time.Trim(), checks, chance: true);
            if (Expression.TypeOf(timer.Time.Trim(), c.Schema, c.FormulaNames) is { Kind: not (FormulaKind.Number or FormulaKind.Unknown) } gives)
                Say(CheckSeverityEnum.Error, $"how long it runs is a number of seconds, and {timer.Time.Trim()} gives {gives.Words}.", "time");
            if (timer.HostSets == true)
                Say(CheckSeverityEnum.Warning, "a formula says how long it runs, so the host can't change it. Write a number for that.", "hostSets");
        }

        CheckShortTimer(timer, steps, Say, checks);
        CheckTimerLooks(c, timer, Say);

        bool Uses((Action Step, Rule Rule, string Path) s, P setting) => timer.Is(Given(s.Step, setting));
        var starts = steps.Where(s => s.Step.Id == (int)ActionEnum.StartTimer && Uses(s, P.Timer)).ToList();
        var limits = steps.Where(s => Uses(s, P.TimeLimit)).ToList();
        var ends = c.AllRulesWithPicks().Where(r => (r.Rule.Triggers ?? new()).Any(t => t.Id == (int)TriggerEnum.TimerEnds && Triggers.TimerEndsTrigger.Fits(t, timer))).ToList();
        if (starts.Count == 0 && limits.Count == 0)
        {
            Say(CheckSeverityEnum.Warning, "nothing starts it. Add a Start Timer step where it begins, or name it as the time limit of a question.");
            return;
        }

        var starting = c.AllRulesWithPicks().Where(r => (r.Rule.Triggers ?? new()).Any(t => StartedBy(t, timer))).ToList();
        if (ends.Count == 0 && limits.Count == 0 && !timer.Each)
            Say(CheckSeverityEnum.Tip, $"{(starting.Count == 0 ? "it only shows the time: " : "")}nothing happens at its end. For something to happen, add a rule that runs when {timer.Name} ends.");
        foreach (var (step, _, path) in steps.Where(s => s.Step.Id == (int)ActionEnum.ChangeTimer && Uses(s, P.Timer)))
        {
            var adds = Given(step, P.TimerChange) == ChangeTimerAction.Add;
            if (adds && Given(step, P.Seconds) == null)
                checks.Add(new(CheckSeverityEnum.Error, $"{path}: Change Timer adds time to {timer.Name}, but not how many seconds."));
            if (!timer.Each && Given(step, P.Player) != null)
                checks.Add(new(CheckSeverityEnum.Warning, $"{path}: {timer.Name} is one timer for the whole game, so \"Of player\" changes nothing. Leave it out, or make it a timer each player has."));
        }

        if (timer.Each) return;
        // Started for nobody: nobody is me when it ends, and there is no player to show it at
        var forNobody = starts.Where(s => Given(s.Step, P.Player) == null).Select(s => s.Path).Distinct().ToList();
        if (forNobody.Count == 0) return;
        var where = string.Join(", ", forNobody.Take(4));
        if (TimerPlaces.Of(timer) == TimerPlaces.Player)
            Say(CheckSeverityEnum.Warning, $"it is shown at its player, but {where} starts it for nobody, so it isn't shown then. Say for whom in Start Timer (game.Turn), or show it in another place.", "place");
        foreach (var (rule, path, _) in starting.Where(s => ReadsMeAnywhere(s.Rule) || s.Rule.Triggers.Any(t => TimeLeftTrigger.Fits(t, timer) && ReadsMe(LeftOf(t)))))
            checks.Add(new(CheckSeverityEnum.Warning, $"{path}: it reads \"me\", the player {timer.Name} {(rule.Triggers.Any(t => t.Id == (int)TriggerEnum.TimerEnds) ? "ran" : "runs")} for, but {where} starts it for nobody. Say for whom in Start Timer, e.g. game.Turn."));
    }

    private static bool ReadsMeAnywhere(Rule rule) =>
        rule.Steps.SelectMany(s => s.Parameters ?? new()).Any(p => ReadsMe(p.Value)) || WheresOf(rule.Actions).Any(ReadsMe) ||
        rule.InnerRules.Any(inner => ReadsMeAnywhere(inner) || (inner.Triggers ?? new()).SelectMany(t => t.Parameters ?? new()).Any(p => ReadsMe(p.Value)));

    /// <summary>The conditions of a list's row blocks (those of the rules inside it: ReadsMeAnywhere asks them).</summary>
    private static IEnumerable<string?> WheresOf(List<Action>? items) =>
        (items ?? new()).SelectMany(item => WheresOf(item.Actions).Prepend(item.Where));

    /// <summary>Settings the browser would quietly leave out.</summary>
    private static void CheckTimerLooks(Context c, TimerDefinition timer, Action<CheckSeverityEnum, string, string?> say)
    {
        if (!string.IsNullOrWhiteSpace(timer.Place) && !TimerPlaces.All.Contains(timer.Place.Trim().ToLowerInvariant()))
            say(CheckSeverityEnum.Warning, $"there is no place \"{timer.Place}\", so it is shown {(timer.Each ? "at its player" : "in the turn bar")}. It can be {string.Join(", ", TimerPlaces.All)}.", "place");
        var atCell = TimerPlaces.Of(timer) == TimerPlaces.Cell;
        if (atCell && (timer.Cell is not { } cell || cell < 0 || cell >= c.CellCount))
            say(CheckSeverityEnum.Error, timer.Cell == null ? "it is shown at a cell, but which cell isn't said." : $"it is shown at cell {timer.Cell}, outside the board.", "cell");
        else if (atCell && c.CellCount > 0) c.ReferencedCells.Add(timer.Cell!.Value);
        if (timer.Each && atCell)
            say(CheckSeverityEnum.Warning, "every player has one, and they all lie at the same cell. Show them at the players.", "place");
        if (!string.IsNullOrWhiteSpace(timer.Look) && !TimerLooks.Has(timer.Look))
            say(CheckSeverityEnum.Warning, $"there is no look \"{timer.Look}\" for a timer, so it is a ring. It can be {string.Join(", ", TimerLooks.All.Select(l => l.Id))}.", "look");
        foreach (var (setting, given) in new[] { ("shape", timer.Shape), ("icon", timer.Icon) })
            if (!string.IsNullOrWhiteSpace(given) && !CardShowNames.Of(setting).Contains(given))
                say(CheckSeverityEnum.Warning, $"there is no {setting} \"{given}\", so the look's own is used. {CardShowNames.Instead(setting, given)}".TrimEnd(), setting);
        if (timer.Colors != null && (timer.Colors.Count != 3 || timer.Colors.Any(color => !IsHex(color))))
            say(CheckSeverityEnum.Warning, "its colors are three like #2fae62, from full to empty, so the look's own are used.", "colors");
        if (timer.LastColor != null && !IsHex(timer.LastColor))
            say(CheckSeverityEnum.Warning, "the color of its last seconds is one like #e23b4e, so the usual red is used.", "lastColor");
        if (timer.Last is < 0) say(CheckSeverityEnum.Warning, "its last seconds can't be less than 0, so there are none.", "last");
        if (!string.IsNullOrWhiteSpace(timer.LastSound) && timer.LastSound != Appearance.SoundCatalog.None && !Appearance.SoundCatalog.Plays(timer.LastSound, c.Game.Files))
            say(CheckSeverityEnum.Warning, $"there is no sound \"{timer.LastSound}\", so its last seconds are silent. {Appearance.SoundCatalog.Instead(timer.LastSound, c.Game.Files)}".TrimEnd(), "lastSound");
    }

    private static bool IsHex(string? color) => Regex.IsMatch(color ?? "", "^#[0-9a-fA-F]{6}$");

    /// <summary>
    /// A rule that starts when a condition about a timer becomes true ("game.Turn_Clock.left = 0"): conditions are looked at
    /// after something happens, never because time passes.
    /// </summary>
    private static void CheckTimeInConditions(Context c, List<TimerDefinition> timers, List<GameCheck> checks)
    {
        foreach (var (rule, path, _) in c.AllRulesWithPicks())
        {
            var triggers = rule.Triggers ?? new();
            if (path.Contains('.') || triggers.Any(t => t.Id < 0 || EngineRegistry.GetTrigger(t.Id)?.Definition.Kind == TriggerKindEnum.Event)) continue;
            foreach (var trigger in triggers.Where(t => t.Id == (int)TriggerEnum.Condition))
            {
                var condition = trigger.Parameters?.FirstOrDefault(p => p.Id == (int)TriggerParameterEnum.Condition)?.Value ?? "";
                var isOver = Regex.IsMatch(condition, @"\bnot\b|=\s*(false|no)\b", RegexOptions.IgnoreCase); // ("running" alone: a step that starts it is seen)
                var named = timers.FirstOrDefault(t => Regex.IsMatch(Regex.Replace(condition, "\"[^\"]*\"", "\"\""),
                    $@"\.\s*{Regex.Escape(t.Name.Trim())}\s*\.\s*{(isOver ? "(left|running)" : "left")}\b", RegexOptions.IgnoreCase));
                if (named == null) continue;
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{path}: it waits for \"{condition.Trim()}\", but time that passes starts no rule (only a step that changes the timer does), so it comes late or never. " +
                    $"Let it run when {named.Name} ends, or when it has so many seconds left."));
            }
        }
    }

    /// <summary>A clock whose end does something runs on while a question has no limit: its end waits for the answer.</summary>
    private static void CheckWaitingWithoutALimit(List<TimerDefinition> timers, Context c, List<(Action Step, Rule Rule, string Path)> steps, List<GameCheck> checks)
    {
        var acting = timers.FirstOrDefault(t => !t.Each && steps.Any(s => s.Step.Id == (int)ActionEnum.StartTimer && t.Is(Given(s.Step, P.Timer))) &&
            c.AllRulesWithPicks().Any(r => (r.Rule.Triggers ?? new()).Any(x => x.Id == (int)TriggerEnum.TimerEnds && Triggers.TimerEndsTrigger.Fits(x, t))));
        if (acting == null) return;
        var open = steps.Where(s => s.Step.Id is (int)ActionEnum.Ask or (int)ActionEnum.CallVote && Given(s.Step, P.TimeLimit) == null).Select(s => s.Path).Distinct().ToList();
        if (open.Count == 0) return;
        checks.Add(new(CheckSeverityEnum.Tip,
            $"{string.Join(", ", open.Take(5))}{(open.Count > 5 ? ", …" : "")}: the question has no time limit, and {acting.Name}'s end waits for the answer. " +
            $"With {acting.Name} as its time limit the default answer counts when the time is over."));
    }

    private static void CheckVotes(Context c, List<(Action Step, Rule Rule, string Path)> steps, List<GameCheck> checks)
    {
        foreach (var (step, _, path) in steps.Where(s => s.Step.Id == (int)ActionEnum.CallVote))
        {
            var result = c.StepVariables(c.VariableBox(step.Parameters)).FirstOrDefault();
            var on = Actions.VoteAction.OnOf(Given(step, P.VoteOn)) ?? (result == null ? VoteOnEnum.YesOrNo : Vote.OnOf(result));
            if (on != VoteOnEnum.YesOrNo)
            {
                CheckVoteOnChoices(c, step, path, result, on, checks);
                continue;
            }

            if (Given(step, P.LeaveOut) != null)
                checks.Add(new(CheckSeverityEnum.Tip, $"{path}: Call a Vote asks for yes or no, so \"Nobody can vote for\" does nothing here."));
            var tie = Given(step, P.Tie)?.Trim().ToLowerInvariant();
            if (tie != null && Given(step, P.Passes)?.Trim().ToLowerInvariant() == Actions.VoteAction.All)
                checks.Add(new(CheckSeverityEnum.Tip, $"{path}: Call a Vote passes with every vote, so one no declines it and there is no tie: \"As many yes as no\" does nothing here."));
            if (result is not { } variable) continue;
            if (Vote.Problem(variable, on) is { } problem) checks.Add(new(CheckSeverityEnum.Error, $"{path}: Call a Vote's result: {problem}"));
            else if (tie == Actions.VoteAction.TieOwn && !Vote.HoldsTie(variable))
                checks.Add(new(CheckSeverityEnum.Error, $"{path}: Call a Vote's tie is a result of its own, but {variable.Name.Trim()} {(variable.Type == Variables.VariableTypeEnum.Enum
                    ? "has no choice Tie" : "is Yes/No")} and can't hold it, so it counts as declined. Take a Choice variable with Passed, Declined and Tie, or say that a tie is declined or passed."));
        }
    }

    /// <summary>A vote on own choices or players: what can hold it, what is left to vote for, and settings that only a yes or no has.</summary>
    private static void CheckVoteOnChoices(Context c, Action step, string path, Variables.VariableDefinition? variable, VoteOnEnum on, List<GameCheck> checks)
    {
        var what = on == VoteOnEnum.Player ? "a player" : "own choices";
        var idle = new[] { (P.Tie, "As many yes as no"), (P.CallerSaysYes, "Who called it"), (P.NoAnswer, "Who doesn't answer") }
            .Where(s => Given(step, s.Item1) != null).Select(s => $"\"{s.Item2}\"").ToList();
        if (idle.Count > 0)
            checks.Add(new(CheckSeverityEnum.Tip, $"{path}: Call a Vote is on {what}, so {string.Join(" and ", idle)} {(idle.Count > 1 ? "do" : "does")} nothing here: only a yes or no has {(idle.Count > 1 ? "them" : "it")}."));
        if (variable == null) return;
        if (Vote.Problem(variable, on) is { } problem)
        {
            checks.Add(new(CheckSeverityEnum.Error, $"{path}: Call a Vote's result: {problem}"));
            return;
        }

        if (Given(step, P.LeaveOut) is not { } leftOut) return;
        const string box = "Nobody can vote for";
        var parts = PickCells.Parts(leftOut);
        if (on == VoteOnEnum.Player)
        {
            CheckPlayers(c, path, box, leftOut, checks, chance: true);
            var oneself = parts.Any(p => p.Equals("me", StringComparison.OrdinalIgnoreCase));
            var left = c.Game.Players.Count(p => !parts.Any(part => part == p.Id.ToString() || Names.OneName.SameWords(p.Role, part))) - (oneself ? 1 : 0);
            if (left < 1) checks.Add(new(CheckSeverityEnum.Error, $"{path}: Call a Vote leaves nobody to vote for (\"{box}\")."));
            else if (left < 2 && c.Game.Players.Count > 1)
                checks.Add(new(CheckSeverityEnum.Warning, $"{path}: Call a Vote leaves everybody only one player to vote for (\"{box}\"), so there is nothing to choose."));
            return;
        }

        var gone = new HashSet<int>();
        foreach (var part in parts)
        {
            if (variable.Options.FirstOrDefault(o => Names.OneName.SameWords(o.Name, part) || o.Id.ToString() == part) is { } option) gone.Add(option.Id);
            else if (Expression.LooksLikeFormula(part)) CheckFormula(c, path, part, checks, listPlace: true, chance: true);
            else
                checks.Add(new(CheckSeverityEnum.Error, $"{path}: Call a Vote's \"{box}\" has \"{part}\", which is no choice of {variable.Name.Trim()}." +
                                                        Names.CloseNames.DidYouMean(part, variable.Options.Select(o => o.Name))));
        }

        if (Vote.ToVoteOn(variable).Count(o => !gone.Contains(o.Id)) < 2)
            checks.Add(new(CheckSeverityEnum.Error, $"{path}: Call a Vote leaves fewer than two choices to vote for (\"{box}\")."));
    }
}

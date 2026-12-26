using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Enums;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>v0.58: what bots that think ahead need to know of a game: who won, and what counts.</summary>
public static partial class GameChecker
{
    private const string BotGoalName = "What counts for bots";

    /// <summary>End Game steps that don't say who won: one Tip for the whole game.</summary>
    private static void CheckWhoWon(Context c, List<GameCheck> checks)
    {
        foreach (var (rule, path, _) in c.AllRulesWithPicks())
            foreach (var step in rule.Steps.Where(a => a.Id == (int)ActionEnum.EndGame))
                CheckWhoWonBoxes(step, path, checks);

        var silent = c.AllRulesWithPicks()
            .Where(r => r.Rule.Steps.Any(a => a.Id == (int)ActionEnum.EndGame && !SaysWhoWon(a)))
            .Select(r => r.Path).Distinct().ToList();
        if (silent.Count == 0) return;
        checks.Add(new(CheckSeverityEnum.Tip,
            $"End Game doesn't say who won in {string.Join(", ", silent.Take(5))}{(silent.Count > 5 ? ", …" : "")}. Fill in \"Who won\" " +
            "(players, teams, a draw or nobody): the end card shows it, Simulate counts how often each seat wins, and " +
            "Medium and Hard bots play to win instead of guessing."));
    }

    /// <summary>Settings that don't say it, or say it twice: the builder's one choice can't make them, a file can.</summary>
    private static void CheckWhoWonBoxes(Models.Global.Classes.Action step, string path, List<GameCheck> checks)
    {
        var said = step.Parameters.Where(p => p.Id is (int)P.Winners or (int)P.WinningTeams or (int)P.NoWinner).ToList();
        if (said.Select(p => p.Id).Distinct().Count() > 1)
            checks.Add(new(CheckSeverityEnum.Warning, $"{path}: End Game says who won more than once. Keep one: players, teams, or no one " +
                                                      "(no one counts before teams, teams before players)."));
        var noOne = said.FirstOrDefault(p => p.Id == (int)P.NoWinner);
        if (noOne != null && noOne.Value?.Trim().ToLowerInvariant() is not (Actions.EndGameAction.Draw or Actions.EndGameAction.Nobody))
            checks.Add(new(CheckSeverityEnum.Warning, $"{path}: End Game says that no one won, but not whether it is a draw or nobody won, " +
                                                      $"so it counts as {(Actions.EndGameAction.NoOne(step)!.Kind == Running.WhoWonEnum.Draw ? "a draw" : "nobody")}. " +
                                                      "Choose it in \"Who won?\"."));
        else if (noOne == null && said.Count > 0 && said.All(p => string.IsNullOrWhiteSpace(p.Value)))
            checks.Add(new(CheckSeverityEnum.Warning, $"{path}: \"Who won?\" on End Game says {(said[0].Id == (int)P.Winners ? "Players, but not which players" : "A team, but not which team")}. " +
                                                      "Pick them, or write a formula such as game.Winner."));

        // v0.59: a party nobody sees
        var ending = step.Parameters.FirstOrDefault(p => p.Id == (int)P.Ending)?.Value?.Trim().ToLowerInvariant();
        if (noOne != null && ending is Running.Endings.Confetti or Running.Endings.Fireworks)
            checks.Add(new(CheckSeverityEnum.Tip, $"{path}: End Game shows {ending} to who won, but says that no one won, so everybody sees the calm light."));
    }

    private static bool SaysWhoWon(Models.Global.Classes.Action action) =>
        action.Parameters.Any(p => p.Id is (int)P.Winners or (int)P.WinningTeams or (int)P.NoWinner);

    /// <summary>The first thing wrong in each line of what counts (null: it works), for the box it is written in.</summary>
    public static List<string?> WhatCountsProblems(CreateGame game)
    {
        var (opened, _, _, notColumns, _) = Tables.TableOpening.OpenForCheck(game);
        OptionNumbers.WorkOut(opened);
        var context = new Context(opened, game) { NotColumns = notColumns };
        return (opened.BotGoal ?? new()).Select(line =>
        {
            var checks = new List<GameCheck>();
            CheckBotGoalLine(context, BotGoalName, line.Trim(), checks);
            var worst = checks.Where(p => p.Severity != CheckSeverityEnum.Tip).OrderBy(p => p.Severity).FirstOrDefault()?.Message;
            // (the box shows it right under the line, so the line isn't said again)
            foreach (var start in new[] { BotGoalName + ": ", $"formula \"{line.Trim()}\": " })
                if (worst?.StartsWith(start) == true) worst = worst[start.Length..];
            return worst;
        }).ToList();
    }

    private static void CheckBotGoal(Context c, List<GameCheck> checks)
    {
        var lines = c.Game.BotGoal ?? new();
        for (var i = 0; i < lines.Count; i++) CheckBotGoalLine(c, lines.Count == 1 ? BotGoalName : $"{BotGoalName}, line {i + 1}", lines[i].Trim(), checks);
        foreach (var twice in lines.Select(l => l.Trim()).GroupBy(l => l).Where(g => g.Count() > 1))
            checks.Add(new(CheckSeverityEnum.Warning, $"{BotGoalName}: the line {twice.Key} is there {twice.Count()} times. Keep one: bots find out by themselves how much it counts."));
        if (lines.Count > 1 && !c.AllRulesWithPicks().Any(r => r.Rule.Steps.Any(a => a.Id == (int)ActionEnum.EndGame && SaysWhoWon(a))))
            checks.Add(new(CheckSeverityEnum.Warning, $"{BotGoalName}: several lines are weighed by who won practice games, and no End Game says who won. " +
                                                      "Fill in \"Who won?\" on End Game, or keep one line: bots follow that exactly."));
    }

    private static void CheckBotGoalLine(Context c, string name, string goal, List<GameCheck> checks)
    {
        var before = checks.Count;
        CheckFormula(c, name, goal, checks);
        if (checks.Skip(before).Any(p => p.Severity == CheckSeverityEnum.Error)) return;
        var gives = Expression.TypeOf(goal, c.Schema, c.FormulaNames, words: Running.RuleWords.None);
        if (gives.Kind is not (FormulaKind.Unknown or FormulaKind.Number or FormulaKind.YesNo))
            checks.Add(new(CheckSeverityEnum.Error, $"{name}: it takes a number, the higher the better, and {goal} gives {gives.Words}."));
        else if (Bots.Judge.IsShared(goal) && !PlayedTogether(c))
            checks.Add(new(CheckSeverityEnum.Warning,
                $"{name}: {goal} is the same number for every player, so it doesn't tell bots who is ahead. Write it about one " +
                "player, with me: me.Score, 0 - cards(me.Hand). (Without me it is for games that everyone wins or loses together.)"));
    }

    /// <summary>Every End Game that says who won says all players or nobody: a game played together (or alone).</summary>
    private static bool PlayedTogether(Context c)
    {
        var everyone = c.Game.Players.Select(p => p.Id.ToString()).ToHashSet();
        var ends = c.AllRulesWithPicks().SelectMany(r => r.Rule.Steps).Where(a => a.Id == (int)ActionEnum.EndGame && SaysWhoWon(a)).ToList();
        return ends.Count > 0 && ends.All(a => a.Parameters.All(p => p.Id switch
        {
            (int)P.WinningTeams => false,
            (int)P.Winners => p.Value?.Trim().ToLowerInvariant() is "game.players" or "players" ||
                              everyone.SetEquals((p.Value ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)),
            _ => true,
        }));
    }
}

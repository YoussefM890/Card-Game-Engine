using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Variables;

/// <summary>
/// Numbers a game works out itself (v0.45, layer 4). A choice may say what it counts as with a formula instead of
/// a number: {"name": "Full climb", "formula": "100 / players()"}. It is worked out once, when the game is
/// loaded (so for the way to play that was chosen), from written numbers, players() and teams() only, and put
/// in <see cref="VariableOption.Number"/>: everything that reads a choice's number goes on as before.
/// </summary>
public static class OptionNumbers
{
    private static readonly Regex Players = new(@"\bplayers\s*\(\s*\)", RegexOptions.IgnoreCase);
    private static readonly Regex Teams = new(@"\bteams\s*\(\s*\)", RegexOptions.IgnoreCase);

    /// <summary>How many sides play: the teams that have a player, and every player in no team a side of their own.</summary>
    public static int Sides(global::CreateGame game)
    {
        var players = game.Players ?? new();
        var teamsOn = EngineModules.Resolve(game.Modules, game.Rules, EngineModules.UsedBySetup(game)).Contains(Modules.Teams);
        var teams = teamsOn ? (game.Teams ?? new()).Where(t => t.Id > 0).Select(t => t.Id).ToHashSet() : new HashSet<int>();
        return players.Select(p => p.TeamId is { } id && teams.Contains(id) ? $"t{id}" : $"p{p.Id}").Distinct().Count();
    }

    /// <summary>
    /// Works out every choice's formula and puts the result in its number. Gives back what could not be worked
    /// out, each as a sentence for the creator; such a choice keeps the number it had.
    /// </summary>
    public static List<string> WorkOut(global::CreateGame game)
    {
        var problems = new List<string>();
        var players = (game.Players ?? new()).Count;
        var sides = new Lazy<int>(() => Sides(game));
        foreach (var variable in game.Variables ?? new())
        foreach (var option in variable.Options ?? new())
        {
            if (string.IsNullOrWhiteSpace(option.Formula)) continue;
            var written = Teams.Replace(Players.Replace(option.Formula, players.ToString()), _ => sides.Value.ToString());
            double? number;
            try
            {
                number = Expression.FixedNumber(written);
            }
            catch (ExpressionException)
            {
                number = null;
            }

            if (number is { } n && !double.IsNaN(n) && !double.IsInfinity(n) && Math.Abs(n) < int.MaxValue)
                option.Number = (int)Math.Round(n, MidpointRounding.AwayFromZero);
            else
                problems.Add($"Variable \"{variable.Name}\", choice \"{option.Name}\": its number \"{option.Formula}\" can't be worked out. " +
                             "It is worked out once, when the game is loaded: use written numbers, players() and teams(), " +
                             "e.g. 100 / players(). For a number that changes while playing use a Number variable.");
        }

        return problems;
    }
}

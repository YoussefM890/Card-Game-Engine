using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.61: the starting values of the game's, the players' and the teams' variables: a plain value the variable can hold, or a
/// formula worked out once when the game starts (where chance may be asked: random(1, 6)). A card variable's own value is checked
/// with the cards.
/// </summary>
public static partial class GameChecker
{
    private static void CheckStartValues(Context c, List<GameCheck> checks)
    {
        var players = c.Game.Players ?? new();
        var variables = c.Game.Variables ?? new();
        for (var i = 0; i < variables.Count; i++)
        {
            var def = variables[i];
            if (def.Scope == VariableScopeEnum.Card || string.IsNullOrWhiteSpace(def.InitialValue)) continue;
            var (name, start) = ($"Variable \"{def.Name.Trim()}\", starting value", def.InitialValue.Trim());
            if (!StartValues.IsFormula(def, players))
            {
                // (a number where a word is meant, the "0" older files write for a choice, was always read as nothing said)
                if (double.TryParse(def.InitialValue.Trim(), System.Globalization.CultureInfo.InvariantCulture, out _)) continue;
                try
                {
                    VariableValues.Start(def, players);
                }
                catch (ArgumentException e)
                {
                    checks.Add(new(CheckSeverityEnum.Warning, $"{name}: {e.Message} It starts as if nothing was said.", StartAt(c, def)));
                }

                continue;
            }

            if (Asking.IsOption(def)) continue; // (said with the options)
            var before = checks.Count(x => x.Severity == CheckSeverityEnum.Error);
            foreach (var part in def.Type == VariableTypeEnum.PlayerList ? PickCells.Parts(start).Where(Expression.LooksLikeFormula) : new[] { start })
                CheckFormula(c, name, part, checks, listPlace: def.Type == VariableTypeEnum.PlayerList, chance: true);
            if (checks.Count(x => x.Severity == CheckSeverityEnum.Error) > before) continue;

            // Read in the order of the variables: one further down is still at its plain start
            foreach (var later in variables.Skip(i).Where(v => v.Scope != VariableScopeEnum.Card && StartValues.IsFormula(v, players) && Expression.NamesRead(start).Contains(v.Name.Trim())))
                checks.Add(new(CheckSeverityEnum.Warning, later == def
                    ? $"{name}: \"{start}\" reads {def.Name.Trim()} itself, which has no value yet."
                    : $"{name}: \"{start}\" reads {later.Name.Trim()}, whose own starting formula is worked out after it. Put {later.Name.Trim()} before {def.Name.Trim()} in the list.", StartAt(c, def)));
        }
    }

    /// <summary>Where a variable's starting value is written in the file.</summary>
    private static string? StartAt(Context c, VariableDefinition def) =>
        (c.File.Variables ?? new()).FindIndex(v => v.Id == def.Id) is >= 0 and var at ? $"/variables/{at}/initialValue" : null;
}

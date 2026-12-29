using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.53 (o-variables-as-things): the Variable box of Set / Add To / Advance Variable written as a formula
/// (lane.Damage): it must read a Variable column, and every variable that column can hold must be one the step
/// can change.
/// </summary>
public static partial class GameChecker
{
    private static void CheckVariableBox(Context c, string name, ElementDefinition element, ParameterDefinition picker, string value,
        List<GameCheck> checks)
    {
        if (!picker.TakesFormula)
        {
            checks.Add(new(CheckSeverityEnum.Error,
                $"{name}: {element.Display}'s \"{picker.Display}\" is \"{value}\": it takes a variable picked from the list (its id).",
                c.PlaceOf(value)));
            return;
        }

        var before = checks.Count;
        CheckFormula(c, name, value, checks, variableBox: true, chance: element is ActionDefinition);
        if (checks.Count > before) return; // what is wrong with the formula itself comes first

        var gives = c.StepVariables(value);
        if (gives.Count == 0)
        {
            var type = Expression.TypeOf(value, c.Schema, c.FormulaNames, words: c.Words, variableBox: true);
            checks.Add(new(CheckSeverityEnum.Error,
                $"{name}: {element.Display}'s Variable \"{value}\" " +
                (type.Kind == FormulaKind.Unknown ? "reads no Variable column" : $"gives {type.Words}") +
                ", so it names no variable. A formula there reads a table's Variable column, e.g. lane.Damage (a column of type " +
                "Variable whose cells name variables); else pick the variable from the list.", c.PlaceOf(value)));
            return;
        }

        foreach (var variable in gives)
        {
            if (picker.VariableTypes is { Count: > 0 } types && !types.Contains(variable.Type))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: {element.Display}'s Variable \"{value}\" can give {variable.Name.Trim()} (a {TypeName(variable.Type)} variable); " +
                    $"it works on {string.Join(" or ", types.Select(TypeName))} variables.", c.PlaceOf(value)));
            else if (picker.VariableScopes is { Count: > 0 } scopes && !scopes.Contains(variable.Scope))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: {element.Display}'s Variable \"{value}\" can give {variable.Name.Trim()}, {VariableKind.Of(variable).Words} variable, " +
                    "which it can't change.", c.PlaceOf(value)));
            else continue;
            break; // (one line is enough: the column holds one kind)
        }
    }
}

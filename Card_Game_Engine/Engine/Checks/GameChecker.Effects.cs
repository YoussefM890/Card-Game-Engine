using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Appearance;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Effects;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.59: the effects of steps and the game's own ones (Engine/Effects). They are only something to see and never stop a game,
/// so nothing here is an error but a formula that can't be read.
/// </summary>
public static partial class GameChecker
{
    private static void CheckOwnEffects(Context c, List<GameCheck> checks)
    {
        var problems = new List<string>();
        var kept = GameEffects.Clean(c.Game.Effects, problems) ?? new();
        checks.AddRange(problems.Select(p => new GameCheck(CheckSeverityEnum.Warning, p)));
        foreach (var (id, effect) in kept)
        {
            var name = $"The effect \"{effect.Name ?? id}\"";
            if (effect.Color is { Length: > 0 } color && PickedValue.IsName(color) && !Colors.Is(color))
                checks.Add(new(CheckSeverityEnum.Warning, $"{name}: the color \"{color}\" is not one like #c0392b, so its usual color is used.", $"/effects/{id}/color"));
            if (effect.Sound is { Length: > 0 } sound && PickedValue.IsName(sound)) CheckSound(c, $"{name}: the sound", sound, "nothing is heard there", checks);
            foreach (var picked in new[] { effect.Color, effect.Sound })
                if (picked is { Length: > 0 } && !PickedValue.IsName(picked) && !picked.Contains('{')) CheckFormula(c, name, picked, checks, hereAllowed: true, chance: true);
            if (effect.Text is { Length: > 0 } text) CheckEffectText(c, name, text, checks);
        }
    }

    /// <summary>The words of an effect: their {formula} parts, read about the card they stand over; {amount} is the change.</summary>
    private static void CheckEffectText(Context c, string name, string text, List<GameCheck> checks)
    {
        foreach (Match m in Regex.Matches(EffectSettings.AmountWord.Replace(text, ""), @"\{([^{}]*)\}"))
            if (m.Groups[1].Value.Trim() is { Length: > 0 } formula)
                CheckFormula(c, name, formula, checks, hereAllowed: true, chance: true); // (worked out as it is shown, once)
    }

    /// <summary>One step's effect: that it knows where it comes from, and that its other looks have an effect to belong to.</summary>
    private static void CheckEffect(Context c, string name, ElementDefinition step, List<Parameter> settings, List<GameCheck> checks)
    {
        string? Given(P id) => settings.FirstOrDefault(s => s.Id == (int)id)?.Value?.ToString()?.Trim() is { Length: > 0 } text ? text : null;
        var which = step.Id == (int)ActionEnum.ShowAnimation ? P.Animation : P.Effect;
        if (step.Parameters.All(p => p.Id != (int)which)) return;
        var effect = Given(which);
        var looks = step.Parameters.Where(p => p.OfEffect && Given((P)p.Id) != null).ToList();
        if (effect is null or PickedValue.None)
        {
            if (looks.Count > 0 && which == P.Effect)
                checks.Add(new(CheckSeverityEnum.Tip, $"{name}: {string.Join(" and ", looks.Select(p => $"\"{p.Display}\""))} " +
                                                      $"{(looks.Count == 1 ? "belongs" : "belong")} to an effect, and this step has none: pick one (Effect), or remove {(looks.Count == 1 ? "it" : "them")}."));
            return;
        }

        if (EffectsOf(c, effect) is not { Count: > 0 } kinds) return; // (a formula nobody can tell, or a name that isn't there: said above)
        var words = string.Join(" or ", kinds.Select(k => k.Name));
        if (kinds.Any(k => k.From) && Given(P.EffectFrom) == null)
            checks.Add(new(CheckSeverityEnum.Warning, $"{name}: {words} doesn't know where it comes from, so it is shown as {(kinds.Any(k => k.Id == EffectCatalog.Arrow) ? "a pulse" : "a hit")}. " +
                                                      "Say which card it is (From, in code attacker=game.Attacker)."));
        if (kinds.All(k => !k.From) && Given(P.EffectFrom) != null)
            checks.Add(new(CheckSeverityEnum.Tip, $"{name}: {words} comes from nowhere, so \"From\" does nothing here."));
        if (kinds.All(k => !k.Ends) && Given(P.Ends) is { } ends && ends != EffectCatalog.Hits)
            checks.Add(new(CheckSeverityEnum.Tip, $"{name}: {words} can't be blocked or stopped, so \"Ends\" does nothing here (Attack and Projectile can)."));
        if (which == P.Animation)
        {
            if (kinds.Any(k => k.Id != EffectCatalog.ScreenShake) && Given(P.Targets) == null)
                checks.Add(new(CheckSeverityEnum.Warning, $"{name}: nothing is shown, because it doesn't say on what (On, in code targets=game.Helped)."));
            return;
        }

        foreach (var changed in c.StepVariables(c.VariableBox(settings)))
            if (changed.Type is VariableTypeEnum.Cards or VariableTypeEnum.Cell)
                checks.Add(new(CheckSeverityEnum.Tip, $"{name}: {changed.Name} holds {(changed.Type == VariableTypeEnum.Cards ? "cards" : "a cell")}, so no effect plays when it changes. Show it with Show Animation."));
            else if (changed.Scope != VariableScopeEnum.Game && !changed.Visibility.Audiences.Contains(AudienceEnum.All))
                checks.Add(new(CheckSeverityEnum.Tip, $"{name}: not everybody may see {changed.Name}, but everybody sees the effect when it changes (without the number)."));
    }

    /// <summary>The effects a setting may mean, its own ones by what they are made of.</summary>
    private static List<EffectKind> EffectsOf(Context c, string effect)
    {
        var names = PickedValue.IsName(effect) ? new() { effect } : effect.Contains('{') ? new List<string>()
            : Expression.NamesGiven(PickedValue.WithoutBraces(effect), c.Schema, c.FormulaNames, words: c.Words).ToList();
        return names.Select(n => EffectCatalog.Kind(GameEffects.Find(c.Game.Effects, n)?.Effect.Looks ?? n)).OfType<EffectKind>().Distinct().ToList();
    }

    /// <summary>Where an effect comes from or goes to: cards, cells or players.</summary>
    private static void CheckSpots(Context c, string name, string label, string value, List<GameCheck> checks)
    {
        foreach (var part in PickCells.Parts(value))
        {
            if (string.Equals(part, "me", StringComparison.OrdinalIgnoreCase) || c.Game.Players.Any(p => Names.OneName.SameWords(p.Role, part))) continue;
            if (int.TryParse(part, out var number))
            {
                if (number < 0 ? c.Game.Players.All(p => p.Id != number) : number >= c.CellCount)
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{label}\" has {number}, which is no cell of the board and no player."));
                else if (number >= 0) c.ReferencedCells.Add(number);
                continue;
            }

            var before = checks.Count(x => x.Severity == CheckSeverityEnum.Error);
            CheckFormula(c, name, part, checks, listPlace: true, chance: true);
            if (checks.Count(x => x.Severity == CheckSeverityEnum.Error) > before) continue;
            var gives = Expression.TypeOf(part, c.Schema, c.FormulaNames, words: c.Words);
            var one = gives.Kind == FormulaKind.List ? gives.Item ?? FormulaType.Unknown : gives;
            if (one.Kind is not (FormulaKind.Unknown or FormulaKind.Card or FormulaKind.Cell or FormulaKind.Player or FormulaKind.Number))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{label}\" takes cards, cells or players, and {part} gives {gives.Words}.", c.PlaceOf(part)));
        }
    }
}

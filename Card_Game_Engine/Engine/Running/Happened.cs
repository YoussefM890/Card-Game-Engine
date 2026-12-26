using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// What started a rule (v0.51): the cards that moved (Card Moved) and whose variable changed (the Variable trigger).
/// The rule's steps and its inner rules read them as the words <c>moved</c> and <c>changed</c>. Null parts: that
/// trigger didn't start it. Never changed once made, so copies of a run share it.
/// </summary>
public sealed record Happened
{
    /// <summary>The cards that moved, in the order they lie in their cells; null when Card Moved didn't start the rule.</summary>
    public IReadOnlyList<Card>? Moved { get; init; }

    /// <summary>The player whose variable changed (player variables).</summary>
    public int? ChangedPlayer { get; init; }

    /// <summary>The side whose variable changed (side variables).</summary>
    public int? ChangedTeam { get; init; }

    /// <summary>The id of the card whose variable changed (card variables, v0.51 layer 1b).</summary>
    public int? ChangedCard { get; init; }

    public bool HasChanged => ChangedPlayer != null || ChangedTeam != null || ChangedCard != null;

    /// <summary>This, with what it doesn't say taken from <paramref name="outer"/> (an inner rule inherits its rule's).</summary>
    public Happened Over(Happened? outer) => outer == null ? this : this with
    {
        Moved = Moved ?? outer.Moved,
        ChangedPlayer = HasChanged ? ChangedPlayer : outer.ChangedPlayer,
        ChangedTeam = HasChanged ? ChangedTeam : outer.ChangedTeam,
        ChangedCard = HasChanged ? ChangedCard : outer.ChangedCard,
    };

    /// <summary>Two occasions of one rule (each player whose Score changed) are told apart by this.</summary>
    public string Key => string.Join(",", (Moved ?? Array.Empty<Card>()).Select(c => c.Id)) + $"|{ChangedPlayer}|{ChangedTeam}|{ChangedCard}";

    /// <summary>Several triggers of one rule matched at once (they are OR-ed): one occasion per changed owner, each with every moved card.</summary>
    public static List<Happened> Merge(IReadOnlyList<Happened> occasions)
    {
        if (occasions.Count <= 1) return occasions.ToList();
        var moved = occasions.Where(o => o.Moved != null).SelectMany(o => o.Moved!).DistinctBy(c => c.Id).ToList();
        var owners = occasions.Where(o => o.HasChanged).Select(o => (o.ChangedPlayer, o.ChangedTeam, o.ChangedCard)).Distinct().ToList();
        var anyMoved = occasions.Any(o => o.Moved != null);
        if (owners.Count == 0) return new() { new Happened { Moved = anyMoved ? moved : null } };
        return owners.Select(o => new Happened
        {
            Moved = anyMoved ? moved : null, ChangedPlayer = o.ChangedPlayer, ChangedTeam = o.ChangedTeam, ChangedCard = o.ChangedCard,
        }).ToList();
    }
}

/// <summary>
/// The words a trigger gives the rule it starts (v0.51), e.g. moved for Card Moved: shown in the builder under the
/// trigger, in the formula words, and known to the checker. A trigger that gives words says what happened each time
/// it matches through <see cref="IGivesWhatHappened"/>.
/// </summary>
/// <param name="Example">One formula with it (v0.51 layer 2: the Formula words page and the line under the trigger).</param>
public sealed record GivenWord(string Word, string Note, string Example = "");

/// <summary>
/// A trigger that tells what happened when it matches (v0.51): one occasion per time the rule should run (the
/// Variable trigger: once per player whose value changed). Empty: it doesn't match.
/// </summary>
public interface IGivesWhatHappened
{
    IReadOnlyList<Happened> Occasions(Trigger trigger, TriggerContext context);
}

/// <summary>
/// The words a rule's formulas may read (v0.51), for the checker and the list as you type: moved, and what changed
/// is (a player, a side or a card). Worked out from the rule's triggers and those of the rules it is inside.
/// </summary>
public sealed record RuleWords(bool Moved, FormulaType? Changed)
{
    public static readonly RuleWords None = new(false, null);

    /// <summary>
    /// v0.54: someone acts in this rule (a button or player action, or Card Moved started it or the rule it is inside),
    /// so "me" means that player. Not a word of its own: where it is false, "me" means nobody in the rule's conditions.
    /// </summary>
    public bool Acts { get; init; }

    /// <summary>
    /// What a rule's formulas may read: what its own triggers give, with what the rule it is inside gives. Card
    /// Moved gives moved; a Variable trigger on a player's, a side's or a card's variable, On change or Whenever it
    /// changes, gives changed as that player, side or card.
    /// </summary>
    public static RuleWords Of(IEnumerable<Trigger>? triggers, IEnumerable<Card_Game_Engine.Engine.Variables.VariableDefinition>? variables,
        RuleWords? outer = null)
    {
        var moved = outer?.Moved ?? false;
        var acts = outer?.Acts ?? false;
        FormulaType? changed = null;
        foreach (var trigger in triggers ?? Enumerable.Empty<Trigger>())
        {
            if (trigger.Id < 0) acts = true; // a button or a player action
            if (trigger.Id == (int)Card_Game_Engine.Models.Global.Enums.TriggerEnum.CardMoved) moved = acts = true;
            if (trigger.Id == (int)Card_Game_Engine.Models.Global.Enums.TriggerEnum.SeatChanges) acts = true; // v0.58: the seat's player is me
            if (trigger.Id == (int)Card_Game_Engine.Models.Global.Enums.TriggerEnum.TimerEnds) acts = true; // v0.60: the player it ran for is me
            if (trigger.Id == (int)Card_Game_Engine.Models.Global.Enums.TriggerEnum.TimeLeft) acts = true; // v0.60: the player it runs for is me
            if (trigger.Id != (int)Card_Game_Engine.Models.Global.Enums.TriggerEnum.Variable) continue;
            string? Value(Card_Game_Engine.Models.Global.Enums.TriggerParameterEnum id) =>
                trigger.Parameters?.FirstOrDefault(p => p.Id == (int)id)?.Value?.Trim();
            if (Value(Card_Game_Engine.Models.Global.Enums.TriggerParameterEnum.TriggerBehavior) ==
                ((int)Card_Game_Engine.Models.Global.Enums.ParameterOptions.TriggerOptions.TriggerBehaviourOptionEnum.Continuous).ToString())
                continue;
            var def = (variables ?? Enumerable.Empty<Card_Game_Engine.Engine.Variables.VariableDefinition>())
                .FirstOrDefault(v => v.Id.ToString() == Value(Card_Game_Engine.Models.Global.Enums.TriggerParameterEnum.Variable));
            var type = def?.Scope switch
            {
                Card_Game_Engine.Engine.Variables.VariableScopeEnum.Player => FormulaType.Player,
                Card_Game_Engine.Engine.Variables.VariableScopeEnum.Team => FormulaType.Team,
                Card_Game_Engine.Engine.Variables.VariableScopeEnum.Card => FormulaType.Card,
                _ => null,
            };
            if (type == null) continue;
            // Two such triggers on a player's and a side's variable: either may start it
            changed = changed == null || changed == type ? type : FormulaType.Unknown;
        }

        return new RuleWords(moved, changed ?? outer?.Changed) { Acts = acts };
    }

    /// <summary>The words as the builder sends them ("moved", "changed:player", "changed:team", "changed:card"); null: not known.</summary>
    public static RuleWords? Parse(IEnumerable<string>? words)
    {
        if (words == null) return null;
        var list = words.Select(w => w.Trim().ToLowerInvariant()).ToList();
        FormulaType? changed = list.Contains("changed:player") ? FormulaType.Player
            : list.Contains("changed:team") ? FormulaType.Team
            : list.Contains("changed:card") ? FormulaType.Card
            : list.Contains("changed") ? FormulaType.Unknown : null;
        return new RuleWords(list.Contains("moved"), changed) { Acts = list.Contains("acts") || list.Contains("moved") };
    }

    /// <summary>The words as names (for the list as you type): moved, changed.</summary>
    public IEnumerable<string> Names()
    {
        if (Moved) yield return "moved";
        if (Changed != null) yield return "changed";
    }
}

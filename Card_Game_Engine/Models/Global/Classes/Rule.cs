namespace Card_Game_Engine.Models.Global.Classes;

public class Rule
{
    /// <summary>
    /// A number of its own among the game's rules (inner rules included), for a variant to say which one it changes (v0.43). The engine
    /// never reads it; a game without variants needs none.
    /// </summary>
    public int? Id { get; set; }

    /// <summary>
    /// "For each row" (v0.45): the name of a table. When the game is loaded this part is written once for every
    /// row, with the row's values where it names a column ([Hand]). See Engine/Tables/TableOpening.
    /// </summary>
    public string? Each { get; set; }

    /// <summary>
    /// Set on the copies of one "for each row" rule: with Finish first on, the copies that fire together run as
    /// one group (all rows, then the other rules react once).
    /// </summary>
    public string? Family { get; set; }

    public List<Trigger> Triggers { get; set; }
    public List<Action> Actions { get; set; }
    public List<Rule> Rules { get; set; }

    /// <summary>What the rule is for, written by the creator or the AI. Not used by the engine.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// "Finish this rule before others react": while this rule's actions (and its inner rules') run, no other rule
    /// is checked; then triggers are checked once, on the whole rule's result. Off: other rules may react after
    /// each single action (they see the rule half-done).
    /// </summary>
    public bool FinishFirst { get; set; }

    public override string ToString()
    {
        var triggers = string.Join(", ", Triggers.Select(t => t.ToString()));
        var actions = string.Join(", ", Actions.Select(a => a.ToString()));
        var rules = string.Join(", ", Rules.Select(r => r.ToString()));

        return $"Triggers: [{triggers}], Actions: [{actions}], Rules: [{rules}]";
    }
}
using System.Text.Json.Serialization;

namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>
/// A rule: its triggers (when) and one ordered list of items (v0.52): actions, inner rules and "for each row" blocks,
/// run top to bottom (see <see cref="Action"/>). An inner rule is a Rule too.
/// </summary>
public class Rule : IJsonOnDeserialized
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

    /// <summary>v0.52: what the rule calls its row ("as": "seat": seat.Hand). Empty: "row". See <see cref="Action.As"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? As { get; set; }

    /// <summary>
    /// Set on the copies of one "for each row" rule: with Finish first on, the copies that fire together run as
    /// one group (all rows, then the other rules react once).
    /// </summary>
    public string? Family { get; set; }

    /// <summary>
    /// v0.54: on a copy made for a row, which row it is ("South"), for saying which one ran; never read by the rules.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RowLabel { get; set; }

    public List<Trigger> Triggers { get; set; } = new();

    /// <summary>The rule's list, in order: actions, inner rules ({"rule": ...}) and blocks.</summary>
    public List<Action> Actions { get; set; } = new();

    /// <summary>
    /// Before v0.52 a rule's inner rules were a list of their own, decided when the rule fired and run after all its
    /// actions. Only read: they are put at the end of <see cref="Actions"/> (<see cref="OnDeserialized"/>).
    /// </summary>
    [JsonPropertyName("rules")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Rule>? OldRules { get; set; }

    /// <summary>
    /// v0.52, an inner rule only: "Otherwise": checked only when the inner rule just above it (and the ones above
    /// that it is "otherwise" to) did not run. With no trigger it is the plain "otherwise"; with one, "otherwise
    /// when". Either/or written as two inner rules needs it now that each is checked when it is reached.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Otherwise { get; set; }

    /// <summary>What the rule is for, written by the creator or the AI. Not used by the engine.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// v0.54: the rule's name in code (one word), when it is not the one worked out from its description (see
    /// Engine/Code). Never shown to people; left out of the file when empty.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }

    /// <summary>
    /// "Finish this rule before others react": while this rule's actions (and its inner rules') run, no other rule
    /// is checked; then triggers are checked once, on the whole rule's result. Off: other rules may react after
    /// each single action (they see the rule half-done).
    /// </summary>
    public bool FinishFirst { get; set; }

    /// <summary>The inner rules of this rule's list, in order (inside its blocks too, not inside other inner rules).</summary>
    [JsonIgnore]
    public IEnumerable<Rule> InnerRules => RuleItems.InnerRules(Actions);

    /// <summary>This rule's actions in order (inside its blocks too, not inside its inner rules).</summary>
    [JsonIgnore]
    public IEnumerable<Action> Steps => RuleItems.Steps(Actions);

    /// <summary>
    /// v0.52: an older file's shape read into the one list: its separate inner rules at the end, and an action or inner
    /// rule with "each" as a block holding it. Runs for every rule read from JSON, so every reader agrees.
    /// </summary>
    public void OnDeserialized()
    {
        Triggers ??= new();
        Actions = RuleItems.Upgrade(Actions ?? new());
        if (OldRules is { Count: > 0 })
            Actions.AddRange(RuleItems.Upgrade(OldRules.Select(r => new Action { Rule = r }).ToList()));
        OldRules = null;
    }

    public override string ToString()
    {
        var triggers = string.Join(", ", Triggers.Select(t => t.ToString()));
        var actions = string.Join(", ", Actions.Select(a => a.ToString()));
        return $"Triggers: [{triggers}], Actions: [{actions}]";
    }
}
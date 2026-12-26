using System.Text.Json.Serialization;

namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>
/// One item of a rule's list of actions (v0.52: the list is run top to bottom and holds three kinds of item):
/// <list type="bullet">
/// <item>an action (a step): <see cref="Id"/> and <see cref="Parameters"/>;</item>
/// <item>an inner rule in its place (<see cref="Rule"/>): its condition is checked when it is reached, so it sees the
/// items above it, and its own list runs before the next item;</item>
/// <item>a "for each row" block (<see cref="Actions"/> with <see cref="Each"/>, the table, and an optional
/// <see cref="Where"/>): no trigger, it only says how many times its list runs, once per row. When the game is loaded
/// it is opened into one block per row (Each gone, row put in), see Engine/Tables/TableOpening.</item>
/// </list>
/// Older files (an action with "each", a rule's separate "rules") are read into this shape: <see cref="Rule.OnDeserialized"/>.
/// </summary>
public class Action
{
    /// <summary>Which step it is; <see cref="NothingChosen.Id"/> when the file says null (nothing chosen yet, v0.49). 0 on an inner rule or a block (no action has id 0).</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(StepIdConverter))]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int Id { get; set; }

    [JsonIgnore]
    public List<Parameter> Parameters { get; set; } = new List<Parameter>();

    /// <summary>The parameters as the file has them: an inner rule or a block writes none.</summary>
    [JsonPropertyName("parameters")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Parameter>? FileParameters
    {
        get => IsStep || Parameters.Count > 0 ? Parameters : null;
        set => Parameters = value ?? new List<Parameter>();
    }

    /// <summary>
    /// "For each row" (v0.45): the name of a table. On a block (v0.52) its list runs once for every row; when the game
    /// is loaded the block is written once for every row, with the row's values where it names a column. An older
    /// file's action with "each" is read as a block holding that action.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Each { get; set; }

    /// <summary>
    /// v0.52: what the block calls its row ("as": "lane": lane.Facing), so a block inside another "for each" names
    /// which row it means. Empty: "row". See Engine/Tables/TableOpening.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? As { get; set; }

    /// <summary>v0.52: an inner rule in its place in the list (written {"rule": {...}}).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Rule? Rule { get; set; }

    /// <summary>v0.52: a block's own list of items (null on an action and an inner rule).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<Action>? Actions { get; set; }

    /// <summary>v0.52: a block's "where": a yes/no formula checked for each row when that row's turn comes (empty: every row).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Where { get; set; }

    /// <summary>
    /// v0.56: "at the same time": on a block, its steps play together on the board (all its rows' too) instead of one after
    /// the other. Only the playing: the rules run in the same order. A block without <see cref="Each"/> is a plain
    /// "at the same time" block, its list run once.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? AtOnce { get; set; }

    /// <summary>Set on the copies of one block when it is opened (one per row); never read by the engine.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Family { get; set; }

    /// <summary>
    /// v0.53: on the copy of an opened block, which row it is ("For each row of Seats as seat: South"), for the host's
    /// debugger; never read by the engine.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RowShown { get; set; }

    /// <summary>v0.54: on the copy of an opened block, only the row's name ("South"); see <see cref="Rule.RowLabel"/>.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RowLabel { get; set; }

    /// <summary>An action (a step), not an inner rule or a block.</summary>
    [JsonIgnore]
    public bool IsStep => Rule == null && Actions == null;

    /// <summary>A "for each row" block (before or after opening).</summary>
    [JsonIgnore]
    public bool IsBlock => Actions != null && Rule == null;


    public override bool Equals(object? obj)
    {
        if (obj is Action other)
        {
            return Id == other.Id && Parameters.SequenceEqual(other.Parameters) && ReferenceEquals(Rule, other.Rule) &&
                   ReferenceEquals(Actions, other.Actions) && Where == other.Where && AtOnce == other.AtOnce;
        }

        return false;
    }

    public override int GetHashCode()
    {
        int hash = Id;
        foreach (var parameter in Parameters)
        {
            hash = HashCode.Combine(hash, parameter);
        }

        return hash;
    }

    public override string ToString()
    {
        var parameters = string.Join(", ", Parameters.Select(p => p.ToString()));
        return $"Action Id: {Id}, Parameters: [{parameters}]";
    }
}
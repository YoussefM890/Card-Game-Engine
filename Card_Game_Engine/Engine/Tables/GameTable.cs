using System.Text.Json;
using System.Text.Json.Serialization;

namespace Card_Game_Engine.Engine.Tables;

/// <summary>What a column of a table holds. A list type holds several in one cell ("16, 18, 30").</summary>
public enum ColumnTypeEnum
{
    Number,
    YesNo,
    Text,
    Player,
    Players,
    Team,
    Cell,
    Cells,

    /// <summary>One of the choices of a Choice variable or of a card's Rank or Suit (<see cref="TableColumn.Of"/>).</summary>
    Choice,

    /// <summary>
    /// v0.53: a variable's name (Damage_Left), of the kind the column says (<see cref="TableColumn.Of"/>: "player
    /// number"). A step's Variable box may read it (Add To lane.Damage); elsewhere it is the variable's value
    /// (see <see cref="VariableColumns"/>).
    /// </summary>
    Variable,
}

/// <summary>One column of a table: a name, a type, and optionally one formula for every row.</summary>
public class TableColumn
{
    public string Name { get; set; } = "";

    /// <summary>
    /// v0.49: made by "Create automatically" and not looked at yet: the checker warns until the person approves it.
    /// The engine ignores it when playing; false is left out of the file (absent = as before v0.49).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MadeForYou { get; set; }

    /// <summary>number, yesNo, text, player, players, team, cell, cells, choice or variable (see <see cref="ColumnTypeEnum"/>).</summary>
    public string Type { get; set; } = "number";

    /// <summary>
    /// A choice column: the Choice variable (or Rank, Suit) whose choices it holds. v0.53: a variable column: the
    /// kind of variable its cells name, whose and what it holds ("player number", see <see cref="VariableKind"/>).
    /// </summary>
    public string? Of { get; set; }

    /// <summary>
    /// A formula column: every row's value, unless the row gives its own. It may name the row's other columns
    /// (row.Hand) and anything a formula can read. Worked out each time it is read, never stored.
    /// </summary>
    public string? Formula { get; set; }

    /// <summary>The type as the engine reads it (null: not a type).</summary>
    [JsonIgnore]
    public ColumnTypeEnum? Kind => Type?.Trim().ToLowerInvariant() switch
    {
        "number" => ColumnTypeEnum.Number,
        "yesno" or "yes/no" or "boolean" => ColumnTypeEnum.YesNo,
        "text" => ColumnTypeEnum.Text,
        "player" => ColumnTypeEnum.Player,
        "players" => ColumnTypeEnum.Players,
        "team" => ColumnTypeEnum.Team,
        "cell" => ColumnTypeEnum.Cell,
        "cells" => ColumnTypeEnum.Cells,
        "choice" => ColumnTypeEnum.Choice,
        "variable" => ColumnTypeEnum.Variable,
        _ => null,
    };

    [JsonIgnore]
    public bool IsList => Kind is ColumnTypeEnum.Cells or ColumnTypeEnum.Players;
}

/// <summary>
/// One row of a table, written flat: { "id": 1, "Player": "South", "Hand": 43 }. A cell is a fixed value, a
/// variable or a formula, as text; a missing or empty cell is empty.
/// </summary>
public class TableRow
{
    /// <summary>A number of its own among the table's rows, for a variant to say which one it changes.</summary>
    public int? Id { get; set; }

    /// <summary>The row's cells by column name, as written.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Cells { get; set; }

    /// <summary>A cell's text (null: empty or not there). A list written as a JSON list reads as "16, 18".</summary>
    public string? Text(string column)
    {
        if (Cells == null) return null;
        var found = Cells.FirstOrDefault(c => string.Equals(c.Key.Trim(), column.Trim(), StringComparison.OrdinalIgnoreCase));
        if (found.Key == null) return null;
        var text = AsText(found.Value);
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static string? AsText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetRawText(),
        JsonValueKind.True => "yes",
        JsonValueKind.False => "no",
        JsonValueKind.Array => string.Join(", ", value.EnumerateArray().Select(AsText).Where(t => !string.IsNullOrWhiteSpace(t))),
        _ => null,
    };
}

/// <summary>
/// A table of the game's own (v0.45): rows that tie things together (a player, their hand, their spot; a suit and
/// its pile; a bid and its points). Rules never change a table: what changes is the variable a cell points at.
/// The engine already has three tables of this kind (the players, the teams and the cards, whose columns are the
/// per-player, per-team and card variables), and a table reads the same way in formulas: me.Hand,
/// South.Hand, max(tables.Seats.Power). See <see cref="GameTables"/> for reading and <see cref="TableOpening"/> for
/// "for each row".
/// </summary>
public class GameTable
{
    /// <summary>A number of its own among the game's tables, for a variant to say which one it changes.</summary>
    public int? Id { get; set; }

    public string Name { get; set; } = "";

    /// <summary>
    /// v0.49: made by "Create automatically" and not looked at yet: the checker warns until the person approves it.
    /// The engine ignores it when playing; false is left out of the file (absent = as before v0.49).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MadeForYou { get; set; }

    /// <summary>Optional: the column a row is found by (me.Hand finds the row whose key is me).</summary>
    public string? Key { get; set; }

    public List<TableColumn> Columns { get; set; } = new();
    public List<TableRow> Rows { get; set; } = new();

    public TableColumn? Column(string? name) =>
        name == null ? null : Columns.FirstOrDefault(c => string.Equals(c.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));

    [JsonIgnore]
    public TableColumn? KeyColumn => string.IsNullOrWhiteSpace(Key) ? null : Column(Key);

    /// <summary>What a row's cell says: the row's own text, else the column's formula (null: empty).</summary>
    public string? CellText(int row, TableColumn column) =>
        row < 0 || row >= Rows.Count ? null : Rows[row].Text(column.Name) ?? (string.IsNullOrWhiteSpace(column.Formula) ? null : column.Formula.Trim());
}

/// <summary>
/// A list of cells, players or teams in a game file that may also be a formula: [43, "me.Hand"]. The
/// numbers are the list itself, so everything that reads the list as numbers still does; what is written as text
/// is kept beside them until "for each row" puts the row's values in (<see cref="TableOpening"/>).
/// </summary>
[JsonConverter(typeof(RefListConverter))]
public class RefList : List<int>
{
    public RefList()
    {
    }

    public RefList(IEnumerable<int> numbers) : base(numbers)
    {
    }

    /// <summary>The parts written as text that are not numbers ("me.Hand").</summary>
    public List<string> Texts { get; } = new();
}

public class RefListConverter : JsonConverter<RefList>
{
    public override RefList Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var list = new RefList();
        if (reader.TokenType == JsonTokenType.Null) return list;
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            Add(list, ref reader); // one value written without a list: "cells": "me.Hand" or "cells": 43
            return list;
        }

        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray) Add(list, ref reader);
        return list;
    }

    private static void Add(RefList list, ref Utf8JsonReader reader)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                list.Add(reader.TryGetInt32(out var n) ? n : (int)Math.Round(reader.GetDouble()));
                break;
            case JsonTokenType.String:
                foreach (var part in Picks.PickCells.Parts(reader.GetString() ?? ""))
                {
                    if (int.TryParse(part, out var number)) list.Add(number);
                    else list.Texts.Add(part);
                }

                break;
            default:
                reader.Skip();
                break;
        }
    }

    public override void Write(Utf8JsonWriter writer, RefList value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        foreach (var number in value) writer.WriteNumberValue(number);
        foreach (var text in value.Texts) writer.WriteStringValue(text);
        writer.WriteEndArray();
    }
}

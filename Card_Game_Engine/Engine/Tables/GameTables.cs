using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Tables;

/// <summary>A row of a table that unqualified column names mean (a formula column being worked out).</summary>
public sealed record TableRowRef(GameTable Table, int Index);

/// <summary>
/// A loaded game's tables as formulas read them. A cell is worked out each time it is read and never stored, so
/// it always shows what its variables hold now.
/// - me.Hand, South.Hand, game.Turn.Hand: the row found by the table's key column (a player's or side's);
/// - tables.Seats.at(1).Hand: the second row;
/// - tables.Seats.Hand: every row's (cards(tables.Seats.Hand), max(tables.Seats.Power));
/// - row.Hand: the row a part "for each row" (or a formula column) is at.
/// </summary>
public sealed class GameTables
{
    private const int Deepest = 24;

    [ThreadStatic] private static int _depth;

    private static readonly VariableDefinition PlayerValue = new() { Name = "Player", Type = VariableTypeEnum.Player };

    private readonly Room _room;

    public GameTables(List<GameTable>? tables, Room room)
    {
        All = tables ?? new();
        _room = room;
    }

    public List<GameTable> All { get; }

    /// <summary>v0.61: the columns of the tables found by cells (cell(5).Owner): asked of a cell, such a name is the table's.</summary>
    public static IReadOnlySet<string> ColumnsOfCells(IEnumerable<GameTable> tables) =>
        tables.Where(t => t.KeyColumn?.Kind is ColumnTypeEnum.Cell or ColumnTypeEnum.Cells).SelectMany(t => t.Columns)
            .Select(c => c.Name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private HashSet<string>? _columnNames;

    /// <summary>
    /// v0.49: whether some table has a column of this name (case ignored): asked each time a card, player or side
    /// variable is read, so it is a lookup, not a walk over the tables (a game's tables don't change while playing).
    /// </summary>
    public bool HasColumn(string name) =>
        All.Count > 0 && (_columnNames ??= All.SelectMany(t => t.Columns).Select(c => c.Name.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase)).Contains(name.Trim());

    /// <summary>
    /// The column a name means: "Seats.Hand", or "Hand" when one table has it (the row's own table first).
    /// Null: no table has it. For a name two tables share, the first such table.
    /// </summary>
    public (GameTable Table, TableColumn Column)? Find(string name, GameTable? first = null)
    {
        if (All.Count == 0) return null;
        name = name.Trim();
        var dot = name.IndexOf('.');
        if (dot > 0 && All.FirstOrDefault(t => string.Equals(t.Name.Trim(), name[..dot].Trim(), StringComparison.OrdinalIgnoreCase)) is { } named)
            return named.Column(name[(dot + 1)..]) is { } column ? (named, column) : null;
        if (first?.Column(name) is { } own) return (first, own);
        var found = All.Where(t => t.Column(name) != null).ToList();
        return found.Count switch
        {
            0 => null,
            1 => (found[0], found[0].Column(name)!),
            _ => (found[0], found[0].Column(name)!), // (only for a hint: tables.T.X always says which)
        };
    }

    /// <summary>The row whose key is that player, team, cell, number or text.</summary>
    public int Row(GameTable table, string owner, ExpressionContext context)
    {
        owner = owner.Trim();
        if (table.KeyColumn is not { } key)
            throw new ExpressionException($"{table.Name} has no key column, so a row is read by its place, e.g. tables.{table.Name.Trim()}.at(0), not by \"{owner}\".");

        var wanted = Wanted(key, owner, context);
        if (key.Kind is ColumnTypeEnum.Cell or ColumnTypeEnum.Cells && CellRows(table, key) is { } rows)
        {
            if (wanted.Number is { } at && rows.TryGetValue(at, out var known)) return known;
        }
        else
        for (var row = 0; row < table.Rows.Count; row++)
        {
            foreach (var value in Cell(table, key, row, context))
            {
                var same = key.Kind is ColumnTypeEnum.Number or ColumnTypeEnum.Cell or ColumnTypeEnum.Cells or ColumnTypeEnum.YesNo
                    ? value.AsNumber() == wanted.AsNumber()
                    : string.Equals(value.ToString(), wanted.ToString(), StringComparison.OrdinalIgnoreCase);
                if (same) return row;
            }
        }

        // (asked by a variable that holds nothing yet, e.g. game.Turn.Hand before anyone has the turn)
        if (string.IsNullOrWhiteSpace(wanted.ToString()))
            throw new NothingYetException($"\"{owner}\" holds nothing yet, so it names no row of {table.Name}.");
        throw new ExpressionException($"No row of {table.Name} has {key.Name} = {Shown(key, wanted)}.");
    }

    private readonly System.Collections.Concurrent.ConcurrentDictionary<GameTable, Dictionary<double, int>?> _cellRows = new();

    /// <summary>
    /// v0.61: the row of each cell in a key column that only holds written cells, so cell(24).Column needn't look through every
    /// row (a game's tables don't change while playing). Null: some have to be worked out each time.
    /// </summary>
    private Dictionary<double, int>? CellRows(GameTable table, TableColumn key)
    {
        if (_cellRows.TryGetValue(table, out var known)) return known;
        Dictionary<double, int>? rows = new();
        for (var row = 0; row < table.Rows.Count && rows != null; row++)
        {
            if (table.CellText(row, key) is not { } text) continue;
            foreach (var part in TableCells.Parts(key, text))
            {
                if (TableCells.WholeNumber(part) is not { } cell)
                {
                    rows = null;
                    break;
                }

                rows.TryAdd(cell, row);
            }
        }

        return _cellRows[table] = rows;
    }

    private string Shown(TableColumn key, ExprValue value) =>
        key.Kind is ColumnTypeEnum.Player or ColumnTypeEnum.Players
            ? TableCells.PlayerOf(value.ToString(), _room.Players)?.Role ?? value.ToString()
            : value.ToString();

    /// <summary>What an owner means, as a value of the key column's kind.</summary>
    private ExprValue Wanted(TableColumn key, string owner, ExpressionContext context)
    {
        ExprValue Read()
        {
            if (string.Equals(owner, "me", StringComparison.OrdinalIgnoreCase))
                return ExprValue.OfText((context.Me ?? throw new ExpressionException("\"me\" has no meaning here (nobody acted).")).ToString());
            if (string.Equals(owner, "here", StringComparison.OrdinalIgnoreCase))
                return ExprValue.Of(context.Cell ?? throw new ExpressionException("\"here\" only has a meaning where a cell is being checked."));
            if (double.TryParse(owner, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number))
                return ExprValue.Of(number);
            return ExprValue.OfText(owner);
        }

        var value = Read();
        switch (key.Kind)
        {
            case ColumnTypeEnum.Player or ColumnTypeEnum.Players:
                return ExprValue.OfText((TableCells.PlayerOf(value.ToString(), _room.Players)
                                         ?? throw new ExpressionException($"\"{owner}\" is not a player.")).Id.ToString());
            case ColumnTypeEnum.Team:
            {
                // "me" and a player mean that player's team
                var team = TableCells.TeamOf(value.ToString(), _room.Teams.Where(t => !t.Solo))
                           ?? (TableCells.PlayerOf(value.ToString(), _room.Players) is { } player && _room.GetTeamOf(player.Id) is { } id
                               ? _room.Teams.FirstOrDefault(t => t.Id == id)
                               : null);
                return ExprValue.OfText(team?.Name ?? throw new ExpressionException($"\"{owner}\" is not a team."));
            }
            default:
                return value;
        }
    }

    /// <summary>A cell's values as its column's type says: none when empty, several only in a list column.</summary>
    public List<ExprValue> Cell(GameTable table, TableColumn column, int row, ExpressionContext context)
    {
        if (table.CellText(row, column) is not { } text) return new();
        if (++_depth > Deepest)
        {
            _depth = 0;
            throw new ExpressionException($"{table.Name}: column {column.Name} needs itself to be worked out (columns that need " +
                                          "each other in a circle). Let a rule set a variable and point one of them at it.");
        }

        try
        {
            var inRow = context.WithRow(new TableRowRef(table, row));
            return TableCells.Parts(column, text).SelectMany(part => Values(table, column, part, inRow)).ToList();
        }
        finally
        {
            if (_depth > 0) _depth--;
        }
    }

    private IEnumerable<ExprValue> Values(GameTable table, TableColumn column, string part, ExpressionContext context)
    {
        string Where() => $"{table.Name}, column {column.Name}";
        switch (column.Kind)
        {
            case ColumnTypeEnum.Number:
                yield return ExprValue.Of(Expression.Evaluate(part, context).AsNumber());
                break;
            case ColumnTypeEnum.YesNo:
                yield return ExprValue.Of(Expression.Evaluate(part, context).AsBool());
                break;
            case ColumnTypeEnum.Text:
                yield return ExprValue.OfText(ShowMessageAction.Fill(part, context));
                break;
            case ColumnTypeEnum.Cell or ColumnTypeEnum.Cells:
                if (TableCells.WholeNumber(part) is { } cell) yield return ExprValue.OfCell(cell);
                else
                    foreach (var value in Expression.EvaluateMany(part, context))
                        yield return ExprValue.OfCell((int)Math.Round(value.AsNumber()));
                break;
            case ColumnTypeEnum.Player or ColumnTypeEnum.Players:
                if (TableCells.PlayerOf(part, _room.Players) is { } player)
                {
                    yield return ExprValue.OfVariable(PlayerValue, player.Id.ToString());
                    break;
                }

                foreach (var value in Expression.EvaluateMany(part, context))
                {
                    if (value.ToString() is not { Length: > 0 } text) continue; // a Player variable holding nobody
                    yield return ExprValue.OfVariable(PlayerValue, (TableCells.PlayerOf(text, _room.Players)
                        ?? throw new ExpressionException($"{Where()}: \"{text}\" is not a player.")).Id.ToString());
                }

                break;
            case ColumnTypeEnum.Team:
            {
                var name = TableCells.TeamOf(part, _room.Teams)?.Name
                           ?? TableCells.TeamOf(Expression.Evaluate(part, context).ToString(), _room.Teams)?.Name
                           ?? throw new ExpressionException($"{Where()}: \"{part}\" is not a team.");
                yield return ExprValue.OfTeam(name);
                break;
            }
            case ColumnTypeEnum.Choice:
            {
                var of = (column.Of ?? "").Trim();
                var def = _room.Variables.FirstOrDefault(v => v.Type == VariableTypeEnum.Enum && string.Equals(v.Name, of, StringComparison.OrdinalIgnoreCase))
                          ?? _room.Columns.Find(of)
                          ?? throw new ExpressionException($"{Where()}: a choice column says whose choices it holds (\"of\": a Choice variable, Rank or Suit).");
                string stored;
                try
                {
                    stored = Expression.ValueFor(def, part, context);
                }
                catch (ArgumentException e)
                {
                    throw new ExpressionException($"{Where()}: {e.Message}");
                }

                yield return ExprValue.OfVariable(def, stored);
                break;
            }
            case ColumnTypeEnum.Variable:
            {
                // v0.53: the variable the cell names (written as its name, never worked out)
                var def = VariableColumns.Named(part, _room.Variables)
                          ?? throw new ExpressionException($"{Where()}: \"{part}\" is not a variable of the game.");
                if (VariableColumns.KindOf(column) is not { } kind)
                    throw new ExpressionException($"{Where()}: a variable column says which kind of variable it holds (\"of\": {VariableKind.Known}).");
                if (!kind.Fits(def))
                    throw new ExpressionException($"{Where()}: {def.Name.Trim()} is {VariableKind.Of(def).Words}, and the column holds {kind.Words} variables.");
                yield return VariableColumns.Read(def, context);
                break;
            }
            default:
                throw new ExpressionException($"{Where()}: \"{column.Type}\" is not a column type.");
        }
    }
}

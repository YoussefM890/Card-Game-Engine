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
/// - [Hand:me], [Hand:South], [Hand:Turn]: the row found by the table's key column;
/// - [Hand:#2]: the second row;
/// - [Hand] where a list goes (cards([Hand]), Move Cards to [Hand], max([Power])): every row's;
/// - [Hand:all]: every row's, said outright (in a formula column, [Hand] alone is the row being worked out);
/// - [Seats.Hand]: the same with the table's name, for a column name two tables share.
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
    /// Null: no table has it. A name two tables share must say which.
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
            _ => throw new ExpressionException($"[{name}] is a column of {string.Join(" and ", found.Select(t => t.Name))}: " +
                                               $"say which, e.g. [{found[0].Name}.{name}]."),
        };
    }

    /// <summary>One cell's value. <paramref name="owner"/> names the row (null: the row being worked out).</summary>
    public ExprValue Single(GameTable table, TableColumn column, string? owner, ExpressionContext context)
    {
        var what = $"[{column.Name}{(owner == null ? "" : ":" + owner)}]";
        if (IsAll(owner))
        {
            var every = Many(table, column, owner, context);
            return every.Count == 1
                ? every[0]
                : throw new ExpressionException($"{what} is every row's {column.Name} ({every.Count} values): use it where a list goes, e.g. count({what}).");
        }

        int row;
        if (owner != null) row = Row(table, owner, context);
        else if (context.Row is { } current && ReferenceEquals(current.Table, table)) row = current.Index;
        else
            throw new ExpressionException($"{what} is a column of {table.Name}: say which row, e.g. " +
                                          (table.KeyColumn != null ? $"[{column.Name}:me] or " : "") + $"[{column.Name}:#1].");

        var values = Cell(table, column, row, context);
        if (values.Count == 1) return values[0];
        throw new ExpressionException(values.Count == 0
            ? $"{what}: that cell of {table.Name} is empty."
            : $"{what} holds {values.Count} values: use it where a list goes, e.g. cards({what}).");
    }

    /// <summary>The values a column gives where a list goes: one row's, or every row's (empty cells give none).</summary>
    public List<ExprValue> Many(GameTable table, TableColumn column, string? owner, ExpressionContext context)
    {
        // [Hand:all]: every row's, also where [Hand] alone would mean the row being worked out
        if (IsAll(owner)) return Enumerable.Range(0, table.Rows.Count).SelectMany(row => Cell(table, column, row, context)).ToList();
        if (owner != null) return Cell(table, column, Row(table, owner, context), context);
        if (context.Row is { } current && ReferenceEquals(current.Table, table)) return Cell(table, column, current.Index, context);
        return Enumerable.Range(0, table.Rows.Count).SelectMany(row => Cell(table, column, row, context)).ToList();
    }

    private static bool IsAll(string? owner) => string.Equals(owner?.Trim(), "all", StringComparison.OrdinalIgnoreCase);

    /// <summary>The row an owner names: "#2", or the row whose key is that player, team, cell, number or text.</summary>
    public int Row(GameTable table, string owner, ExpressionContext context)
    {
        owner = owner.Trim();
        if (owner.StartsWith('#'))
        {
            if (int.TryParse(owner[1..], out var number) && number >= 1 && number <= table.Rows.Count) return number - 1;
            throw new ExpressionException($"{table.Name} has no row {owner} (it has {table.Rows.Count}).");
        }

        if (table.KeyColumn is not { } key)
            throw new ExpressionException($"{table.Name} has no key column, so a row is named by its number, e.g. #1, not \"{owner}\".");

        var wanted = Wanted(key, owner, context);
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

        // (asked by a variable that holds nothing yet, e.g. [Hand:Turn] before anyone has the turn)
        if (string.IsNullOrWhiteSpace(wanted.ToString()))
            throw new NothingYetException($"\"{owner}\" holds nothing yet, so it names no row of {table.Name}.");
        throw new ExpressionException($"No row of {table.Name} has {key.Name} = {Shown(key, wanted)}.");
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
            // A variable by its name, as [Score:Turn] names a Player variable; or another column ([Pile:Seats.Team:me])
            if (_room.Variables.Any(v => v.Scope == VariableScopeEnum.Game && string.Equals(v.Name, owner, StringComparison.OrdinalIgnoreCase)) ||
                Expression.NamesColumn(owner, context))
                return Expression.Evaluate($"[{owner}]", context);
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
            default:
                throw new ExpressionException($"{Where()}: \"{column.Type}\" is not a column type.");
        }
    }
}

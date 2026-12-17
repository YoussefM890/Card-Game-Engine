using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// The checks for a game's own tables (v0.45): names, types, every cell against its column's type (a fixed
/// value that can't be right is an error; one that is worked out is checked as a formula), columns that need
/// each other in a circle, and how a formula anywhere reads a column.
/// </summary>
public static partial class GameChecker
{
    /// <summary>Names a row can't have as a column: they mean something else in a row or after a colon.</summary>
    private static readonly string[] ReservedColumnNames = { "id", "remove", "after", "was", "me", "here" };

    private static readonly Regex BadName = new(@"[\[\]{}:.,#""]|^[+-]|^\d+$");

    private static void CheckTables(Context c, List<GameCheck> checks)
    {
        var tables = c.Game.Tables ?? new();
        if (tables.Count == 0) return;

        foreach (var twice in tables.GroupBy(t => t.Name.Trim().ToLowerInvariant()).Where(g => g.Count() > 1 && g.Key.Length > 0))
            checks.Add(new(CheckSeverityEnum.Error, $"Two tables are named \"{twice.First().Name.Trim()}\". Give each table a name of its own."));

        foreach (var table in tables)
        {
            var name = $"Table \"{table.Name.Trim()}\"";
            if (string.IsNullOrWhiteSpace(table.Name))
                checks.Add(new(CheckSeverityEnum.Error, "A table has no name. Give each table a short name (\"Seats\")."));
            else if (BadName.IsMatch(table.Name.Trim()))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: a table's name is letters, digits and spaces only."));
            if (table.Columns.Count == 0)
                checks.Add(new(CheckSeverityEnum.Error, $"{name} has no columns."));

            foreach (var column in table.Columns)
            {
                var plain = column.Name.Trim();
                if (plain.Length == 0)
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: a column has no name."));
                else if (BadName.IsMatch(plain) || ReservedColumnNames.Contains(plain.ToLowerInvariant()))
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: \"{plain}\" can't be a column's name (letters, digits and spaces only; not id, me or here)."));
                // v0.49: a card, player or side variable may share a column's name (this.Side, [Side:me] and
                // [Seats.Side] say which; [Side] alone is refused where it is written); a game variable, written
                // [Phase] and nothing else, may not
                else if (c.GameVariableNames.Contains(plain.ToLowerInvariant()))
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: column {plain} has the name of a game variable, which is written [{plain}] and nothing else. Give the column another name."));
                // A table found by its key is read [Hand:me], as a player or side variable is: both would be [X:me]
                else if (table.KeyColumn != null && c.OwnerVariableNames.TryGetValue(plain.ToLowerInvariant(), out var scope))
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: column {plain} has the name of a {(scope == VariableScopeEnum.Team ? "side" : "player")} variable, and both are written [{plain}:me]. Give the column another name."));
                if (table.Columns.Count(other => string.Equals(other.Name.Trim(), plain, StringComparison.OrdinalIgnoreCase)) > 1)
                    checks.Add(new(CheckSeverityEnum.Error, $"{name} has two columns named {plain}."));

                if (column.Kind == null)
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: column {plain} has the type \"{column.Type}\". The types are number, yesNo, text, player, players, team, cell, cells and choice."));
                else if (column.Kind == ColumnTypeEnum.Choice && ChoicesOf(c, column) == null)
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: column {plain} is a choice, so it says whose choices it holds: \"of\": the name of a Choice variable, Rank or Suit" +
                        (string.IsNullOrWhiteSpace(column.Of) ? "." : $" (\"{column.Of}\" is none of them).")));
            }

            foreach (var row in table.Rows)
            foreach (var key in (row.Cells ?? new()).Keys.Where(k => table.Column(k) == null))
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{name}: a row has \"{key}\", which is not a column of the table ({string.Join(", ", table.Columns.Select(col => col.Name.Trim()))}), so it is never read."));
            foreach (var twice in table.Rows.Where(r => r.Id != null).GroupBy(r => r.Id).Where(g => g.Count() > 1))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: two rows share the id {twice.Key}. Give each row an id of its own."));

            CheckKey(c, table, name, checks);
            for (var row = 0; row < table.Rows.Count; row++)
            foreach (var column in table.Columns.Where(col => col.Kind != null))
                if (table.CellText(row, column) is { } text)
                    CheckCell(c, table, column, row, text, checks);
        }

        CheckColumnCircles(c, tables, checks);
    }

    /// <summary>The choices a choice column holds: a Choice variable's, or a card's Rank, Suit or Color.</summary>
    private static VariableDefinition? ChoicesOf(Context c, TableColumn column)
    {
        var of = (column.Of ?? "").Trim();
        if (of.Length == 0) return null;
        return (c.Game.Variables ?? new()).FirstOrDefault(v => v.Type == VariableTypeEnum.Enum && string.Equals(v.Name.Trim(), of, StringComparison.OrdinalIgnoreCase))
               ?? c.Columns.Find(of);
    }

    /// <summary>The key column: there, one value in every row, and no value twice.</summary>
    private static void CheckKey(Context c, GameTable table, string name, List<GameCheck> checks)
    {
        if (string.IsNullOrWhiteSpace(table.Key)) return;
        if (table.KeyColumn is not { } key)
        {
            checks.Add(new(CheckSeverityEnum.Error,
                $"{name}: its key is \"{table.Key}\", which is not one of its columns ({string.Join(", ", table.Columns.Select(col => col.Name.Trim()))})."));
            return;
        }

        if (key.IsList)
            checks.Add(new(CheckSeverityEnum.Error, $"{name}: its key column {key.Name.Trim()} holds a list. A row is found by one value: use a column of type {(key.Kind == ColumnTypeEnum.Cells ? "cell" : "player")}."));
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var row = 0; row < table.Rows.Count; row++)
        {
            var text = table.CellText(row, key);
            if (text == null)
            {
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: row {row + 1} has no {key.Name.Trim()}, the table's key, so the row can't be found by it."));
                continue;
            }

            // Two rows with the same fixed key: only the first is ever found
            var value = TableCells.FixedText(key, text, c.Game.Players, c.Game.Teams ?? new())
                        ?? (key.Kind is ColumnTypeEnum.Text or ColumnTypeEnum.Choice ? text : null);
            if (value == null) continue;
            if (seen.TryGetValue(value, out var first))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: rows {first + 1} and {row + 1} both have {key.Name.Trim()} = {TableCells.Display(key, text, c.Game.Players, c.Game.Teams ?? new())}. " +
                    "The key finds one row: give each row its own, or take the key off the table."));
            else seen[value] = row;
        }
    }

    /// <summary>One cell against its column's type. A fixed value is checked as it stands; anything else as a formula.</summary>
    private static void CheckCell(Context c, GameTable table, TableColumn column, int row, string text, List<GameCheck> checks)
    {
        var own = table.Rows[row].Text(column.Name) != null;
        var name = own ? $"Table \"{table.Name.Trim()}\", row {row + 1}, {column.Name.Trim()}" : $"Table \"{table.Name.Trim()}\", column {column.Name.Trim()}";
        var parts = TableCells.Parts(column, text);
        void Formula(string formula, bool list = false) => CheckFormula(c, name, formula, checks, listPlace: list, row: table);

        switch (column.Kind)
        {
            case ColumnTypeEnum.Number:
                if (!double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _))
                    Formula(text);
                break;

            case ColumnTypeEnum.YesNo:
                if (text.ToLowerInvariant() is not ("yes" or "no" or "true" or "false")) Formula(text);
                break;

            case ColumnTypeEnum.Text:
                foreach (Match m in Regex.Matches(text, @"\{([^{}]*)\}"))
                    if (m.Groups[1].Value.Trim().Length > 0)
                        Formula(m.Groups[1].Value.Trim());
                break;

            case ColumnTypeEnum.Cell or ColumnTypeEnum.Cells:
                if (column.Kind == ColumnTypeEnum.Cell && Picks.PickCells.Parts(text).Count > 1)
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: the column holds one cell but has \"{text}\". For several cells make its type cells."));
                foreach (var part in Picks.PickCells.Parts(text))
                {
                    // A formula of only written numbers is as fixed as a number
                    var cell = TableCells.WholeNumber(part);
                    if (cell == null) Formula(part, list: column.Kind == ColumnTypeEnum.Cells);
                    else if (cell < 0 || cell >= c.CellCount)
                        checks.Add(new(CheckSeverityEnum.Error, $"{name}: cell {cell} is outside the board (its cells are 0 to {c.CellCount - 1})."));
                    else c.ReferencedCells.Add(cell.Value);
                }

                break;

            case ColumnTypeEnum.Player or ColumnTypeEnum.Players:
                if (column.Kind == ColumnTypeEnum.Player && parts.Count == 1 && Picks.PickCells.Parts(text).Count > 1 && TableCells.PlayerOf(text, c.Game.Players) == null)
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: the column holds one player but has \"{text}\". For several players make its type players."));
                else
                    foreach (var part in parts.Where(p => TableCells.PlayerOf(p, c.Game.Players) == null))
                    {
                        if (part.Contains('[') || part.Contains('(')) Formula(part, list: column.Kind == ColumnTypeEnum.Players);
                        else
                            checks.Add(new(CheckSeverityEnum.Error,
                                $"{name}: \"{part}\" is not a player ({string.Join(", ", c.Game.Players.Select(p => p.Role))}). A cell that is worked out names a variable in brackets, e.g. [Turn]."));
                    }

                break;

            case ColumnTypeEnum.Team:
                if (TableCells.TeamOf(text, c.Game.Teams ?? new()) != null) break;
                if (text.Contains('[') || text.Contains('(')) Formula(text);
                else
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: \"{text}\" is not a team ({string.Join(", ", (c.Game.Teams ?? new()).Select(t => t.Name))})."));
                break;

            case ColumnTypeEnum.Choice:
                if (ChoicesOf(c, column) is not { } choices) break; // said once, on the column
                if (choices.Options.Any(o => string.Equals(o.Name.Trim(), text.Trim('"'), StringComparison.OrdinalIgnoreCase) || o.Id.ToString() == text)) break;
                if (text.Contains('[') || text.Contains('(')) Formula(text);
                else
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: \"{text}\" is not one of {choices.Name}'s choices ({string.Join(", ", choices.Options.Select(o => o.Name))})."));
                break;
        }
    }

    // ---------------------------------------------------------------- columns that need each other

    /// <summary>
    /// Cells that need each other in a circle can never be worked out. Followed cell by cell: a column named
    /// without a row means the same row (in its own table) or any row; [Held:#2] means that row; a row named
    /// any other way may be any row.
    /// </summary>
    private static void CheckColumnCircles(Context c, List<GameTable> tables, List<GameCheck> checks)
    {
        var needs = new Dictionary<(GameTable Table, int Row, TableColumn Column), List<(GameTable, int, TableColumn)>>();
        foreach (var table in tables)
        for (var row = 0; row < table.Rows.Count; row++)
        foreach (var column in table.Columns)
        {
            if (table.CellText(row, column) is not { } text || !text.Contains('[')) continue;
            var list = needs[(table, row, column)] = new();
            foreach (Match m in Regex.Matches(text, @"\[([^\]]+)\]"))
            {
                // Every name in the reference, before and after its colons: [Rank:Spot], [Score:Seats.Player:#2]
                var segments = m.Groups[1].Value.Split(':').Select(s => s.Trim()).ToList();
                for (var i = 0; i < segments.Count; i++)
                {
                    if (c.VariableNames.Contains(segments[i].ToLowerInvariant()) || c.Column(segments[i], table) is not { } named) continue;
                    var owner = i + 1 < segments.Count ? segments[i + 1] : null;
                    IEnumerable<int> rows =
                        owner == null && ReferenceEquals(named.Table, table) ? new[] { row }
                        : owner is { Length: > 1 } && owner[0] == '#' && int.TryParse(owner[1..], out var k) ? new[] { k - 1 }
                        : Enumerable.Range(0, named.Table.Rows.Count);
                    list.AddRange(rows.Where(r => r >= 0 && r < named.Table.Rows.Count).Select(r => (named.Table, r, named.Column)));
                }
            }
        }

        // Depth first: a cell met again while still being followed closes a circle
        var state = new Dictionary<(GameTable, int, TableColumn), int>();
        var said = new HashSet<string>();
        foreach (var start in needs.Keys) Follow(start, new());

        void Follow((GameTable Table, int Row, TableColumn Column) cell, List<(GameTable Table, int Row, TableColumn Column)> path)
        {
            if (state.GetValueOrDefault(cell) == 2) return;
            if (state.GetValueOrDefault(cell) == 1)
            {
                var circle = path.Skip(path.IndexOf(cell)).Select(p => p.Column.Name.Trim()).Distinct().ToList();
                var line = $"Table \"{cell.Table.Name.Trim()}\": " +
                           (circle.Count == 1
                               ? $"column {circle[0]} needs itself to be worked out."
                               : $"columns {string.Join(" and ", circle)} need each other in a circle, so neither can be worked out.") +
                           " Let a rule set a variable and point one of them at it.";
                if (said.Add(line)) checks.Add(new(CheckSeverityEnum.Error, line));
                return;
            }

            state[cell] = 1;
            path.Add(cell);
            foreach (var next in needs.GetValueOrDefault(cell) ?? new()) Follow(next, path);
            path.RemoveAt(path.Count - 1);
            state[cell] = 2;
        }
    }

    // ---------------------------------------------------------------- columns in any formula

    /// <summary>
    /// How a formula reads the game's tables: a column read as one value must say which row, a row named by
    /// its number must be there, and a name two tables share must say which table.
    /// </summary>
    /// <param name="listPlace">The whole formula stands where a list goes (a part of a cells setting).</param>
    /// <param name="row">The table whose cell the formula is: its own columns mean the row being worked out.</param>
    private static void CheckColumnReads(Context c, string name, string formula, List<GameCheck> checks, bool listPlace, GameTable? row)
    {
        if ((c.Game.Tables ?? new()).Count == 0) return;
        foreach (var reference in Expression.References(formula, c.FormulaNames, listPlace))
        {
            Read(reference.Name, reference.Owner, reference.ListPlace);
            // After the colon: [Rank:Spot:me], [Score:Seats.Player:#2]
            if (reference.Owner is { } owner && c.VariableNames.Contains(reference.Name.Trim().ToLowerInvariant()))
            {
                var colon = owner.IndexOf(':');
                Read(colon < 0 ? owner : owner[..colon], colon < 0 ? null : owner[(colon + 1)..], false);
            }
        }

        void Read(string written, string? owner, bool list)
        {
            var plain = written.Trim();
            if (c.VariableNames.Contains(plain.ToLowerInvariant())) return;
            var shared = (c.Game.Tables ?? new()).Where(t => t.Column(plain) != null).ToList();
            if (!plain.Contains('.') && shared.Count > 1 && !(row != null && shared.Contains(row)))
            {
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: formula \"{formula}\": [{plain}] is a column of {string.Join(" and ", shared.Select(t => t.Name.Trim()))}: say which, e.g. [{shared[0].Name.Trim()}.{plain}]."));
                return;
            }

            if (c.Column(plain, row) is not { } column) return;
            owner = owner?.Trim();
            if (owner == null)
            {
                if (!list && !ReferenceEquals(column.Table, row))
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: formula \"{formula}\": [{plain}] is a column of {column.Table.Name.Trim()}, so say which row: " +
                        (column.Table.KeyColumn != null ? $"[{plain}:me], " : "") + $"[{plain}:#1]" +
                        ", or write the part once for each row (\"each\": \"" + column.Table.Name.Trim() + "\")."));
                return;
            }

            if (string.Equals(owner, "all", StringComparison.OrdinalIgnoreCase))
            {
                if (!list && column.Table.Rows.Count != 1)
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: formula \"{formula}\": [{plain}:all] is every row's {column.Column.Name.Trim()}, so it goes where a list goes: " +
                        $"cards([{plain}:all]), max([{plain}:all]), a rule's cells."));
            }
            else if (owner.StartsWith('#'))
            {
                if (!int.TryParse(owner[1..], out var number) || number < 1 || number > column.Table.Rows.Count)
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: formula \"{formula}\": {column.Table.Name.Trim()} has no row {owner} (it has {column.Table.Rows.Count})."));
            }
            else if (column.Table.KeyColumn == null)
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: formula \"{formula}\": {column.Table.Name.Trim()} has no key column, so a row is named by its number ([{plain}:#1]), not \"{owner}\"."));
            else if (Regex.IsMatch(owner, @"^\+\d+$") ||
                     (Regex.IsMatch(owner, @"^-\d+$") && column.Table.KeyColumn.Kind != ColumnTypeEnum.Number))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: formula \"{formula}\": [{plain}:{owner}] (a row further on) only has a meaning in a part written for each row of {column.Table.Name.Trim()}."));
        }
    }
}

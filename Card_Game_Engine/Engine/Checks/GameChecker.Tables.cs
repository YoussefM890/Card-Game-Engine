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
    /// <summary>Names a row can't have as a column: a row of a way to play uses them for itself.</summary>
    private static readonly string[] ReservedColumnNames = { "id", "remove", "after", "was" };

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
            else if (Expression.NameProblem(table.Name, readFromLists: false) is { } problem)
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: {problem}"));
            if (table.Columns.Count == 0)
                checks.Add(new(CheckSeverityEnum.Error, $"{name} has no columns."));

            foreach (var column in table.Columns)
            {
                var plain = column.Name.Trim();
                if (plain.Length == 0)
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: a column has no name."));
                else if (Expression.NameProblem(plain) is { } problem)
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: {problem}"));
                else if (ReservedColumnNames.Contains(plain.ToLowerInvariant()))
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{plain}\" can't be a column's name (a row of a way to play uses id, remove, after and was)."));
                // v0.50: a variable may share a column's name (game.Side, this.Side, row.Side say which), except a
                // player or side variable and a column of a table found by its key: both are written me.Side
                else if (table.KeyColumn != null && c.OwnerVariableNames.TryGetValue(plain.ToLowerInvariant(), out var scope))
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: column {plain} has the name of a {(scope == VariableScopeEnum.Team ? "side" : "player")} variable, and both are written me.{plain}. Give the column another name."));
                if (table.Columns.Count(other => string.Equals(other.Name.Trim(), plain, StringComparison.OrdinalIgnoreCase)) > 1)
                    checks.Add(new(CheckSeverityEnum.Error, $"{name} has two columns named {plain}."));

                if (column.Kind == null)
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: column {plain} has the type \"{column.Type}\". The types are number, yesNo, text, player, players, team, cell, cells, choice and variable."));
                else if (column.Kind == ColumnTypeEnum.Choice && ChoicesOf(c, column) == null)
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: column {plain} is a choice, so it says whose choices it holds: \"of\": the name of a Choice variable, Rank or Suit" +
                        (string.IsNullOrWhiteSpace(column.Of) ? "." : $" (\"{column.Of}\" is none of them).")));
                // v0.53: a variable column says which kind of variable its cells name
                else if (column.Kind == ColumnTypeEnum.Variable && VariableColumns.KindOf(column) == null)
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: column {plain} holds variables, so it says which kind: \"of\": {VariableKind.Known}" +
                        (string.IsNullOrWhiteSpace(column.Of) ? "." : $" (\"{column.Of}\" is not one).")));
                else if (column.Kind == ColumnTypeEnum.Variable && !string.IsNullOrWhiteSpace(column.Formula))
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: column {plain} holds variables by name: each row names its own (a formula for every row can't be one)."));
            }

            foreach (var row in table.Rows)
            foreach (var key in (row.Cells ?? new()).Keys.Where(k => table.Column(k) == null))
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{name}: a row has \"{key}\", which is not a column of the table ({string.Join(", ", table.Columns.Select(col => col.Name.Trim()))}), so it is never read."));
            foreach (var twice in table.Rows.Where(r => r.Id != null).GroupBy(r => r.Id).Where(g => g.Count() > 1))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: two rows share the id {twice.Key}. Give each row an id of its own."));

            CheckKey(c, table, name, checks);
            // v0.51 (note 33): one row per player but no key: me.Opponent can't find the row, and nothing else can
            if (table.KeyColumn == null && table.Rows.Count > 1 &&
                table.Columns.FirstOrDefault(col => col.Kind == ColumnTypeEnum.Player) is { } byPlayer)
            {
                var players = Enumerable.Range(0, table.Rows.Count).Select(r => table.CellText(r, byPlayer)?.Trim() ?? "").ToList();
                var other = table.Columns.FirstOrDefault(col => col != byPlayer)?.Name.Trim();
                if (players.All(p => p.Length > 0) && players.Distinct(StringComparer.OrdinalIgnoreCase).Count() == players.Count && other != null)
                    checks.Add(new(CheckSeverityEnum.Tip,
                        $"{name} has one row per player ({byPlayer.Name.Trim()}) but no key, so a player can't find their row: " +
                        $"me.{other} can't be read. Make {byPlayer.Name.Trim()} the table's key and me.{other}, " +
                        $"game.Turn.{other} read that player's row.", $"/tables/{tables.IndexOf(table)}"));
            }
            for (var row = 0; row < table.Rows.Count; row++)
            foreach (var column in table.Columns.Where(col => col.Kind != null))
                if (table.CellText(row, column) is { } text)
                {
                    if (column.Kind == ColumnTypeEnum.Variable) CheckVariableCell(c, table, tables.IndexOf(table), column, row, text, checks);
                    else CheckCell(c, table, column, row, text, checks);
                }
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
                        if (Expression.LooksLikeFormula(part)) Formula(part, list: column.Kind == ColumnTypeEnum.Players);
                        else
                            checks.Add(new(CheckSeverityEnum.Error,
                                $"{name}: \"{part}\" is not a player ({string.Join(", ", c.Game.Players.Select(p => p.Role))}). A cell that is worked out is a formula, e.g. game.Turn."));
                    }

                break;

            case ColumnTypeEnum.Team:
                if (TableCells.TeamOf(text, c.Game.Teams ?? new()) != null) break;
                if (Expression.LooksLikeFormula(text)) Formula(text);
                else
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: \"{text}\" is not a team ({string.Join(", ", (c.Game.Teams ?? new()).Select(t => t.Name))})."));
                break;

            case ColumnTypeEnum.Choice:
                if (ChoicesOf(c, column) is not { } choices) break; // said once, on the column
                if (choices.Options.Any(o => string.Equals(o.Name.Trim(), text.Trim('"'), StringComparison.OrdinalIgnoreCase) || o.Id.ToString() == text)) break;
                if (Expression.LooksLikeFormula(text)) Formula(text);
                else
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: \"{text}\" is not one of {choices.Name}'s choices ({string.Join(", ", choices.Options.Select(o => o.Name))})."));
                break;
        }
    }

    /// <summary>
    /// v0.53: a Variable column's cell names a variable of the game, of the kind the column holds. Found with "Go to"
    /// on the cell (a missing one is made there, from the cell's list: "+ New variable").
    /// </summary>
    private static void CheckVariableCell(Context c, GameTable table, int index, TableColumn column, int row, string text, List<GameCheck> checks)
    {
        var name = $"Table \"{table.Name.Trim()}\", row {row + 1}, {column.Name.Trim()}";
        var key = table.Rows[row].Cells?.Keys.FirstOrDefault(k => string.Equals(k.Trim(), column.Name.Trim(), StringComparison.OrdinalIgnoreCase));
        var at = key == null ? $"/tables/{index}" : $"/tables/{index}/rows/{row}/{Names.GameWalker.Escape(key)}";
        var variables = c.Game.Variables ?? new();
        if (VariableColumns.Named(text, variables) is not { } variable)
        {
            checks.Add(new(CheckSeverityEnum.Error,
                $"{name}: \"{text}\" is not a variable of the game. A Variable column's cell is a variable's name: make the variable " +
                "(Variables page) or pick another." + Names.CloseNames.DidYouMean(text, variables.Select(v => v.Name.Trim())), at));
            return;
        }

        if (VariableColumns.KindOf(column) is { } kind && !kind.Fits(variable))
            checks.Add(new(CheckSeverityEnum.Error,
                $"{name}: {variable.Name.Trim()} is {VariableKind.Of(variable).Words}, and the column holds {kind.Words} variables " +
                "(one kind, so a formula reading it knows what it gives). Pick a variable of that kind, or change the column's kind.", at));
    }

    // ---------------------------------------------------------------- columns that need each other

    /// <summary>
    /// Cells that need each other in a circle can never be worked out. Followed cell by cell: row.X means the same
    /// row; tables.T.at(1).X that row; tables.T.X every row; a column read any other way (me.X, game.Turn.X) any row
    /// of a table that has it.
    /// </summary>
    private static void CheckColumnCircles(Context c, List<GameTable> tables, List<GameCheck> checks)
    {
        var needs = new Dictionary<(GameTable Table, int Row, TableColumn Column), List<(GameTable, int, TableColumn)>>();
        foreach (var table in tables)
        for (var row = 0; row < table.Rows.Count; row++)
        foreach (var column in table.Columns)
        {
            if (table.CellText(row, column) is not { } text || !text.Contains('.')) continue;
            List<NameAt> names;
            try
            {
                names = Expression.NamesIn(text, c.FormulaNames);
            }
            catch (ExpressionException)
            {
                continue; // said where the cell is checked
            }

            var list = needs[(table, row, column)] = new();
            foreach (var name in names.Where(n => n.Kind == NameKindEnum.Member))
            {
                if (name.Column == "row")
                {
                    if (table.Column(name.Name) is { } own) list.Add((table, row, own));
                    continue;
                }

                var at = Regex.Match(text[..name.Start], @"\.\s*at\s*\(\s*(\d+)\s*\)\s*\.\s*$");
                foreach (var other in tables.Where(t => name.Column == null || string.Equals(t.Name.Trim(), name.Column.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    if (other.Column(name.Name) is not { } named) continue;
                    // (a card, player or side variable of that name, read after this or me: not a column)
                    if (name.Column == null && (name.Subject == "this" || (c.Game.Variables ?? new()).Any(v =>
                            v.Scope != VariableScopeEnum.Game && string.Equals(v.Name.Trim(), name.Name.Trim(), StringComparison.OrdinalIgnoreCase))))
                        continue;
                    IEnumerable<int> rows = name.Column != null && at.Success ? new[] { int.Parse(at.Groups[1].Value) }
                        : Enumerable.Range(0, other.Rows.Count);
                    list.AddRange(rows.Where(r => r >= 0 && r < other.Rows.Count).Select(r => (other, r, named)));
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
    /// v0.50: "row" has a meaning only in a table's formula column (the row being worked out) and in a part written
    /// for each row (put in when the game is loaded, so the checker never meets it there). What a row or a table
    /// has after its dot is told with the formula's types.
    /// </summary>
    /// <param name="row">The table whose cell the formula is.</param>
    private static void CheckColumnReads(Context c, string name, string formula, List<GameCheck> checks, bool listPlace, GameTable? row)
    {
        if (row == null && Expression.UsesRow(formula) && !c.NotColumns.Contains(formula))
            checks.Add(new(CheckSeverityEnum.Error, $"{name}: formula \"{formula}\": {Expression.NoRow}", c.PlaceOf(formula)));
        // tables.Seats.at(6) written with a number: a row the table has (rows count from 0)
        foreach (Match m in Regex.Matches(formula, @"\btables\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)\s*\.\s*at\s*\(\s*(-?\d+)\s*\)"))
        {
            if (c.Schema.Table(m.Groups[1].Value) is not { } table) continue;
            var at = int.Parse(m.Groups[2].Value);
            var count = table.Rows.Count;
            if (at >= count || at < -count)
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: formula \"{formula}\": {m.Value} is no row: {table.Name.Trim()} has " +
                                                        $"{count} {(count == 1 ? "row" : "rows")}, at(0) to at({count - 1}) (rows count from 0).", c.PlaceOf(formula)));
        }
    }
}

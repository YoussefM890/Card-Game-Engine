using System.Globalization;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Tables;

/// <summary>
/// What a table cell's text is without working anything out: a fixed value (a cell number, a player, a number)
/// or something to work out when read (a variable, a formula). Shared by "for each row", the engine and the checker.
/// </summary>
public static class TableCells
{
    private static readonly Regex PlainNumber = new(@"^-?\d+(\.\d+)?$");
    private static readonly Regex SafeWord = new(@"^[A-Za-z][A-Za-z0-9 ]*$");
    private static readonly string[] Reserved = { "me", "here", "and", "or", "not", "yes", "no", "true", "false" };

    /// <summary>A player by role or id (null: neither).</summary>
    public static Player? PlayerOf(string? text, IEnumerable<Player> players)
    {
        var wanted = (text ?? "").Trim().Trim('"');
        if (wanted.Length == 0) return null;
        var list = players as IReadOnlyList<Player> ?? players.ToList();
        return list.FirstOrDefault(p => Names.OneName.SameWords(p.Role, wanted))
               ?? (int.TryParse(wanted, out var id) ? list.FirstOrDefault(p => p.Id == id) : null);
    }

    /// <summary>A team by name or id (null: neither).</summary>
    public static Team? TeamOf(string? text, IEnumerable<Team> teams)
    {
        var wanted = (text ?? "").Trim().Trim('"');
        if (wanted.Length == 0) return null;
        var list = teams as IReadOnlyList<Team> ?? teams.ToList();
        return list.FirstOrDefault(t => Names.OneName.SameWords(t.Name, wanted))
               ?? (int.TryParse(wanted, out var id) ? list.FirstOrDefault(t => t.Id == id) : null);
    }

    /// <summary>
    /// A cell number that is fixed: written as a number, or worked out from written numbers only ("40 + 3"), which
    /// is as fixed as a number. Null: it reads something (a variable, a function).
    /// </summary>
    public static int? WholeNumber(string part) =>
        int.TryParse(part, out var number) ? number
        : Expressions.Expression.FixedNumber(part) is { } worked ? (int)Math.Round(worked)
        : null;

    /// <summary>The parts of a cell: a list column's text split at its commas, any other as one part.</summary>
    public static List<string> Parts(TableColumn column, string text) =>
        column.IsList ? PickCells.Parts(text) : new List<string> { text.Trim() };

    /// <summary>
    /// The numbers a fixed cell stands for: cell numbers, player ids or a team id (null: not that kind of
    /// column, or a part is not fixed).
    /// </summary>
    public static List<int>? FixedNumbers(TableColumn column, string? text, IEnumerable<Player> players, IEnumerable<Team> teams)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var numbers = new List<int>();
        foreach (var part in Parts(column, text))
        {
            int? number = column.Kind switch
            {
                ColumnTypeEnum.Cell or ColumnTypeEnum.Cells => WholeNumber(part),
                ColumnTypeEnum.Player or ColumnTypeEnum.Players => PlayerOf(part, players)?.Id,
                ColumnTypeEnum.Team => TeamOf(part, teams)?.Id,
                _ => null,
            };
            if (number == null) return null;
            numbers.Add(number.Value);
        }

        return numbers;
    }

    /// <summary>
    /// A fixed cell as it is written into a formula or a rule setting ("31", "16, 18", "South", "yes"); null when
    /// the cell is to be worked out (a variable, a formula) or holds text or a choice, which are always read.
    /// </summary>
    public static string? FixedText(TableColumn column, string? text, IEnumerable<Player> players, IEnumerable<Team> teams)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        text = text.Trim();
        switch (column.Kind)
        {
            case ColumnTypeEnum.Number:
                return PlainNumber.IsMatch(text) ? text
                    : Expressions.Expression.FixedNumber(text) is { } worked ? worked.ToString(CultureInfo.InvariantCulture)
                    : null;
            case ColumnTypeEnum.YesNo:
                return text.ToLowerInvariant() switch { "yes" or "true" => "yes", "no" or "false" => "no", _ => null };
            case ColumnTypeEnum.Cell or ColumnTypeEnum.Cells:
                return FixedNumbers(column, text, players, teams) is { } cells ? string.Join(", ", cells) : null;
            case ColumnTypeEnum.Player or ColumnTypeEnum.Players:
            {
                var parts = Parts(column, text).Select(p => PlayerOf(p, players)).ToList();
                return parts.Any(p => p == null) ? null : string.Join(", ", parts.Select(p => Word(p!.Role, p.Id.ToString(CultureInfo.InvariantCulture))));
            }
            case ColumnTypeEnum.Team:
                return TeamOf(text, teams) is { } team && Word(team.Name, "") is { Length: > 0 } name ? name : null;
            default:
                return null;
        }
    }

    /// <summary>
    /// v0.50: a fixed cell as a formula part that means it, also before a dot: 43, cell(43), list(cell(16), cell(18)),
    /// South, "Seat 1", yes. Null: the cell is to be worked out (a variable, a formula) or holds text or a choice,
    /// which are read from the row.
    /// </summary>
    public static string? FormulaText(TableColumn column, string? text, IEnumerable<Player> players, IEnumerable<Team> teams)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        string Listed(List<string> parts) => parts.Count == 1 && !column.IsList ? parts[0] : $"list({string.Join(", ", parts)})";
        switch (column.Kind)
        {
            case ColumnTypeEnum.Number or ColumnTypeEnum.YesNo:
                return FixedText(column, text, players, teams);
            case ColumnTypeEnum.Cell or ColumnTypeEnum.Cells:
                return FixedNumbers(column, text, players, teams) is { } cells
                    ? Listed(cells.Select(n => $"cell({n.ToString(CultureInfo.InvariantCulture)})").ToList())
                    : null;
            case ColumnTypeEnum.Player or ColumnTypeEnum.Players:
            {
                var parts = Parts(column, text).Select(p => PlayerOf(p, players)).ToList();
                return parts.Any(p => p == null) ? null : Listed(parts.Select(p => Named(p!.Role)).ToList());
            }
            case ColumnTypeEnum.Team:
                return TeamOf(text, teams) is { } team ? Named(team.Name) : null;
            default:
                return null;
        }
    }

    /// <summary>
    /// A player's or side's name as a formula writes it: as it is when it reads as words (a formula reads a name of
    /// several words as one: Seat 1.Score), else in quotes.
    /// </summary>
    private static string Named(string? name)
    {
        name = (name ?? "").Trim();
        return SafeWord.IsMatch(name) && !Expressions.Expression.IsEngineWord(name) ? name
            : name.Contains('"') ? $"'{name}'" : $"\"{name}\"";
    }

    /// <summary>A name as a formula reads it, or the fallback when the name would read as something else.</summary>
    private static string Word(string? name, string fallback)
    {
        name = (name ?? "").Trim();
        return SafeWord.IsMatch(name) && !Reserved.Contains(name.ToLowerInvariant()) ? name : fallback;
    }

    /// <summary>A cell as people read it in a rule's description: a player's or team's name, else the text.</summary>
    public static string Display(TableColumn column, string? text, IEnumerable<Player> players, IEnumerable<Team> teams)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        return column.Kind switch
        {
            ColumnTypeEnum.Player or ColumnTypeEnum.Players =>
                string.Join(", ", Parts(column, text).Select(p => PlayerOf(p, players)?.Role ?? p)),
            ColumnTypeEnum.Team => TeamOf(text, teams)?.Name ?? text.Trim(),
            _ => text.Trim(),
        };
    }

    /// <summary>
    /// How a row is named after the colon of a reference: its key when that is fixed, plain and no other row's
    /// (South.Power), else its number (tables.Seats.at(1).Power).
    /// </summary>
    public static string RowTag(GameTable table, int row, IEnumerable<Player> players, IEnumerable<Team> teams)
    {
        var number = $"#{row + 1}";
        if (table.KeyColumn is not { } key || key.IsList) return number;
        string? Tag(int r) => key.Kind is ColumnTypeEnum.Text or ColumnTypeEnum.Choice
            ? table.CellText(r, key) is { } text && Word(text, "") is { Length: > 0 } word ? word : null
            : FixedText(key, table.CellText(r, key), players, teams);
        var tag = Tag(row);
        if (tag == null || tag.StartsWith('-')) return number; // a player by id: the row's number reads better
        for (var other = 0; other < table.Rows.Count; other++)
            if (other != row && string.Equals(Tag(other), tag, StringComparison.OrdinalIgnoreCase))
                return number;
        return tag;
    }

    /// <summary>What a row is called in the parts made for it: its key as people read it, else "row 2".</summary>
    public static string RowLabel(GameTable table, int row, IEnumerable<Player> players, IEnumerable<Team> teams) =>
        table.KeyColumn is { } key && Display(key, table.CellText(row, key), players, teams) is { Length: > 0 } label
            ? label
            : $"row {row + 1}";
}

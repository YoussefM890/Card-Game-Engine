using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.52 (n-table-find): tables.X.find(Column = value, ...) expects one row. When the columns it names hold fixed
/// values that repeat (two rows of Lanes have Player Red), it can match several: said while building. Cells that are
/// formulas or variables can only clash at play time (find then reports a game mistake, never picking one).
/// </summary>
public static partial class GameChecker
{
    private static readonly Regex TableFind = new(@"\btables\s*\.\s*(?<table>[\p{L}_][\p{L}\p{N}_]*|""[^""]+"")\s*\.\s*find\s*\(", RegexOptions.IgnoreCase);

    private static void CheckFinds(Context c, List<GameCheck> checks)
    {
        var tables = c.File.Tables ?? new();
        var said = new HashSet<string>();
        foreach (var (text, pointer) in c.Formulas)
        foreach (Match m in TableFind.Matches(text))
        {
            var name = m.Groups["table"].Value.Trim('"').Trim();
            if (tables.FirstOrDefault(t => string.Equals(t.Name.Trim(), name, StringComparison.OrdinalIgnoreCase)) is not { } table) continue;
            var close = Closing(text, m.Index + m.Length - 1);
            if (close < 0) continue;
            var inside = text[(m.Index + m.Length)..close];
            if (inside.Contains("=>")) continue; // find(r => ...): what it reads is for play time
            var columns = Commas(inside).Select(part => Regex.Match(part, @"^\s*([\p{L}_][\p{L}\p{N}_]*)\s*=(?!>)"))
                .Where(x => x.Success).Select(x => table.Columns.FirstOrDefault(col => string.Equals(col.Name.Trim(), x.Groups[1].Value, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            // A name that is no column is said where it is typed; a formula column or cell only at play time
            if (columns.Count == 0 || columns.Any(col => col == null || !string.IsNullOrWhiteSpace(col.Formula))) continue;
            var values = table.Rows.Select(row => columns.Select(col => row.Text(col!.Name) ?? "").ToList()).ToList();
            if (values.Any(v => v.Any(Expression.LooksLikeFormula))) continue;
            var repeated = values.GroupBy(v => string.Join("|", v.Select(x => x.Trim().ToLowerInvariant()))).FirstOrDefault(g => g.Count() > 1);
            if (repeated == null) continue;
            var call = text[m.Index..(close + 1)];
            if (!said.Add(call)) continue;
            var named = string.Join(" and ", columns.Select(col => col!.Name.Trim()));
            var shared = string.Join(", ", repeated.First());
            checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                $"{call} can match more than one row: {repeated.Count()} rows of {table.Name.Trim()} have the same {named} ({shared}), " +
                "and find expects one. Use where() for all of them, or name another column so each row is told apart.", pointer));
        }
    }

    /// <summary>The parts of a formula between commas outside brackets and quotes.</summary>
    private static List<string> Commas(string text)
    {
        var parts = new List<string>();
        var depth = 0;
        var quote = '\0';
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (quote != '\0') { if (ch == quote) quote = '\0'; continue; }
            if (ch is '"' or '\'') quote = ch;
            else if (ch is '(' or '[') depth++;
            else if (ch is ')' or ']') depth--;
            else if (ch == ',' && depth == 0)
            {
                parts.Add(text[start..i]);
                start = i + 1;
            }
        }

        parts.Add(text[start..]);
        return parts;
    }
}

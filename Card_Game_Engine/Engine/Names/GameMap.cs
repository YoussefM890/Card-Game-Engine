using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Expressions;

namespace Card_Game_Engine.Engine.Names;

/// <summary>v0.53: a way out of a thing on the Game map: what is written after its dot and the thing it leads to.</summary>
/// <param name="Word">What is written (Hand, top, find).</param>
/// <param name="To">The thing it leads to (a <see cref="GameMapNode.Id"/>).</param>
/// <param name="Call">Written with brackets: find(…), where(…), at(…).</param>
/// <param name="Key">Read through a keyed table (me.Hand through Seats): that table.</param>
/// <param name="Back">A way back to what the thing belongs to (card.cell).</param>
public sealed record GameMapWay(string Word, string To, string Note, bool Call = false, string? Key = null, bool Back = false);

/// <summary>v0.53: a value of a thing, where a formula ends (Score, count, Rank).</summary>
public sealed record GameMapValue(string Word, string Note, bool Call = false);

/// <summary>v0.53: where a thing is reached from: another thing's way (From, Word) or a word a formula starts with (From null).</summary>
public sealed record GameMapFrom(string? From, string Word);

/// <summary>
/// v0.53: one thing of the Game map: the game, its tables, a player, a side, a cell, a card, a table's row, a table
/// (its rows) or a list of things, with its ways out, its values and where it is reached from.
/// </summary>
/// <param name="Kind">game, tables, thing, row, table or list.</param>
public sealed record GameMapNode(string Id, string Title, string Kind, List<GameMapWay> Ways, List<GameMapValue> Values, List<GameMapFrom> From);

/// <summary>
/// v0.53 (n-formula-graph): the map of how a formula gets from thing to thing in one game, drawn from the game's own
/// names. Every way comes from <see cref="NameCompletion"/>'s member lists and its <see cref="Completion.Leads"/>, the
/// same knowledge the list as you type, the colours and the checker use, never a copy of it: a new variable, column
/// or table is on the map as soon as it is in the game.
/// </summary>
public static class GameMap
{
    private const string Thing = "mapThing";

    public static List<GameMapNode> Of(JsonObject game)
    {
        var schema = NameCompletion.SchemaOf(game, out var players, out var teams);
        var known = Expression.MultiWordNames(players, teams, schema.Variables);
        var nodes = new Dictionary<string, GameMapNode>();
        var types = new Dictionary<string, FormulaType>();
        var queue = new Queue<string>();

        void Reach(string id, FormulaType type)
        {
            if (types.ContainsKey(id)) return;
            types[id] = type;
            queue.Enqueue(id);
        }

        // Every game has players, cells and cards; sides when it has them; then every table's rows
        Reach("player", FormulaType.Player);
        if (teams.Count > 0) Reach("team", FormulaType.Team);
        Reach("cell", FormulaType.Cell);
        Reach("card", FormulaType.Card);
        foreach (var table in schema.Tables.Where(t => !string.IsNullOrWhiteSpace(t.Name)))
            Reach("row:" + table.Name.Trim(), FormulaType.RowOf(table.Name.Trim()));

        // The game and its tables are reached by name (game., tables.), not through a type
        nodes["game"] = Node("game", "The game", "game", "game", new Dictionary<string, FormulaType>());
        nodes["tables"] = Node("tables", "Tables", "tables", "tables", new Dictionary<string, FormulaType>());

        while (queue.Count > 0)
        {
            var id = queue.Dequeue();
            var type = types[id];
            nodes[id] = Node(id, Title(id), KindOf(id), Thing, new Dictionary<string, FormulaType> { [Thing] = type });
        }

        // Where each thing is reached from: the ways into it, then the words a formula starts with
        foreach (var node in nodes.Values)
        foreach (var way in node.Ways)
            if (nodes.TryGetValue(way.To, out var to) && !to.From.Any(f => f.From == node.Id && f.Word == way.Word))
                to.From.Add(new(node.Id, way.Call ? way.Word + "(…)" : way.Word));
        foreach (var word in FormulaWords.In(WordGroup.Start).Where(w => w.Word is not ("game" or "tables" or "row")))
            if (NameCompletion.LeadKey(Expression.TypeOf(word.Word, schema, known)) is { } id && nodes.TryGetValue(id, out var node))
                node.From.Insert(0, new(null, word.Word));
        foreach (var table in schema.Tables.Where(t => !string.IsNullOrWhiteSpace(t.Name)))
            if (nodes.TryGetValue("row:" + table.Name.Trim(), out var row))
                row.From.Insert(0, new(null, $"row (for each row of {table.Name.Trim()})"));
        if (nodes.TryGetValue("cell", out var cell)) cell.From.Insert(0, new(null, "cell(n)"));

        return Ordered(nodes.Values, schema.Tables.Select(t => t.Name.Trim()).ToList());

        GameMapNode Node(string id, string title, string kind, string chain, Dictionary<string, FormulaType> locals)
        {
            var ways = new List<GameMapWay>();
            var values = new List<GameMapValue>();
            foreach (var (word, leads) in NameCompletion.AllAfter(schema, known, teams, chain, locals))
            {
                var key = word.Leads;
                // (a variable read from a Variable column is a value on the map: its .of(...) is said in its note)
                if (key != null && (key.StartsWith("list:list:") || key.Count(c => c == ':') > 2 || key == "variable")) key = null;
                if (teams.Count == 0 && key is "team" or "list:team") continue; // a game without sides has no side to go to
                if (key == null)
                {
                    values.Add(new(word.Text, word.Note, word.Call));
                    continue;
                }
                ways.Add(new(word.Text, key, word.Note, word.Call, word.Key, word.Back));
                Reach(key, leads);
            }
            return new GameMapNode(id, title, kind, ways, values, new List<GameMapFrom>());
        }
    }

    private static string KindOf(string id) => id switch
    {
        _ when id.StartsWith("row:") => "row",
        _ when id.StartsWith("list:row:") => "table",
        _ when id.StartsWith("list:") => "list",
        _ => "thing",
    };

    /// <summary>A thing's name on the map, in the builder's words (a team is a side).</summary>
    public static string Title(string id) => id switch
    {
        "game" => "The game",
        "tables" => "Tables",
        "player" => "Player",
        "team" => "Side",
        "cell" => "Cell",
        "card" => "Card",
        "timer" => "Timer",
        _ when id.StartsWith("row:") => $"{id[4..]} row",
        _ when id.StartsWith("list:row:") => $"{id[9..]} table",
        "list:player" => "Players (a list)",
        "list:team" => "Sides (a list)",
        "list:cell" => "Cells (a list)",
        "list:card" => "Cards (a list)",
        _ => id,
    };

    /// <summary>The game, the things, the tables, each table's rows and the table itself in the game's order, then lists.</summary>
    private static List<GameMapNode> Ordered(IEnumerable<GameMapNode> nodes, List<string> tables)
    {
        static int Rank(GameMapNode n, List<string> tables)
        {
            var fixedOrder = new[] { "game", "player", "team", "cell", "card", "timer", "tables" };
            var at = Array.IndexOf(fixedOrder, n.Id);
            if (at >= 0) return at * 1000;
            var table = n.Kind switch { "row" => n.Id[4..], "table" => n.Id[9..], _ => null };
            if (table != null) return 10_000 + Math.Max(0, tables.IndexOf(table)) * 10 + (n.Kind == "row" ? 0 : 1);
            return 100_000;
        }
        return nodes.OrderBy(n => Rank(n, tables)).ThenBy(n => n.Id, StringComparer.Ordinal).ToList();
    }
}

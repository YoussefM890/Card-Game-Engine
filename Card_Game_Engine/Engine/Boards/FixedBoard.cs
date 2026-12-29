using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Code;

namespace Card_Game_Engine.Engine.Boards;

/// <summary>
/// v0.54, the board step: the game an AI wrote, on the board the person accepted. The app writes the board and the AI
/// the rest: which cells there are, where, how big, and their labels are the board's; how a cell looks and who sees it
/// may be the game's, since the rules decide that (a face-down lane, a pile drawn messy).
/// </summary>
public static class FixedBoard
{
    /// <summary>What a game may say about a cell of a fixed board.</summary>
    private static readonly string[] Looks = { "visibility", "visibleTo", "visibleToTeams", "layout", "lastCard", "take", "reorder", "outline", "shownWhen" };

    /// <summary>The cells whose looks the person chose too: the game may not change those (ids, optional).</summary>
    private static HashSet<int> Kept(JsonObject board) =>
        (board["kept"] as JsonArray ?? new()).Select(Number).ToHashSet();

    private static void KeepLooks(JsonObject from, JsonObject to)
    {
        foreach (var look in Looks)
            if (from[look] is { } mine) to[look] = mine.DeepClone();
            else to.Remove(look);
    }

    /// <summary>What is the board's of a cell.</summary>
    private static readonly string[] Shape = { "mergeTo", "unused" };

    /// <summary>A game written as JSON: its own board is left out, its words about how a cell looks are kept.</summary>
    public static (JsonObject File, List<string> Problems) Lay(JsonObject board, JsonObject game)
    {
        var file = (JsonObject)game.DeepClone();
        var grid = (JsonObject)(board["grid"]?.DeepClone() ?? new JsonObject());
        var kept = Kept(board);
        foreach (var (key, said) in (file["grid"] as JsonObject ?? new()).ToList())
        {
            if (said is not JsonObject looks) continue;
            foreach (var number in CellsOf(key, looks["merged"]?.ToString() == "true"))
            {
                if (grid[number.ToString()] is not JsonObject cell || cell["unused"]?.ToString() == "true") continue;
                if (kept.Contains(number)) continue;
                foreach (var look in Looks.Where(looks.ContainsKey)) cell[look] = looks[look]?.DeepClone();
            }
        }

        file["width"] = board["width"]?.DeepClone();
        file["height"] = board["height"]?.DeepClone();
        file["grid"] = grid;
        file["startingPosition"] = Number(board["startingPosition"]);
        file["players"] = Players(board, file["players"] as JsonArray);
        KeepSettings(board, file);
        return (file, new());
    }

    /// <summary>
    /// v0.61: what the person set for the whole board on the Board page (its gaps, fill the table) stays; the game may
    /// set what they left alone.
    /// </summary>
    private static void KeepSettings(JsonObject board, JsonObject file)
    {
        if (board["board"] is not JsonObject mine) return;
        var settings = file["board"] as JsonObject;
        if (settings == null) file["board"] = settings = new JsonObject();
        foreach (var (key, value) in mine)
            if (value != null) settings[key] = value.DeepClone();
    }

    /// <summary>A game written as code: read over the board, whose cells and players it names.</summary>
    public static (JsonObject? File, List<string> Problems) LayCode(JsonObject board, string code)
    {
        var laid = CodeChanges.Apply(File(board), code, over: true);
        if (laid.File == null) return (null, laid.Problems.Select(p => p.ToString()!).ToList());
        if (Moved(board, laid.File) is { } moved)
            return (null, new() { $"The board is accepted and stays as it is, but this code changes it ({moved}). Leave out board(...) and every " +
                                  "new, moved or removed Cell(...): use the cells there are, by name." });
        // (code that does not say where the deck starts gets the board's place)
        if (code.Contains("starts_at") && Number(laid.File["startingPosition"]) != Number(board["startingPosition"]))
            return (null, new() { $"The deck starts on \"{Label(board, Number(board["startingPosition"]))}\" on the accepted board, but this code " +
                                  $"starts it on \"{Label(laid.File, Number(laid.File["startingPosition"]))}\". Start it there and move the cards by rule." });
        laid.File["startingPosition"] = Number(board["startingPosition"]);
        foreach (var id in Kept(board).Select(k => k.ToString()))
            if (board["grid"]?[id] is JsonObject mine && laid.File["grid"]?[id] is JsonObject theirs) KeepLooks(mine, theirs);
        laid.File["players"] = Players(board, laid.File["players"] as JsonArray);
        KeepSettings(board, laid.File);
        return (laid.File, new());
    }

    /// <summary>The board's lines of code: the board, the players and the cells with their names (no deck: that is the AI's).</summary>
    public static string Code(JsonObject board)
    {
        var code = CodeWriter.Write(File(board), new CodeWriteOptions { Pictures = false, WaysToPlay = false });
        var deck = code.IndexOf("\n# ---- Deck", StringComparison.Ordinal);
        return deck < 0 ? code : code[..deck].TrimEnd() + "\n";
    }

    /// <summary>The board as a game file with nothing else in it.</summary>
    private static JsonObject File(JsonObject board)
    {
        var file = Bare(board);
        KeepSettings(board, file);
        return file;
    }

    private static JsonObject Bare(JsonObject board) => new()
    {
        ["name"] = "The board",
        ["width"] = board["width"]?.DeepClone(),
        ["height"] = board["height"]?.DeepClone(),
        ["startingPosition"] = Number(board["startingPosition"]),
        ["players"] = board["players"]?.DeepClone() ?? new JsonArray(),
        ["grid"] = board["grid"]?.DeepClone() ?? new JsonObject(),
        ["rules"] = new JsonArray(),
        ["startingDeck"] = new JsonArray(),
        ["manualTriggers"] = new JsonArray(),
    };

    /// <summary>The board's players sit where it says and are called what its labels call them; the rest is the game's (its sides).</summary>
    private static JsonArray Players(JsonObject board, JsonArray? game)
    {
        var players = new JsonArray();
        foreach (var seat in (board["players"] as JsonArray ?? new()).OfType<JsonObject>())
        {
            var said = game?.OfType<JsonObject>().FirstOrDefault(p => p["id"]?.ToString() == seat["id"]?.ToString());
            var player = (JsonObject)(said ?? seat).DeepClone();
            foreach (var key in new[] { "id", "role", "perspective" }) player[key] = seat[key]?.DeepClone();
            players.Add(player);
        }

        return players;
    }

    /// <summary>What of the board a game changed, in a few words (null: nothing).</summary>
    private static string? Moved(JsonObject board, JsonObject file)
    {
        if (Number(board["width"]) != Number(file["width"]) || Number(board["height"]) != Number(file["height"]))
            return $"it makes the board {file["width"]} by {file["height"]}";
        var (before, after) = (board["grid"] as JsonObject ?? new(), file["grid"] as JsonObject ?? new());
        foreach (var number in before.Select(c => c.Key).Union(after.Select(c => c.Key)))
        {
            var (mine, theirs) = (before[number] as JsonObject, after[number] as JsonObject);
            // A square neither side says anything about, or only one that says nothing about its shape
            if (Shape.All(s => Same(mine?[s], theirs?[s])) && Used(mine) == Used(theirs)) continue;
            return $"cell \"{mine?["label"] ?? theirs?["label"] ?? theirs?["name"] ?? number}\"";
        }

        return null;
    }

    private static string Label(JsonObject board, int cell) => board["grid"]?[cell.ToString()]?["label"]?.ToString() is { Length: > 0 } label ? label : $"cell {cell}";

    private static bool Used(JsonObject? cell) => !string.IsNullOrWhiteSpace(cell?["label"]?.ToString());

    private static bool Same(JsonNode? a, JsonNode? b) => Said(a) == Said(b);

    private static string Said(JsonNode? node) => node?.ToString() is { } text && text != "false" ? text : "";

    private static int Number(JsonNode? node) => int.TryParse(node?.ToString(), out var n) ? n : 0;

    /// <summary>The cells a grid key names: "5", "1-5", "6,8,10-12" (a merged area is its first cell).</summary>
    private static IEnumerable<int> CellsOf(string key, bool merged)
    {
        foreach (var part in key.Split(','))
        {
            var ends = part.Split('-');
            if (!int.TryParse(ends[0].Trim(), out var from)) continue;
            var to = ends.Length > 1 && int.TryParse(ends[1].Trim(), out var end) && !merged ? end : from;
            for (var i = from; i <= to && i - from < 200; i++) yield return i;
        }
    }
}

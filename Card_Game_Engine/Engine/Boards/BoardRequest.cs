using System.Text.Json;
using System.Text.Json.Nodes;

namespace Card_Game_Engine.Engine.Boards;

/// <param name="Boards">The boards that could be made, each different from the ones before it.</param>
/// <param name="Problems">What is wrong, for the AI that described them (only when no board could be made).</param>
/// <param name="Skip">Why this game's board is left to the build (null: it is not).</param>
/// <param name="Repeated">Nothing but boards the person was already shown came out.</param>
public record BoardsMade(List<MadeBoard> Boards, List<string> Problems, string? Skip, bool Repeated = false);

/// <summary>v0.54: the boards an AI described for a game's facts, made. Reads both as an AI writes them.</summary>
public static class BoardRequest
{
    private const int MostBoards = 3;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>The places of a game's facts; empty when there are none to read.</summary>
    public static List<BoardPlace> PlacesOf(JsonObject? facts) =>
        (facts?["places"] as JsonArray ?? new()).OfType<JsonObject>()
        .Where(p => !string.IsNullOrWhiteSpace(p["name"]?.ToString()))
        .Select(p => new BoardPlace(p["name"]!.ToString().Trim(), p["per"]?.ToString(), p["sees"]?.ToString(), p["start"]?.ToString())).ToList();

    /// <summary>How many the board is made for: the most who can play.</summary>
    public static int PlayersOf(JsonObject? facts)
    {
        var players = facts?["players"];
        static int Number(JsonNode? node) => int.TryParse(node?.ToString(), out var n) ? n : 0;
        return players is JsonObject said ? Math.Max(Number(said["max"]), Number(said["min"])) : Number(players);
    }

    public static bool RightFirst(JsonObject? facts)
    {
        var order = (facts?["turnOrder"]?.ToString() ?? "").ToLowerInvariant();
        return order.Contains("counter") || order.Contains("anti") || order.Contains("to the right");
    }

    /// <summary>Said to an AI that sent a board the person has already seen.</summary>
    public const string SameAgain = "This is exactly a board the person was already shown and did not take. Read what they want changed " +
                                    "again, and send a board that is different in that.";

    /// <summary>
    /// What a person sees of a board, whatever its name: its size, where the deck starts, and each cell's place, size,
    /// label and look. Two boards that read the same are the same board.
    /// </summary>
    public static string Seen(JsonNode? grid, int width, int height, int start)
    {
        static string List(JsonNode? node) => node is JsonArray list ? string.Join(",", list.Select(n => n?.ToString()).Order()) : "";
        var cells = (grid as JsonObject ?? new()).Where(c => c.Value is JsonObject && c.Value["unused"]?.ToString() != "true")
            .Select(c => (Id: int.TryParse(c.Key, out var id) ? id : -1, Cell: (JsonObject)c.Value!))
            .Where(c => c.Cell["label"]?.ToString() is { Length: > 0 } || c.Cell["mergeTo"] != null).OrderBy(c => c.Id)
            .Select(c => $"{c.Id}:{c.Cell["label"]?.ToString().Trim().ToLowerInvariant()}:{c.Cell["mergeTo"]}:{c.Cell["visibility"]}:" +
                         $"{List(c.Cell["visibleTo"])}:{List(c.Cell["visibleToTeams"])}:{c.Cell["layout"]?.ToString() ?? "pile"}");
        return $"{width}x{height}@{start}|{string.Join("|", cells)}";
    }

    /// <summary>The same for a board as a game file holds it.</summary>
    public static string Seen(JsonObject board)
    {
        static int Number(JsonNode? node) => int.TryParse(node?.ToString(), out var n) ? n : 0;
        return Seen(board["grid"], Number(board["width"]), Number(board["height"]), Number(board["startingPosition"]));
    }

    private static string Seen(MadeBoard board) => Seen(board.Grid, board.Width, board.Height, board.StartingPosition);

    /// <param name="shown">The boards the person saw before: one that comes out the same is left out.</param>
    public static BoardsMade Make(JsonObject? facts, JsonNode? boards, IEnumerable<JsonObject>? shown = null)
    {
        var before = (shown ?? Enumerable.Empty<JsonObject>()).Select(Seen).ToHashSet();
        var again = false;
        var places = PlacesOf(facts);
        var players = PlayersOf(facts);
        if (BoardMaker.SkipReason(places, players) is { } skip) return new(new(), new(), skip);
        var plans = boards is JsonArray list ? list.ToList() : new List<JsonNode?> { boards };
        var made = new List<MadeBoard>();
        var problems = new List<string>();
        foreach (var node in plans.Where(p => p != null).Take(MostBoards))
        {
            BoardPlan? plan;
            try
            {
                plan = node!.Deserialize<BoardPlan>(Json);
            }
            catch (JsonException e)
            {
                problems.Add($"A board could not be read ({e.Path}): \"side\" and \"middle\" are lists of rows, a row is a list of {{\"place\": ...}}.");
                continue;
            }

            var result = BoardMaker.Make(plan, places, players, RightFirst(facts));
            if (result.Board is not { } board)
            {
                problems.AddRange(result.Problems.Select(p => string.IsNullOrWhiteSpace(plan?.Name) ? p : $"{plan.Name}: {p}"));
                continue;
            }

            board = board with { Plan = node!.DeepClone() };
            // Two boards that come out the same are one
            if (made.Any(m => Seen(m) == Seen(board))) continue;
            if (before.Contains(Seen(board)))
            {
                again = true;
                continue;
            }

            made.Add(made.Any(m => m.Name.Equals(board.Name, StringComparison.OrdinalIgnoreCase))
                ? board with { Name = $"{board.Name} {made.Count + 1}" } : board);
        }

        if (made.Count == 0 && again) problems.Add(SameAgain);
        if (made.Count == 0 && problems.Count == 0) problems.Add("No board was described.");
        return new(made, made.Count > 0 ? new() : problems, null, made.Count == 0 && again);
    }
}

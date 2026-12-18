using System.Text;
using System.Text.Json.Nodes;

namespace Card_Game_Engine.Services;

/// <summary>
/// What the AI is told about the app's ready-made decks (v0.44): one short sheet per deck with its id, how many
/// cards it has and the card values rules can read. With it the AI writes "deck": "cards-40" instead of listing
/// every card, and the browser fills in the cards and their pictures (ai-deck.ts). The server itself never
/// plays from a deck file: a game that reaches it already holds its cards.
/// </summary>
public static class DeckSheets
{
    private static readonly string[] Ranks =
        { "Ace", "2", "3", "4", "5", "6", "7", "8", "9", "10", "Jack", "Queen", "King", "Joker" };

    private static readonly string[] Suits = { "Hearts", "Diamonds", "Clubs", "Spades" };

    private static string? _sheets;

    /// <summary>The section for the AI's instructions; empty when the deck files can't be found.</summary>
    public static string Build(string contentRoot)
    {
        if (_sheets != null) return _sheets;
        var folder = new[]
        {
            Path.Combine(contentRoot, "ClientApp", "src", "assets", "decks"),
            Path.Combine(contentRoot, "wwwroot", "assets", "decks"),
        }.FirstOrDefault(Directory.Exists);
        if (folder == null) return _sheets = "";

        var lines = new List<string>();
        try
        {
            var index = JsonNode.Parse(File.ReadAllText(Path.Combine(folder, "index.json"))) as JsonArray;
            foreach (var entry in index?.OfType<JsonObject>() ?? Enumerable.Empty<JsonObject>())
            {
                var id = entry["id"]?.ToString();
                var path = Path.Combine(folder, entry["file"]?.ToString() ?? "");
                if (string.IsNullOrEmpty(id) || !File.Exists(path)) continue;
                if (JsonNode.Parse(File.ReadAllText(path)) is JsonObject deck) lines.Add(Sheet(id, deck));
            }
        }
        catch (Exception e) when (e is IOException or System.Text.Json.JsonException or InvalidOperationException or FormatException)
        {
            return _sheets = "";
        }

        if (lines.Count == 0) return _sheets = "";
        return _sheets = """
            # READY-MADE DECKS

            When one of these decks is exactly the cards the game is played with, write `"deck": "<id>"` at the top
            level and leave out `"startingDeck"`: the app puts in the cards, their values and their pictures, and
            your reply is much shorter. Rules read the card values listed here by these names. A game may still add
            card variables of its own (what a card is worth). With a deck that lists values of its own (not "standard
            values") also leave out `"cardColumns"`; with a standard one you may still write `"cardColumns"` to give
            ranks other numbers. When no deck fits, list the cards yourself as before.

            """ + string.Join("\n", lines) + "\n";
    }

    private static string Sheet(string id, JsonObject deck)
    {
        var cards = deck["startingDeck"] as JsonArray ?? new JsonArray();
        var text = new StringBuilder($"- `{id}` ({deck["name"]}): {cards.Count} cards. {deck["description"]}");
        if (deck["cardColumns"] is JsonObject columns)
        {
            foreach (var key in new[] { "rank", "suit", "color" })
            {
                if (columns[key] is not JsonObject column) continue;
                var standard = key == "rank" ? "Rank" : key == "suit" ? "Suit" : "Color";
                if (column["off"]?.GetValue<bool>() == true)
                {
                    text.Append($" No [{standard}].");
                    continue;
                }
                var options = (column["options"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
                if (options.Count == 0) continue;
                text.Append($" this.{column["name"] ?? standard}: {Options(options)}.");
            }
        }
        else
        {
            var values = cards.OfType<JsonObject>().Select(c => c["value"]?.GetValue<int>() ?? 0).Distinct().OrderBy(v => v);
            var suits = cards.OfType<JsonObject>().Select(c => c["suit"]?.GetValue<int>() ?? 0).Distinct().OrderBy(s => s);
            text.Append(" Standard values: this.Rank " +
                        string.Join(", ", values.Where(v => v is >= 1 and <= 14).Select(v => Ranks[v - 1])) + "; this.Suit " +
                        string.Join(", ", suits.Where(s => s is >= 1 and <= 4).Select(s => Suits[s - 1])) + "; this.Color Red, Black.");
        }
        var variables = (deck["variables"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
        if (variables.Count > 0)
            text.Append(" Card variables it brings: " +
                        string.Join(", ", variables.Select(v => $"this.{v["name"]} = {v["initialValue"]}")) + ".");
        return text.ToString();
    }

    /// <summary>"0 to 9 (numbers 0 to 9), Skip 20, Wild 50": a run of options named like their numbers is said once.</summary>
    private static string Options(List<JsonObject> options)
    {
        var parts = new List<string>();
        for (var i = 0; i < options.Count;)
        {
            var j = i;
            while (j < options.Count && options[j]["name"]?.ToString() == options[j]["number"]?.ToString() &&
                   (j == i || Number(options[j]) == Number(options[j - 1]) + 1)) j++;
            if (j - i >= 3)
            {
                parts.Add($"{options[i]["name"]} to {options[j - 1]["name"]} (each its own number)");
                i = j;
                continue;
            }
            var name = options[i]["name"]?.ToString() ?? "";
            var number = options[i]["number"]?.ToString();
            parts.Add(number == null || number == name ? name : $"{name} (number {number})");
            i++;
        }
        return string.Join(", ", parts);
    }

    private static double Number(JsonObject option) =>
        double.TryParse(option["number"]?.ToString(), System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : double.NaN;
}

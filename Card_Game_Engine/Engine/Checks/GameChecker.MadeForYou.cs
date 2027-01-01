using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Names;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.49: things the builder made by itself ("Create automatically") carry <c>"madeForYou": true</c> until the person
/// looks at them. One warning each, so a guess nobody checked never goes unnoticed.
/// </summary>
public static partial class GameChecker
{
    private static readonly JsonSerializerOptions FileJson = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// One warning per thing tagged made-for-you: "game.Bonus was made for you: a number each player has, first used in
    /// Rule 2.1. Check it is what you meant.", with where the thing is and the "approve" fix.
    /// Generic: it reads the node at each named thing's place in the file (<see cref="NameUses"/>), so a kind added
    /// to <see cref="NameKinds"/> is covered with no code here. The warning is the person's to settle: the builder
    /// never sends one with the fix <see cref="GameCheck.Approve"/> to the AI.
    /// </summary>
    private static IEnumerable<GameCheck> MadeForYouChecks(CreateGame game)
    {
        JsonObject file;
        try
        {
            var text = JsonSerializer.Serialize(game, FileJson);
            if (!text.Contains("\"madeForYou\":true", StringComparison.Ordinal)) return Array.Empty<GameCheck>(); // most games: nothing to walk
            file = JsonNode.Parse(text)!.AsObject();
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return Array.Empty<GameCheck>();
        }

        var checks = new List<GameCheck>();
        foreach (var thing in NameUses.Of(file))
        {
            if (NodeAt(file, thing.At) is not JsonObject node || node["madeForYou"] is not JsonValue tag ||
                !tag.TryGetValue<bool>(out var made) || !made)
                continue;
            // "Rule 2.1 (Deal): Set Variable: value" is used in "Rule 2.1 (Deal)"
            var first = thing.Places.FirstOrDefault()?.Where is { } where ? $"first used in {PartOf(where)}" : "not used yet";
            checks.Add(new(CheckSeverityEnum.Warning,
                $"{NameGuess.Written(thing.Kind, thing.Name)} was made for you: {NameGuess.Describe(thing.Kind, node, thing.Of)}, {first}. " +
                "Check it is what you meant.", thing.At, GameCheck.Approve));
        }

        return checks;
    }

    /// <summary>
    /// The part a place is in, without what in it uses the name: "Rule 10.3 (No winner: redeal): Set Variable: value"
    /// gives "Rule 10.3 (No winner: redeal)". A description may hold ": " itself, so a bracket is read to its end.
    /// </summary>
    private static string PartOf(string where)
    {
        var depth = 0;
        for (var i = 0; i < where.Length - 1; i++)
        {
            if (where[i] == '(') depth++;
            else if (where[i] == ')') depth = Math.Max(0, depth - 1);
            else if (depth == 0 && where[i] == ':' && where[i + 1] == ' ') return where[..i];
        }

        return where;
    }

    /// <summary>The node a JSON pointer names ("/variables/3", ~1 for / and ~0 for ~ in a part), or null.</summary>
    private static JsonNode? NodeAt(JsonNode root, string pointer)
    {
        JsonNode? node = root;
        foreach (var raw in pointer.Split('/').Skip(1))
        {
            var part = raw.Replace("~1", "/").Replace("~0", "~");
            node = node switch
            {
                JsonObject o => o[part],
                JsonArray a when int.TryParse(part, out var i) && i >= 0 && i < a.Count => a[i],
                _ => null,
            };
            if (node == null) return null;
        }

        return node;
    }
}

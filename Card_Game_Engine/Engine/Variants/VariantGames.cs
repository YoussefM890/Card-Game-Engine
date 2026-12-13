using System.Text.Json;
using System.Text.Json.Nodes;

namespace Card_Game_Engine.Engine.Variants;

/// <summary>What the lobby shows of a variant.</summary>
public sealed record VariantChoice(string Id, string Name, string? Description);

/// <summary>
/// Variants for the code that holds games as objects (rooms, the checker, Simulate): the game is written out as
/// JSON, the variant laid over it by <see cref="VariantMerge"/>, and the result read back.
/// </summary>
public static class VariantGames
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>The game one variant plays (null with problems); an empty id is the game itself.</summary>
    public static (global::CreateGame? Game, List<string> Problems, List<string> Warnings) Of(global::CreateGame file, string? variantId)
    {
        if (file.Variants is not { Count: > 0 }) return (file, new(), new());
        try
        {
            // The game itself is a copy too: a room fills in what it loads (teams, ids), and the file the
            // variants were written against must stay as it was sent
            var result = VariantMerge.Resolve((JsonObject)JsonSerializer.SerializeToNode(file, Options)!, variantId);
            var game = result.Game?.Deserialize<global::CreateGame>(Options);
            // What the choice is called stays with every variant's game (the builder and the lobby read it)
            if (game != null) (game.VariantsLabel, game.BaseName) = (file.VariantsLabel, file.BaseName);
            return (game, result.Problems, result.Warnings);
        }
        catch (JsonException e)
        {
            return (null, new() { $"Variant \"{variantId}\" does not give a game that can be read: {e.Message}" }, new());
        }
    }

    /// <summary>
    /// Every way to play the file: the game itself (id "") and each variant, by name. For the checker, Simulate
    /// and the Library, which must look at each.
    /// </summary>
    public static List<VariantChoice> Choices(global::CreateGame file)
    {
        if (file.Variants is not { Count: > 0 }) return new();
        var choices = new List<VariantChoice> { new("", string.IsNullOrWhiteSpace(file.BaseName) ? "Standard" : file.BaseName.Trim(), null) };
        choices.AddRange(file.Variants.Where(v => !string.IsNullOrWhiteSpace(v.Id))
            .Select(v => new VariantChoice(v.Id, string.IsNullOrWhiteSpace(v.Name) ? v.Id : v.Name.Trim(), v.Description)));
        return choices;
    }
}

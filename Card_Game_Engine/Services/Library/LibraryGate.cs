using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Files;
using Card_Game_Engine.Engine.Variants;
using Card_Game_Engine.Models.Global;

namespace Card_Game_Engine.Services.Library;

/// <summary>
/// v0.62: the one gate into the Library. A game goes in only when this version of the app knows everything it says: read
/// loosely (as a room does) an unknown setting is dropped without a word, and the game then plays another way than its maker
/// meant. So it is read strictly here, and each way to play once more, put together. Then the builder's own checks.
/// </summary>
public static partial class LibraryGate
{
    public const int MaxTitle = 60, MaxDescription = 1500, MaxNote = 200, MaxTags = 8, MaxTag = 24;
    public const int MaxPictures = 4, MaxPictureBytes = 300_000;
    /// <summary>The longest game as text: as much as a room takes.</summary>
    public const int MaxGame = 4 * 1024 * 1024;

    /// <summary>What a game file may carry beside the game (see the page's withFileData): never part of the game.</summary>
    private static readonly string[] BesideTheGame = { "fileData", "madeWith", "inLibrary" };

    private static readonly JsonSerializerOptions Strict = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 64,
    };

    /// <summary>The draft as it goes in, or why it can't.</summary>
    /// <param name="check">False: only what the list needs is worked out (the app's own files, which our tests look after).</param>
    public static (LibraryReady? Ready, string? Why) Look(LibraryDraft given, bool check = true)
    {
        var draft = given with
        {
            Title = Line(given.Title), Description = given.Description.Trim(), Note = Line(given.Note) is { Length: > 0 } note ? note : null,
            Tags = given.Tags.Select(t => Line(t).ToLowerInvariant()).Where(t => t.Length > 0).Distinct().ToList(),
            Pictures = given.Pictures.Distinct().ToList(),
        };
        if (check && WrongWords(draft) is { } wrong) return (null, wrong);
        if (check && TooNew(draft.MadeWith) is { } newer) return (null, newer);

        var game = (JsonObject)draft.Game.DeepClone();
        foreach (var name in BesideTheGame) game.Remove(name);
        game["name"] = draft.Title;
        var json = game.ToJsonString();
        if (check && json.Length > MaxGame) return (null, "The game is too big for the Library (4 MB at most).");
        if (check && WhyNot(game) is { } why) return (null, why);

        CreateGame read;
        try
        {
            read = game.Deserialize<CreateGame>(Loose) ?? throw new JsonException("It is empty.");
        }
        catch (JsonException e)
        {
            return (null, $"The game can't be read: {e.Message}");
        }

        // A game with ways to play says its range of players ("2 to 4 players")
        var seats = VariantGames.Choices(read).Select(way => VariantGames.Of(read, way.Id).Game?.Players.Count ?? read.Players.Count)
            .Append(read.Players.Count).ToList();
        return (new LibraryReady(draft with { Game = game }, json, seats.Min(), seats.Max() > seats.Min() ? seats.Max() : null,
            read.Teams?.Count ?? 0, GameFiles.HashesOf(read).Order().ToList()), null);
    }

    private static readonly JsonSerializerOptions Loose = new(JsonSerializerDefaults.Web) { MaxDepth = 64 };

    /// <summary>What is too long or too many in a game's words (null: nothing).</summary>
    public static string? WrongWords(LibraryDraft draft)
    {
        if (draft.Title.Length == 0) return "Give the game a title.";
        if (draft.Title.Length > MaxTitle) return $"The title has {MaxTitle} letters at most.";
        if (draft.Description.Length > MaxDescription) return $"The description has {MaxDescription} letters at most; this one has {draft.Description.Length}.";
        if (draft.Note?.Length > MaxNote) return $"What you changed has {MaxNote} letters at most.";
        if (draft.Tags.Count > MaxTags) return $"A game has {MaxTags} kinds at most.";
        if (draft.Tags.FirstOrDefault(t => t.Length > MaxTag) is { } tag) return $"The kind \"{tag}\" is too long ({MaxTag} letters at most).";
        if (draft.Pictures.Count > MaxPictures) return $"A game has {MaxPictures} pictures at most.";
        return null;
    }

    /// <summary>Why a game made with this version of the app is too new here (null: it isn't, or it doesn't say).</summary>
    public static string? TooNew(string? madeWith) =>
        Version.TryParse(madeWith, out var made) && made > Version.Parse(AppVersion.Now)
            ? $"This game is too new for this app: it was made with v{made}, and this app is v{AppVersion.Now}."
            : null;

    /// <summary>Why this version of the app can't play the game as it was meant (null: it can).</summary>
    public static string? WhyNot(string json)
    {
        try
        {
            return JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { MaxDepth = 64 }) is JsonObject game ? WhyNot(game) : "It is no game.";
        }
        catch (JsonException)
        {
            return "Its text is damaged.";
        }
    }

    private static string? WhyNot(JsonObject game)
    {
        try
        {
            if (Unknown(game, null) is { } unknown) return unknown;
            foreach (var way in (game["variants"] as JsonArray ?? new JsonArray()).OfType<JsonObject>())
            {
                if (way["id"]?.GetValue<string>() is not { Length: > 0 } id) continue;
                var name = way["name"]?.GetValue<string>() ?? id;
                var whole = VariantMerge.Resolve(game, id);
                if (whole.Game == null) return $"The way to play \"{name}\" can't be put together: {string.Join(" ", whole.Problems)}";
                if (Unknown(whole.Game, name) is { } inWay) return inWay;
            }

            return GameChecker.Check(game.Deserialize<CreateGame>(Loose)!).FirstOrDefault(c => c.Severity == CheckSeverityEnum.Error)?.Message;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or NullReferenceException or KeyNotFoundException or ArgumentException or FormatException)
        {
            return "This version of the app can't read it.";
        }
    }

    /// <summary>What the game says that this version doesn't know, with where it is.</summary>
    private static string? Unknown(JsonObject game, string? way)
    {
        try
        {
            game.Deserialize<CreateGame>(Strict);
            return null;
        }
        catch (JsonException e)
        {
            var inWay = way == null ? "" : $" (way to play \"{way}\")";
            if (UnknownName().Match(e.Message) is not { Success: true } found) return $"Something in it can't be read{inWay}: {e.Message}";
            var where = Place(game, e.Path);
            return $"It uses something this app (v{AppVersion.Now}) doesn't know: \"{found.Groups[1].Value}\"{(where == null ? "" : $" in \"{where}\"")}{inWay}.";
        }
    }

    /// <summary>What the nearest thing around a place in the game is called ("$.rules[3].actions[0].x": the rule's description, for it has no name).</summary>
    private static string? Place(JsonNode? at, string? path)
    {
        string? name = null;
        var parts = PathPart().Matches(path ?? "").Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).ToList();
        foreach (var part in parts)
        {
            at = at switch
            {
                JsonArray list when int.TryParse(part, out var index) && index < list.Count => list[index],
                JsonObject one => one[part],
                _ => null,
            };
            if (at is not JsonObject here) continue;
            foreach (var word in new[] { "description", "name" })
                if (here[word] is JsonValue text && text.TryGetValue<string>(out var called) && called.Length > 0) name = called.Length > MaxTitle ? called[..MaxTitle] + "..." : called;
        }

        return name;
    }

    private static string Line(string? text) => Spaces().Replace(text ?? "", " ").Trim();

    [GeneratedRegex(@"[\s\p{Cc}]+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"JSON property '([^']{1,60})")]
    private static partial Regex UnknownName();

    [GeneratedRegex(@"\[(\d+)\]|\.([^.\[\]]+)")]
    private static partial Regex PathPart();
}

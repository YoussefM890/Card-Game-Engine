using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Card_Game_Engine.Services.Library;

/// <summary>Where a version of a Library game came from.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<VersionSourceEnum>))]
public enum VersionSourceEnum
{
    /// <summary>The app's own files brought it (assets/library).</summary>
    App = 0,

    /// <summary>The owner saved it on the page.</summary>
    Owner = 1,
}

/// <summary>v0.62: one saved state of a Library game, without the game itself. Never changed once it is there.</summary>
public sealed record LibraryVersion(int Number, DateTime At, VersionSourceEnum Source, string App, string? Note, string Title,
    string Description, IReadOnlyList<string> Tags, int Players, int? PlayersMax, int Teams, IReadOnlyList<string> Pictures, string Content);

/// <summary>v0.62: a Library game: who sees it, which of its versions is played, and all of them (the newest first).</summary>
/// <param name="Offered">A version the app's files brought while the owner has one of their own: the page asks which one it shall be.</param>
public sealed record LibraryGame(string Id, bool Everyone, string Added, int? Offered, LibraryVersion Current, IReadOnlyList<LibraryVersion> Versions);

/// <summary>What the owner (or the app's files) wants to put in: the game as JSON, its words, and the hashes of its pictures.</summary>
public sealed record LibraryDraft(string Title, string Description, IReadOnlyList<string> Tags, JsonObject Game, IReadOnlyList<string> Pictures)
{
    public string? Note { get; init; }

    /// <summary>The app version the game was made with, when it says so.</summary>
    public string? MadeWith { get; init; }
}

/// <summary>A draft that may go in: its exact text, and what the list says about it.</summary>
public sealed record LibraryReady(LibraryDraft Draft, string Json, int Players, int? PlayersMax, int Teams, IReadOnlyList<string> Files);

/// <summary>What came of a change.</summary>
public enum LibraryAnswerEnum
{
    Done = 0,

    /// <summary>The Library can't be changed on this server now.</summary>
    Closed = 1,

    /// <summary>There is no such game or version.</summary>
    NotFound = 2,

    /// <summary>It can't go in as it is; the text says why.</summary>
    Refused = 3,

    /// <summary>Files the game names aren't here yet: send them, then try again.</summary>
    FilesMissing = 4,

    /// <summary>The game was changed since the page read it.</summary>
    ChangedMeanwhile = 5,
}

public sealed record LibraryAnswer(LibraryAnswerEnum Kind, string? Text = null, LibraryGame? Game = null, IReadOnlyList<string>? Missing = null)
{
    public static LibraryAnswer Refused(string why) => new(LibraryAnswerEnum.Refused, why);
}

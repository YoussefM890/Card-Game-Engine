using System.Collections.Concurrent;
using Card_Game_Engine.Services.Library;

namespace Card_Game_Engine.Services;

/// <summary>
/// v0.61: whether each Library game still works with the app as it is now. Nobody keeps a list of that by hand: each game is
/// looked at like one that wants to go in (<see cref="LibraryGate"/>), once for each content.
/// </summary>
public class LibraryHealth
{
    private readonly LibraryStore _library;
    private readonly ConcurrentDictionary<string, Lazy<string?>> _known = new();

    public LibraryHealth(LibraryStore library) => _library = library;

    /// <summary>What is wrong with each game that doesn't work any more, by its id (empty: all work).</summary>
    /// <param name="hidden">Also the games only the owner sees.</param>
    public Dictionary<string, string> Problems(bool hidden = false) =>
        _library.Now.Games.Values.Where(g => hidden || g.Everyone).AsParallel().WithDegreeOfParallelism(2)
            .Select(g => (g.Id, Problem: Problem(g)))
            .Where(g => g.Problem != null).ToDictionary(g => g.Id, g => g.Problem!);

    private string? Problem(LibraryGame game) =>
        _known.GetOrAdd(game.Current.Content, _ => new Lazy<string?>(() =>
            _library.Text(game.Id, game.Current.Number) is { } text ? LibraryGate.WhyNot(text) : "Its text can't be read.")).Value;
}

using Card_Game_Engine.Engine.Files;
using Microsoft.Data.Sqlite;

namespace Card_Game_Engine.Services.Library;

/// <summary>v0.62: the whole Library as one file, out and back in.</summary>
public sealed partial class LibraryStore
{
    /// <summary>With changes that were never downloaded, the owner is reminded after this long.</summary>
    public static readonly TimeSpan RemindsAfter = TimeSpan.FromDays(30);

    // ---- Out ----

    /// <summary>Writes everything as a zip (see <see cref="LibraryZip"/>). Null when it is whole, else what to say.</summary>
    public string? WriteEverything(Stream to)
    {
        for (var again = 0; ; again++)
        {
            to.SetLength(0);
            var shown = _now;
            // (all in one look, so the list and its files belong together)
            if (Read(d => Tuple.Create(d.Games(), d.Removed(), d.NamedFiles())) is not var (games, removed, named)) return "The Library can't be read.";
            if (LibraryZip.Write(to, games, removed, named, Text, hash => Read(d => d.File(hash))?.File) is not { } lost) return null;
            // (a game that was deleted just now: once more without it)
            if (shown == _now || again == 2) return $"Not everything could be read ({lost}), so there is no file. The games that work can be downloaded one by one.";
        }
    }

    /// <summary>The owner has the file.</summary>
    public void Downloaded(DateTime at) => Try(d => d.SetMeta("downloaded", $"{at.ToUniversalTime():O}"));

    /// <summary>When everything was downloaded last, how many games were changed since, and whether it is time to do it again.</summary>
    public (DateTime? Last, int Changed, bool Remind) Downloads(DateTime now) => Read(d =>
    {
        DateTime? last = DateTime.TryParse(d.Meta("downloaded"), null, System.Globalization.DateTimeStyles.RoundtripKind, out var at) ? at : null;
        var (changed, first) = d.ChangedSince(last);
        return (last, changed, changed > 0 && now - (last ?? first ?? now) >= RemindsAfter);
    });

    // ---- Back in ----

    private string? Problem(LibraryZip zip, ZipGame game) => zip.Problem(game, MissingPicture);

    /// <summary>What putting this file back would do. Changes nothing.</summary>
    public List<ReturnGame> Compare(LibraryZip zip)
    {
        // (the checks take a moment, so they are done before anybody has to wait for the database)
        foreach (var game in zip.Said.Games.Where(g => _now.Games.GetValueOrDefault(g.Id)?.Current.Content != zip.Contents[(g.Id, g.Current)])) Problem(zip, game);
        return Read(d => Compare(zip, d)) ?? new();
    }

    private List<ReturnGame> Compare(LibraryZip zip, LibraryDatabase database) =>
        LibraryReturn.Compare(zip, database.Games(), database.Removed().Select(r => r.Id).ToHashSet(), database.Touched(), game => Problem(zip, game));

    /// <summary>
    /// Puts games of the file back, all the chosen ones or none. What the Library shows now stays under each game's versions,
    /// and a copy of the whole database is made first.
    /// </summary>
    /// <param name="chosen">The games, each with the version the Library showed when the owner decided.</param>
    public LibraryAnswer PutBack(LibraryZip zip, IReadOnlyDictionary<string, int?> chosen)
    {
        if (chosen.Count == 0) return LibraryAnswer.Refused("No game was chosen.");
        try
        {
            return Change(() =>
            {
                var plan = Compare(zip, _database).ToDictionary(g => g.Id);
                var at = DateTime.UtcNow;
                foreach (var (id, basedOn) in chosen)
                {
                    if (!plan.TryGetValue(id, out var game) || game.BasedOn != basedOn) throw new NotDone("The Library was changed in the meantime. Look at the file again.");
                    if (game.Blocked is { } blocked) throw new NotDone($"{game.Title}: {blocked}");
                    PutBack(zip, game, at);
                }

                if (_database.Games().GroupBy(g => g.Current.Title, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } twice)
                    throw new NotDone($"Two games would be called {twice.Key}. Put only one of them back.");
                return new LibraryAnswer(LibraryAnswerEnum.Done);
            }, copyFirst: true);
        }
        catch (NotDone e)
        {
            return LibraryAnswer.Refused(e.Message);
        }
        catch (Exception e) when (e is InvalidDataException or IOException or ObjectDisposedException)
        {
            _log.LogError(e, "A file of the whole Library could not be read again");
            return LibraryAnswer.Refused("The file could not be read again, so nothing was changed. Choose it once more.");
        }
    }

    private void PutBack(LibraryZip zip, ReturnGame game, DateTime at)
    {
        var there = _database.Games().Find(g => g.Id == game.Id);
        if (game.Kind == ReturnKindEnum.Hide)
        {
            _database.SetEveryone(game.Id, false);
            _database.Note(at, "hidden", game.Id, game.Title, there!.Current.Number);
            if (zip.Said.Games.All(g => g.Id != game.Id)) return;
        }

        var file = zip.Said.Games.Single(g => g.Id == game.Id);
        if (there == null)
        {
            _database.NotRemoved(file.Id);
            _database.AddGame(file.Id, game.Everyone, file.Added);
        }

        var numbers = (there?.Versions ?? Array.Empty<LibraryVersion>()).DistinctBy(v => v.Content).ToDictionary(v => v.Content, v => v.Number);
        foreach (var version in file.Versions.OrderBy(v => v.Number))
        {
            var content = zip.Contents[(file.Id, version.Number)];
            if (numbers.ContainsKey(content)) continue;
            if (zip.ReadyOf(file.Id, version) is not { } ready) throw new InvalidDataException($"{file.Id} {version.Number}");
            foreach (var hash in ready.Files.Concat(ready.Draft.Pictures).Distinct().Where(h => !_database.HasFile(h)))
            {
                var kept = zip.FileOf(hash) ?? throw new InvalidDataException(hash);
                _database.AddFile(hash, kept.Type, kept.Bytes, at);
            }

            if (version.Number == file.Current && WrongFiles(ready) is { } wrong) throw new NotDone($"{version.Title}: {wrong}");
            numbers[content] = _database.AddVersion(file.Id, ready, version.Source, version.App, content, version.At);
        }

        var shown = numbers[zip.Contents[(file.Id, file.Current)]];
        if (there == null || game.Kind == ReturnKindEnum.Changed)
        {
            _database.SetCurrent(file.Id, shown);
            _database.SetEveryone(file.Id, game.Everyone);
            // The app's own newer version isn't lost over it: the page asks, as after a push
            var apps = there is { Current.Source: VersionSourceEnum.App } && _database.Shipped(file.Id) == there.Current.Content && there.Current.Number > 0
                       && file.Versions.All(v => zip.Contents[(file.Id, v.Number)] != there.Current.Content);
            _database.SetOffered(file.Id, apps ? there!.Current.Number : null);
        }

        if (game.Kind != ReturnKindEnum.Hide) _database.Note(at, "put back from a file", file.Id, game.Title, shown);
    }

    /// <summary>Ends a change without any of it.</summary>
    private sealed class NotDone(string why) : Exception(why);
}

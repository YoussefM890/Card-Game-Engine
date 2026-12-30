using System.Text.Json.Serialization;

namespace Card_Game_Engine.Services.Library;

/// <summary>What putting a file of the whole Library back would do with one game.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReturnKindEnum>))]
public enum ReturnKindEnum
{
    /// <summary>The Library hasn't got the game: it comes with all its versions.</summary>
    New = 0,

    /// <summary>The same, and the owner had deleted it here.</summary>
    Deleted = 1,

    /// <summary>The Library shows another version: the file's takes its place, and the one here stays under its versions.</summary>
    Changed = 2,

    /// <summary>The Library shows the same, or the file's doesn't work any more: only versions it hasn't got are added.</summary>
    Versions = 3,

    /// <summary>The game is the same, and in the file only the owner saw it (or had deleted it).</summary>
    Hide = 4,
}

/// <param name="ByItself">What the page has ticked: true where the file has what was lost here, false where the Library may be ahead of it.</param>
/// <param name="BasedOn">The version the Library shows now (null: it hasn't got the game).</param>
/// <param name="Everyone">Who sees the game afterwards. Putting back never shows everyone a game that is hidden here.</param>
/// <param name="Versions">How many versions are added.</param>
/// <param name="Problem">Why the file's version doesn't work with this app any more. It comes only under the versions, or as a game only the owner sees.</param>
/// <param name="Blocked">Why the game can't be put back now.</param>
public sealed record ReturnGame(string Id, string Title, ReturnKindEnum Kind, bool ByItself, int? BasedOn, bool Everyone, DateTime FileAt, DateTime? HereAt,
    int Versions, string? Problem, string? Blocked);

/// <summary>v0.62: compares a file of the whole Library with the Library as it is.</summary>
public static class LibraryReturn
{
    /// <summary>The games that would change. The ones that are the same in both aren't listed.</summary>
    /// <param name="touched">The games somebody did something with here: a new Library (after the old one was lost) has none.</param>
    /// <param name="problem">Why the version the file shows doesn't work with this app.</param>
    public static List<ReturnGame> Compare(LibraryZip zip, IReadOnlyList<LibraryGame> here, IReadOnlySet<string> removed, IReadOnlySet<string> touched, Func<ZipGame, string?> problem)
    {
        var all = new List<ReturnGame>();
        foreach (var file in zip.Said.Games)
        {
            var there = here.FirstOrDefault(g => g.Id == file.Id);
            var shown = file.Versions.Single(v => v.Number == file.Current);
            var blocked = here.FirstOrDefault(g => g.Id != file.Id && string.Equals(g.Current.Title, shown.Title, StringComparison.OrdinalIgnoreCase)) is { } same
                ? $"Another game is called {same.Current.Title}. Give that one another title first." : null;
            if (there == null)
            {
                var deleted = removed.Contains(file.Id);
                var wrong = problem(file);
                all.Add(new ReturnGame(file.Id, shown.Title, deleted ? ReturnKindEnum.Deleted : ReturnKindEnum.New, !deleted && blocked == null, null, file.Everyone && wrong == null,
                    shown.At, null, file.Versions.Count, wrong, blocked));
                continue;
            }

            var contentsHere = there.Versions.Select(v => v.Content).ToHashSet();
            var contentsThere = file.Versions.Select(v => zip.Contents[(file.Id, v.Number)]).ToHashSet();
            var content = zip.Contents[(file.Id, file.Current)];
            var added = contentsThere.Count(c => !contentsHere.Contains(c));
            var everyone = there.Everyone && file.Everyone;
            var untouched = !touched.Contains(file.Id);
            ReturnGame Of(ReturnKindEnum kind, bool byItself, string? wrong = null, string? not = null) =>
                new(file.Id, there.Current.Title, kind, byItself && not == null, there.Current.Number, everyone, shown.At, there.Current.At, added, wrong, not);

            if (content != there.Current.Content)
            {
                // Ahead: the file goes on from what is shown here, or nobody did anything here since the Library began anew
                var ahead = !contentsHere.Contains(content) && (untouched || contentsThere.Contains(there.Current.Content));
                var wrong = problem(file);
                if (wrong == null) all.Add(Of(ReturnKindEnum.Changed, ahead && shown.Source == VersionSourceEnum.Owner, not: blocked));
                else if (added > 0) all.Add(Of(ReturnKindEnum.Versions, true, wrong) with { Everyone = there.Everyone });
            }
            else if (everyone != there.Everyone)
            {
                all.Add(Of(ReturnKindEnum.Hide, untouched));
            }
            else if (added > 0)
            {
                all.Add(Of(ReturnKindEnum.Versions, true));
            }
        }

        // A game of the app the owner had deleted is there again when a new Library began
        foreach (var gone in zip.Said.Removed.Where(r => zip.Said.Games.All(g => g.Id != r.Id)))
            if (here.FirstOrDefault(g => g.Id == gone.Id) is { Everyone: true } back && !touched.Contains(gone.Id))
                all.Add(new ReturnGame(gone.Id, back.Current.Title, ReturnKindEnum.Hide, true, back.Current.Number, false, gone.At, back.Current.At, 0, null, null));

        return all.OrderBy(g => g.Title, StringComparer.OrdinalIgnoreCase).ToList();
    }
}

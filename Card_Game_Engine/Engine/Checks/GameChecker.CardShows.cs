using System.Text.Json;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;

namespace Card_Game_Engine.Engine.Checks;

public static partial class GameChecker
{
    /// <summary>
    /// v0.55: the values drawn on the cards: a formula that can be worked out, a variable players may see, no more of them
    /// than a card has room for, names the app knows, and a bar that can be full. The Deck page shows or prevents the same
    /// beside the setting; a file written by hand or by an AI has only this.
    /// </summary>
    private static void CheckCardShows(Context c, List<GameCheck> checks)
    {
        var shows = c.Game.CardShows ?? new();
        if (shows.Count == 0) return;
        var cardVariables = (c.Game.Variables ?? new()).Where(v => v.Scope == VariableScopeEnum.Card).Concat(c.Columns.All).ToList();
        string NameOf(CardShow show) => !string.IsNullOrWhiteSpace(show.Name) ? show.Name.Trim() : show.Variable(cardVariables)?.Shown ?? "";
        string Title(int i) => $"On the card, value {i + 1}" + (NameOf(shows[i]) is { Length: > 0 } name ? $" ({name})" : shows[i].IsState ? $" ({CardShowNames.Look(shows[i].Look).Name})" : "");
        var kept = CardShow.Kept(shows).ToHashSet();
        for (var i = 0; i < shows.Count; i++)
        {
            var (show, name, at) = (shows[i], Title(i), $"/cardShows/{i}");
            if (show.IsState && string.IsNullOrWhiteSpace(show.Value) && string.IsNullOrWhiteSpace(show.When))
            {
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: it doesn't say while what is true a card looks like this, e.g. this.Frozen > 0 (when).", $"{at}/when"));
                continue;
            }

            if (show.IsState && IsNotNormal(show.When))
            {
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: a state has no normal; say while what is true a card looks like this, e.g. this.Frozen > 0 (when).", $"{at}/when"));
                continue;
            }

            if (!kept.Contains(show) && (show.IsState || !string.IsNullOrWhiteSpace(show.Value)))
            {
                checks.Add(new(CheckSeverityEnum.Warning, $"{name}: a card shows {CardShow.Most} values and {CardShow.MostStates} states at most, so this one is left out.", at));
                continue;
            }

            if (string.IsNullOrWhiteSpace(show.Value) && !show.IsState)
            {
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: it doesn't say which value it shows, e.g. this.Health.", at));
                continue;
            }

            foreach (var formula in new[] { show.Value, show.Normal, show.Full, show.Empty, IsNotNormal(show.When) ? null : show.When })
                if (!string.IsNullOrWhiteSpace(formula) && Expression.LooksLikeFormula(formula))
                    CheckFormula(c, name, formula, checks);
            if (RoomCardShow.HiddenIn(show, cardVariables, c.Columns, c.FormulaNames, c.Game.Functions) is { } variable)
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{name}: players may not see {variable.Name.Trim()}, so the cards don't show {(show.IsState ? "this state, which would tell it" : "it")}. Tick \"Players can see it\" for {variable.Name.Trim()} on the Deck page, or take it off the cards.", at));
            CheckShowNames(show, name, at, checks);
        }

        CheckShowPlaces(shows, kept, NameOf, Title, checks);
        CheckShownNumbers(c, shows, Title, checks);
    }

    private static bool IsNotNormal(string? when) =>
        string.Equals(when?.Trim(), CardShow.WhenNotNormal, StringComparison.OrdinalIgnoreCase);

    /// <summary>Settings the browser would quietly leave out: a look, place, effect or drawing that isn't there, colors that are none.</summary>
    private static void CheckShowNames(CardShow show, string name, string at, List<GameCheck> checks)
    {
        void Say(string setting, string message) => checks.Add(new(CheckSeverityEnum.Warning, $"{name}: {message}", $"{at}/{setting}"));
        void Known(string setting, string what, string? given, string instead)
        {
            if (!string.IsNullOrWhiteSpace(given) && !CardShowNames.Of(setting).Contains(given))
                Say(setting, $"there is no {what} \"{given}\", so {instead}. {CardShowNames.Instead(setting, given)}".TrimEnd());
        }

        const string usual = "the look's own is used";
        Known("look", "look", show.Look, "it is drawn as a badge");
        Known("at", "place", show.At, usual);
        Known("shape", "shape", show.Shape, usual);
        Known("icon", "icon", show.Icon, usual);
        Known("travel", "way to change", show.Travel, usual);
        Known("higher", "meaning of \"higher\"", show.Higher, "more counts as good");
        Known("numberAt", "place for its number", show.NumberAt, usual);
        Known("colorMode", "way to color", show.ColorMode, usual);
        foreach (var (setting, effects, when) in new[] { ("down", show.Down, "down"), ("up", show.Up, "up") })
        {
            foreach (var effect in (effects ?? new()).Distinct()) Known(setting, "effect", effect, "it is left out");
            if (effects?.Distinct().Count() > CardShowNames.MostEffects)
                Say(setting, $"{CardShowNames.MostEffects} effects at most play when it goes {when}; the others are left out.");
        }

        var look = CardShowNames.Look(show.Look);
        if (look.Places != null && show.At != null && CardShowNames.Places.Contains(show.At) && !look.Places.Contains(show.At))
            Say("at", $"{look.Name} can't lie at the {show.At}, so it lies at the {look.At}. It can be {string.Join(", ", look.Places)}.");
        if (show.Colors != null && (show.Colors.Count != 3 || show.Colors.Any(color => !System.Text.RegularExpressions.Regex.IsMatch(color ?? "", "^#[0-9a-fA-F]{6}$"))))
            Say("colors", $"its colors are three like #2fae62, from full to empty, so {usual}.");
        if (show.Words != null && show.Words.Count != CardShowNames.LevelWords)
            Say("words", $"its words are {CardShowNames.LevelWords}, from above full to empty (Mighty, Strong, Hurt, Critical, Gone), so {usual}.");
    }

    /// <summary>Two values in one place: the second one hides the first.</summary>
    private static void CheckShowPlaces(List<CardShow> shows, HashSet<CardShow> kept, Func<CardShow, string> nameOf, Func<int, string> title, List<GameCheck> checks)
    {
        static string? Place(CardShow show)
        {
            var look = CardShowNames.Look(show.Look);
            if (look.At == null || (show.X ?? 0) != 0 || (show.Y ?? 0) != 0) return null; // the whole card, or moved by hand
            var at = CardShowNames.Places.Contains(show.At) ? show.At : null;
            return at != null && look.Places?.Contains(at) != false ? at : look.At;
        }

        for (var i = 1; i < shows.Count; i++)
            for (var j = 0; j < i; j++)
                if (kept.Contains(shows[i]) && kept.Contains(shows[j]) && Place(shows[i]) is { } place && place == Place(shows[j]))
                {
                    var other = nameOf(shows[j]) is { Length: > 0 } name ? name : $"value {j + 1}";
                    checks.Add(new(CheckSeverityEnum.Warning, $"{title(i)}: it sits at the {place}, where {other} already is, so one hides the other. Give one of them another place.", $"/cardShows/{i}/at"));
                    break;
                }
    }

    /// <summary>What the deck's cards show at the start, worked out by the engine: a bar nothing fills, a word where only numbers go.</summary>
    private static void CheckShownNumbers(Context c, List<CardShow> shows, Func<int, string> title, List<GameCheck> checks)
    {
        if (c.Game.StartingDeck.Count == 0) return;
        CardShowsResult result;
        try
        {
            // a game of its own: loading it writes on it
            var copy = JsonSerializer.Deserialize<global::CreateGame>(JsonSerializer.Serialize(c.File, FileJson), FileJson)!;
            for (var i = 0; i < copy.CardShows!.Count; i++) copy.CardShows[i].Id = i + 1; // a file written by hand may give none
            result = CardShowReport.For(copy);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return; // a game that doesn't load is told about elsewhere
        }

        for (var i = 0; i < shows.Count; i++)
        {
            var show = shows[i];
            var at = $"/cardShows/{i}";
            if (result.Problems.TryGetValue(i + 1, out var problem))
            {
                if (!checks.Any(check => check.Severity == CheckSeverityEnum.Error && check.Message.StartsWith(title(i), StringComparison.Ordinal)))
                    checks.Add(new(CheckSeverityEnum.Error, $"{title(i)}: it can't be worked out for a card: {problem}", at));
                continue;
            }

            var look = CardShowNames.Look(show.Look);
            var values = result.Cards.SelectMany(card => card.Where(v => v.Id == i + 1)).ToList();
            if (values.Count == 0 || !look.NeedsFull && !look.Digits) continue;
            if (values.Find(v => v.Number == null) is { } word)
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{title(i)}: it shows words ({word.Text}), and {look.Name} is for numbers. Pick a look that writes words, like Edge tab, Badge or Hanging flag.", $"{at}/look"));
            else if (look.NeedsFull && values.All(v => (v.Full ?? 0) <= (v.Empty ?? 0)))
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{title(i)}: {look.Name} shows a part of full, and nothing says what full is: the cards start at {values[0].Number:0}. Fill in \"Full at\" (full), or give the variable a Max.", $"{at}/full"));
        }
    }

    /// <summary>What each deck card shows when the game starts, the values numbered as the game lists them (from 1); null: the game doesn't load.</summary>
    private static CardShowsResult? ShownAtTheStart(Context c)
    {
        try
        {
            // a game of its own: loading it writes on it
            var copy = JsonSerializer.Deserialize<global::CreateGame>(JsonSerializer.Serialize(c.File, FileJson), FileJson)!;
            for (var i = 0; i < copy.CardShows!.Count; i++) copy.CardShows[i].Id = i + 1; // a file written by hand may give none
            return CardShowReport.For(copy);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return null;
        }
    }
}

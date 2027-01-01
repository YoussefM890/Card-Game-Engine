using Card_Game_Engine.Engine.Appearance;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Effects;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Files;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.57: a game's own files, its sounds and music, and the colors, icons and sounds its rules pick. Nothing here stops a
/// game (a sound that isn't there is not heard), so a name nobody added yet is only a tip: an AI can name a sound but not
/// make one, and the builder keeps a place for it.
/// </summary>
public static partial class GameChecker
{
    private static void CheckLookAndSound(Context c, List<GameCheck> checks)
    {
        var files = c.Game.Files;
        foreach (var (id, file) in files ?? new())
            if (GameFiles.Wrong(id, file) is { } wrong)
                checks.Add(new(CheckSeverityEnum.Warning, $"The file \"{file?.Name ?? id}\" can't be used: {wrong}."));
        if (files?.Count > GameFiles.MaxFiles)
            checks.Add(new(CheckSeverityEnum.Warning, $"The game has {files.Count} files of its own, and {GameFiles.MaxFiles} is the most; the last ones are left out."));

        if (GameFiles.TotalOf(files) is var total && total > GameFiles.MaxTotal)
            checks.Add(new(CheckSeverityEnum.Warning,
                $"The game's own files are {total / 1_000_000d:0.#} MB together, and {GameFiles.MaxTotal / 1_000_000} MB is the most; the last ones are left out."));

        var look = c.Game.Appearance;
        if (look?.TableShade is < 0 or > 90)
            checks.Add(new(CheckSeverityEnum.Warning, $"The table's shade is {look.TableShade}; it goes from 0 (the picture as it is) to 90 (nearly black)."));
        foreach (var (what, sound) in look?.Sounds ?? new())
        {
            var known = SoundCatalog.Heard.FirstOrDefault(e => e.Id == what);
            if (known == null)
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"The look has a sound for \"{what}\", which is nothing the app makes a sound for ({string.Join(", ", SoundCatalog.Heard.Select(e => e.Id))})."));
            else CheckSound(c, $"The sound for \"{known.Name}\"", sound, "the app's own is heard", checks);
        }

        foreach (var problem in AnimationCatalog.Problems(look)) checks.Add(new(CheckSeverityEnum.Warning, problem));

        if (look?.Music is { Length: > 0 } music && music != SoundCatalog.None)
        {
            var tune = GameFiles.Find(files, music);
            if (tune is { File.Kind: GameFiles.Picture })
                checks.Add(new(CheckSeverityEnum.Warning, $"The game's music is \"{music}\", which is a picture."));
            else if (tune is not { File.HasFile: true })
                checks.Add(new(CheckSeverityEnum.Tip, $"The game's music \"{music}\" has no file yet, so the app's tune plays. Add it on the page Look & sound."));
        }

        CheckBehindCards(c, checks);
        CheckEmptyCards(c, checks);
    }

    /// <summary>What is behind the cards: a word nobody knows is left out, so the card is drawn as the others.</summary>
    private static void CheckBehindCards(Context c, List<GameCheck> checks)
    {
        void Wrong(string whose, string? text, string then)
        {
            if (string.IsNullOrWhiteSpace(text) || BehindCard.Clean(text) != null) return;
            checks.Add(new(CheckSeverityEnum.Warning, $"{whose} has \"{text}\" behind it, which can't be: it takes {BehindCard.Words}; {then}."));
        }

        Wrong("Every card of the game", c.Game.Pictures?.Behind, "the usual card is drawn");
        Wrong("The game's card back", c.Game.Pictures?.BackBehind, "it is drawn as the game's cards");
        foreach (var cards in c.Game.StartingDeck.Where(card => !string.IsNullOrWhiteSpace(card.Behind)).GroupBy(card => card.Behind!))
        {
            Wrong($"The card {FirstOf(c, cards.ToList())}", cards.Key, "it is drawn as the game's other cards");
        }
    }

    /// <summary>What a deck card is called: its own name, else made from its rank and suit.</summary>
    private static string CardNameOf(Context c, Models.CreateGame.Classes.Card card) =>
        string.IsNullOrWhiteSpace(card.Name) ? c.Columns.CardName(card.Value, card.Suit) : card.Name.Trim();

    /// <summary>"Ghost" (and 3 more).</summary>
    private static string FirstOf(Context c, IReadOnlyList<Models.CreateGame.Classes.Card> cards)
    {
        return $"\"{CardNameOf(c, cards[0])}\"{(cards.Count > 1 ? $" (and {cards.Count - 1} more)" : "")}";
    }

    /// <summary>
    /// Cards whose name isn't written on them (showName) and that show nothing else when the game starts: no picture, no value,
    /// no state. Without a card behind them nobody sees them at all.
    /// </summary>
    private static void CheckEmptyCards(Context c, List<GameCheck> checks)
    {
        var pictures = c.Game.Pictures;
        var bare = c.Game.StartingDeck.Select((card, at) => (Card: card, At: at))
            .Where(x => !(x.Card.ShowName ?? pictures?.ShowName ?? true) && !HasFace(x.Card, pictures)).ToList();
        if (bare.Count == 0) return;
        if (c.Game.CardShows?.Count > 0)
        {
            if (ShownAtTheStart(c) is not { } shown) return;
            // (a yes/no is drawn while it is yes, and a value with a condition while that is true)
            bare.RemoveAll(x => x.At >= shown.Cards.Count || shown.Cards[x.At].Any(value => value.Text != "No" && !shown.Hidden[x.At].Contains(value.Id)));
        }

        const string instead = "Give it a picture or a value on it (Deck page), or let its name show.";
        foreach (var cards in bare.GroupBy(x => (BehindCard.Clean(x.Card.Behind) ?? BehindCard.Clean(pictures?.Behind)) == BehindCard.Nothing))
            checks.Add(new(CheckSeverityEnum.Tip, $"The card {FirstOf(c, cards.Select(x => x.Card).ToList())} shows nothing at all when the game starts: no name (showName), no picture and no value" +
                                                  (cards.Key ? ", and with nothing behind it nobody sees it on the table. " : ", only an empty card. ") + instead, $"/startingDeck/{cards.First().At}"));
    }

    /// <summary>It shows a picture, or its rank and suit. (Who asks for the checks may have left the pictures out: then every one named is there.)</summary>
    private static bool HasFace(Models.CreateGame.Classes.Card card, GamePictures? pictures)
    {
        var face = card.Face?.Trim() ?? "";
        if (face.Length == 0) return Models.Global.Classes.Card.StandardFace(card.Value, card.Suit).Length > 0;
        return face.StartsWith("std:", StringComparison.Ordinal) ||
               face.StartsWith("pic:", StringComparison.Ordinal) && (pictures?.Items is not { Count: > 0 } items || items.ContainsKey(face[4..]));
    }

    /// <summary>
    /// A rule's color, icon or sound: the name written there, or every name its formula may give (one put together from
    /// {formula} parts is known only while playing).
    /// </summary>
    private static void CheckPicked(Context c, string name, ElementDefinition step, ParameterDefinition setting, string value, List<GameCheck> checks)
    {
        value = value.Trim();
        if (value.Length == 0) return;
        if (value.Contains('{') && PickedValue.WithoutBraces(value) == value) return;
        if (PickedValue.IsName(value))
        {
            CheckPickedName(c, name, step, setting, value, checks);
            return;
        }

        var formula = PickedValue.WithoutBraces(value);
        var before = checks.Count(x => x.Severity == CheckSeverityEnum.Error);
        CheckFormula(c, name, formula, checks, chance: step is ActionDefinition);
        if (checks.Count(x => x.Severity == CheckSeverityEnum.Error) > before) return;
        var gives = Expression.TypeOf(formula, c.Schema, c.FormulaNames, words: c.Words);
        if (gives.Kind is not (FormulaKind.Unknown or FormulaKind.Text or FormulaKind.Choice))
            checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{setting.Display}\" takes {OneOf(setting.Picker!)}, and {value} gives {gives.Words}.", c.PlaceOf(value)));
        else
            foreach (var given in Expression.NamesGiven(formula, c.Schema, c.FormulaNames, words: c.Words))
                CheckPickedName(c, name, step, setting, given, checks);
    }

    private static string OneOf(string picker) => picker switch
    {
        ParameterPickers.Color => "a color", ParameterPickers.Icon => "an icon", ParameterPickers.Effect or ParameterPickers.Animation => "an effect",
        ParameterPickers.Ends => "hits, blocked or stopped", _ => "a sound",
    };

    private static void CheckPickedName(Context c, string name, ElementDefinition step, ParameterDefinition setting, string value, List<GameCheck> checks)
    {
        switch (setting.Picker)
        {
            case ParameterPickers.Color when value != PickedValue.None && !Colors.Is(value):
                checks.Add(new(CheckSeverityEnum.Warning, $"{name}: the color \"{value}\" is not one like #c0392b, so the {(setting.OfEffect ? "effect" : "message")} keeps its usual color."));
                break;
            case ParameterPickers.Icon when value != PickedValue.None && CardShowNames.Find("icon", value) == null:
                checks.Add(new(CheckSeverityEnum.Warning, $"{name}: there is no icon \"{value}\", so none is shown. {CardShowNames.Instead("icon", value)}".TrimEnd()));
                break;
            case ParameterPickers.Effect or ParameterPickers.Animation when value != PickedValue.None:
                var own = GameEffects.Find(c.Game.Effects, value);
                if (own == null && EffectCatalog.Kind(value) is not { } kind)
                    checks.Add(new(CheckSeverityEnum.Warning, $"{name}: there is no effect \"{value}\", so none is shown.{EffectCatalog.Instead(value, c.Game.Effects)}"));
                else if (setting.Picker == ParameterPickers.Effect && EffectCatalog.Kind(own?.Effect.Looks ?? value) is { OnValue: false } only)
                    checks.Add(new(CheckSeverityEnum.Tip, $"{name}: {only.Name} is made for the step Show Animation; when a number changes, attack, hit, projectile, area or heal show it better."));
                break;
            case ParameterPickers.Ends when value != PickedValue.None && EffectCatalog.Endings.All(e => e.Id != value):
                checks.Add(new(CheckSeverityEnum.Warning, $"{name}: an effect ends with hits, blocked or stopped, not with \"{value}\", so it hits."));
                break;
            case ParameterPickers.Sound:
                CheckSound(c, $"{name}: the sound", value, step.Id switch
                {
                    (int)ActionEnum.ShowMessage => "the usual message sound is heard",
                    (int)ActionEnum.MoveCard or (int)ActionEnum.SwapCards or (int)ActionEnum.ShuffleDeck or (int)ActionEnum.SortCards or (int)ActionEnum.ChangeVisibility => "the usual sound is heard",
                    _ => "nothing is heard there",
                }, checks);
                break;
        }
    }

    private static void CheckSound(Context c, string what, string? sound, string instead, List<GameCheck> checks)
    {
        if (string.IsNullOrWhiteSpace(sound) || SoundCatalog.Plays(sound, c.Game.Files) && SoundCatalog.Own(sound, c.Game.Files) is null or { File.HasFile: true }) return;
        checks.Add(SoundCatalog.Own(sound, c.Game.Files) is { File.Kind: GameFiles.Picture or GameFiles.Music } other
            ? new(CheckSeverityEnum.Warning, $"{what} is \"{sound}\", which is {(other.File.Kind == GameFiles.Music ? "the game's music: add it as a sound too" : "a picture")}.")
            : new(CheckSeverityEnum.Tip, $"{what} \"{sound}\" has no file yet, so {instead}. Add it on the page Look & sound. {SoundCatalog.Instead(sound, c.Game.Files)}".TrimEnd()));
    }
}

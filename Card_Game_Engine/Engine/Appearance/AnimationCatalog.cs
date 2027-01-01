namespace Card_Game_Engine.Engine.Appearance;

/// <summary>
/// v0.61: what the cards of a game do that people watch, and the ways a game may show each of them (Look &amp; sound,
/// Animations &amp; sounds): <see cref="GameAppearance.Animations"/>, the line's id → one of its choices. A line that is left
/// out is shown the app's way, as in every game before. A step with a look of its own keeps it. The browser has the same
/// lists (ClientApp/src/app/shared/card-moves/animations.ts); a test compares them.
/// How a choice is played: <see cref="Card_Game_Engine.Engine.Looks.Staging"/>.
/// </summary>
public static class AnimationCatalog
{
    public record Choice(string Id, string Name);

    /// <param name="Sound">What is heard with it: a key of <see cref="GameAppearance.Sounds"/>.</param>
    public record Line(string Id, string Name, string Sound, params Choice[] Choices)
    {
        public bool Has(string? choice) => Choices.Any(c => c.Id == choice);
    }

    public const string Move = "card.move", Deal = "card.deal", Swap = "card.swap", Shuffle = "card.shuffle", Turn = "card.turn",
        Sort = "card.sort", Value = "card.value";

    public const string None = "none", Fast = "fast", Glow = "glow", Glide = "glide", SlamsDown = "slams_down", Fades = "fades", AtOnce = "at_once",
        NoWaiting = "no_waiting";

    private static readonly Choice Still = new(None, "None"), Quick = new(Fast, "Fast");

    public static readonly IReadOnlyList<Line> Lines = new Line[]
    {
        new(Move, "A card moves", "card.place", Still, Quick, new(Glow, "Glow"), new(Glide, "Glide"), new(SlamsDown, "Slams down"), new(Fades, "Fades out and in")),
        new(Deal, "Cards are dealt", "card.deal", Still, Quick, new(AtOnce, "All at once")),
        new(Swap, "Two cards swap", "card.swap", Still, Quick),
        new(Shuffle, "Cards are shuffled", "card.shuffle", Still, Quick),
        new(Turn, "Change Visibility: a card turns over", "card.turn", Still, Quick),
        new(Sort, "Cards are put in order", "card.sort", Still, Quick),
        new(Value, "A number on a card changes", "card.value", Still, Quick, new(NoWaiting, "Counts, no waiting")),
    };

    /// <summary>The game's choice for a line, null for the app's way (also when it says something no line has).</summary>
    public static string? Of(GameAppearance? look, string line) =>
        look?.Animations?.GetValueOrDefault(line) is { } choice && Lines.First(l => l.Id == line).Has(choice) ? choice : null;

    /// <summary>What a game file says that is no line or no choice of it: such a line is shown the app's way.</summary>
    public static IEnumerable<string> Problems(GameAppearance? look)
    {
        foreach (var (id, choice) in look?.Animations ?? new())
        {
            var line = Lines.FirstOrDefault(l => l.Id == id);
            if (line == null)
                yield return $"The look has an animation for \"{id}\", which is nothing the cards do ({string.Join(", ", Lines.Select(l => l.Id))}).";
            else if (!line.Has(choice))
                yield return $"The animation \"{choice}\" is none for \"{line.Name}\" ({string.Join(", ", line.Choices.Select(c => c.Id))}); the app's way is shown.";
        }
    }
}

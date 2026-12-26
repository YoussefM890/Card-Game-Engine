using Card_Game_Engine.Engine.Actions;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Looks;

/// <summary>
/// v0.56: how a step's cards leave, travel and land. Looks only: no rule sees them and nothing changes when they are left
/// alone (0 = Automatic, the engine's own choice). A look is a setting like any other, marked
/// <see cref="ParameterDefinition.Look"/>, so the builder keeps a step's looks together under one small line and a later
/// step (a hit, a heal) brings its own the same way. How each one is drawn: ClientApp/src/app/shared/card-moves, which has
/// the same numbers (MoveLooksTests compares them). Sound: heard instead of the usual sound of the look (null: that one);
/// at which moment, the browser's card-moves/sounds.ts knows.
/// </summary>
public sealed record MoveLook(int Leaves = 0, int Travels = 0, int Lands = 0, string? Sound = null)
{
    public static readonly MoveLook Automatic = new();

    /// <summary>It goes where it is (fades, burns, shatters) instead of flying on.</summary>
    public bool Vanishes => Leaves > MoveLooks.SlidesOff || Lands == MoveLooks.Appears;
}

public static class MoveLooks
{
    public const int SlidesOff = 1, Fades = 2, Burns = 3, Shatters = 4;
    public const int Each = 1, PicksUp = 2, ShownBig = 3;
    public const int SlidesIn = 1, SlamsDown = 2, Appears = 3;

    /// <summary>The settings, for any step that moves cards.</summary>
    public static IEnumerable<ParameterDefinition> Parameters() => new ParameterDefinition[]
    {
        new()
        {
            Id = (int)P.Leaves, Key = "leaves", Display = "Leaves", Type = ParameterTypeEnum.Select, Default = "0", Look = true,
            Description = "How the cards go from where they lie. Looks only: the rules don't change.",
            Options = new()
            {
                new("0", "Automatic", "What fits: off a pile the top card slides away first"),
                new("1", "Slides off", "It slides off the place it lies on"),
                new("2", "Fades", "It fades away where it is"),
                new("3", "Burns", "It burns up where it is"),
                new("4", "Shatters", "It breaks into pieces where it is"),
            },
        },
        new()
        {
            Id = (int)P.Travels, Key = "travels", Display = "Travels", Type = ParameterTypeEnum.Select, Default = "0", Look = true,
            Description = "How several cards get there. Looks only: the rules don't change.",
            Options = new()
            {
                new("0", "Automatic", "What fits: cards from several places meet and leave as one stack"),
                new("1", "Each on its own", "One after the other") { Key = "each" },
                new("2", "One picks up the others", "The first card goes round and takes the others along (about 1.5 seconds in all)") { Key = "picks_up" },
                new("3", "All shown big", "All of them come to the middle of the table, big, then go on") { Key = "shown_big" },
            },
        },
        new()
        {
            Id = (int)P.Lands, Key = "lands", Display = "Lands", Type = ParameterTypeEnum.Select, Default = "0", Look = true,
            Description = "How the cards arrive. Looks only: the rules don't change.",
            Options = new()
            {
                new("0", "Automatic", "What fits: it slides into its place"),
                new("1", "Slides in", "It slides into its place"),
                new("2", "Slams down", "It comes from above and hits the table"),
                new("3", "Appears", "It is gone here and comes in there, without a flight"),
            },
        },
        SoundParameter("Heard as the cards slam down, else as they burn or shatter, else as they land"),
    };

    /// <summary>The sound a step's cards make, for a step that has other looks of its own or none (Swap Cards).</summary>
    public static ParameterDefinition SoundParameter(string when) =>
        PlaySoundAction.SoundParameter("Sound", $"{when}: one of the game's own sounds, one of the app's, none, or a formula giving one.", "The usual sound");

    /// <summary>What a step asks for (a number that isn't a look counts as Automatic).</summary>
    public static MoveLook Of(List<Parameter> parameters)
    {
        int Read(P id, int most) => RetrievalUtils.GetIntParameterValue(parameters, id) is { } n && n > 0 && n <= most ? n : 0;
        var look = new MoveLook(Read(P.Leaves, Shatters), Read(P.Travels, ShownBig), Read(P.Lands, Appears));
        return look == MoveLook.Automatic ? MoveLook.Automatic : look;
    }

    /// <summary>The same with the sound it names, for the step that runs now (<paramref name="step"/>: its name).</summary>
    public static MoveLook Of(Action action, ActionContext context, string step)
    {
        // Nobody hears a pretend game, nor a try at where a player's cards would fly
        var heard = !context.Room.IsPretend && !context.Room.RuleService.OnlyToFirstMove && action.Parameters.Any(p => p.Id == (int)P.Sound);
        var look = Of(action.Parameters);
        return heard ? look with { Sound = PlaySoundAction.Picked(action, context.Room, VariableActionParams.Formulas(context), step) } : look;
    }
}

using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>A sound a rule plays for players (null: everyone in the room), heard once the board reaches its step.</summary>
public record GameSound(string Sound, List<int>? PlayerIds, int Step);

/// <summary>
/// v0.57: plays one of the game's own sounds, or one of the app's, when the rule comes to it: thunder when the king
/// falls, a coin for each point.
/// </summary>
public class PlaySoundAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.PlaySound, Key = "playSound", Display = "Play Sound", OnlyTells = true,
        Feature = BuilderFeatures.Effects,
        Sentence = "Play “{sound}”[ for {players}][ for {teams}][ for {player}]",
        Description = "Plays a sound: one of the game's own (added under Look & sound) or one of the app's. Players who turned sounds off hear nothing.",
        Required = new() { new[] { (int)P.Sound } },
        Parameters = new List<ParameterDefinition> { SoundParameter("Sound", "One of the game's own sounds or of the app's, or a formula giving one.") }
            .Concat(ShowMessageAction.ToWhom("For")).ToList(),
    };

    public static ParameterDefinition SoundParameter(string display, string description, string? whenLeftOut = null) => new()
    {
        Id = (int)P.Sound, Key = "sound", Picker = ParameterPickers.Sound, Display = display, Description = description, WhenLeftOut = whenLeftOut,
        Look = whenLeftOut != null, // (what a sound step plays is what it does; a message's sound is how it looks)
    };

    /// <summary>
    /// The sound a step plays, null when none is picked or its formula gives a name nothing has. The host is told, without the
    /// name: it may come from a card they don't see (a name written as it is may still wait for its file: the checker says that).
    /// </summary>
    internal static string? Picked(Action action, Room room, Expressions.ExpressionContext formulas, string step) =>
        Picked(RetrievalUtils.GetStringParameterValue(action.Parameters, P.Sound)?.Trim(), room, formulas, step);

    internal static string? Picked(string? written, Room room, Expressions.ExpressionContext formulas, string step)
    {
        var sound = ShowMessageAction.Pick(written, formulas, step, ParameterPickers.Sound);
        if (sound == null || sound == written || Appearance.SoundCatalog.Plays(sound, room.Files)) return sound;
        room.ReportRuleProblem($"{step}: the sound", "its formula gives a name that no sound has");
        return null;
    }

    public void Execute(Action action, ActionContext context)
    {
        if (context.Room.IsPretend) return; // nobody hears it
        var formulas = VariableActionParams.Formulas(context);
        if (string.IsNullOrWhiteSpace(RetrievalUtils.GetStringParameterValue(action.Parameters, P.Sound))) throw new ArgumentException("Play Sound: no sound is picked.");
        if (Picked(action, context.Room, formulas, "Play Sound") is not { } sound || sound == Appearance.SoundCatalog.None) return;
        context.Room.PendingSounds.Add(new GameSound(sound, ShowMessageAction.Recipients(action, context.Room, context, formulas), context.Room.MotionStep));
    }
}

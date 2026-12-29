using System.Globalization;
using Card_Game_Engine.Engine.Timers;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>v0.61: timers of less than a second. (The builder says the same beside the box: short-timers.ts.)</summary>
public static partial class GameChecker
{
    private static string Seconds(double number) => number.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>Why so few seconds are too few (null: they aren't).</summary>
    private static string? TooShort(double? seconds) => seconds is not (> 0 and < TimerDefinition.LeastSeconds) ? null
        : $"{Seconds(seconds.Value)} seconds are too short, so it runs {Seconds(TimerDefinition.LeastSeconds)}: a tap takes about 0.1 seconds to reach everybody, " +
          "and most phones can't draw more than five steps a second.";

    private static double? PlainNumber(string? written) =>
        double.TryParse((written ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    private static void CheckShortTimer(TimerDefinition timer, List<(Action Step, Rule Rule, string Path)> steps, Action<CheckSeverityEnum, string, string?> say, List<GameCheck> checks)
    {
        if (TooShort(timer.PlainSeconds) is { } why && !Actions.TimerActionParams.StepsSayTheTime(timer, steps.Select(s => s.Step))) say(CheckSeverityEnum.Warning, why, "time");
        foreach (var (step, _, path) in steps.Where(s => s.Step.Id == (int)ActionEnum.StartTimer && timer.Is(Given(s.Step, P.Timer))))
            if (TooShort(PlainNumber(Given(step, P.Seconds))) is { } tooShort)
                checks.Add(new(CheckSeverityEnum.Warning, $"{path}: Start Timer, {timer.Name.Trim()}: {tooShort}"));

        // (0: none, or as the host chooses; null: nobody knows before it is played)
        if (LongestTime(timer, steps) is not (> 0 and < TimerDefinition.ShortUnder and var longest)) return;
        var limited = steps.Where(s => timer.Is(Given(s.Step, P.TimeLimit))).Select(s => s.Path).Distinct().ToList();
        if (limited.Count > 0)
            say(CheckSeverityEnum.Warning, $"nobody can answer in {Seconds(longest)} seconds, and it limits a question ({string.Join(", ", limited.Take(4))}). Give the question a timer of its own.", "time");
        else if (timer.Place != null && TimerPlaces.Of(timer) != TimerPlaces.Hidden || timer.Look != null || timer.LastSound is not (null or Appearance.SoundCatalog.None))
            say(CheckSeverityEnum.Tip, "a timer of less than a second is shown nowhere and makes no sound, whatever its place and its look are: nobody can read tenths of a second.", "place");
        if (timer.HostSets == true)
            say(CheckSeverityEnum.Warning, "the host isn't asked for the time of a timer of less than a second. For a choice of speeds, make an option and write its value in how long it runs.", "hostSets");
    }
}

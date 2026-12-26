using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Timers;

namespace Card_Game_Engine.Engine.Code;

public sealed partial class CodeWriter
{
    /// <summary>v0.60: game.Turn_Clock, player.Time_Bank: a timer on its owner, as a variable is written.</summary>
    internal static string Owned(TimerDefinition timer) => $"{(timer.Each ? "player" : "game")}.{GameNames.Identifier(timer.Name)}";

    private void Timers()
    {
        if (_file["timers"] is not JsonArray { Count: > 0 } timers) return;
        Section("Timers (clocks that rules start: start_timer; their end: @when(timer_ends(...)))");
        foreach (var (timer, i) in Indexed(timers))
        {
            var at = $"/timers/{i}";
            Mark(at);
            var made = _game.Timers![i];
            var args = new List<string> { _values.Code.GetValueOrDefault($"{at}/time") ?? Str(made.Time ?? "") };
            if (GameNames.Identifier(made.Name) != made.Name) args.Add($"name={Str(made.Name)}");
            if (made.Id != i + 1 || _options.AllIds) args.Add($"id={made.Id}");
            var atCell = TimerPlaces.Of(made) == TimerPlaces.Cell && made.Cell != null;
            foreach (var (key, value) in timer)
            {
                if (key is "id" or "name" or "time" or "each" || value is null) continue;
                var text = Text(value);
                var code = key switch
                {
                    "place" when atCell => null, // (cell= says it)
                    "place" when text != null => TimerPlaces.All.Contains(text) ? CardShowNames.InCode(text) : Str(text),
                    "look" when text != null => TimerLooks.Has(text) ? CardShowNames.InCode(text) : Str(text),
                    "shape" or "icon" when text != null => ShowName(key, text),
                    "colors" when value is JsonArray { Count: 3 } colors && colors.All(c => Text(c) != null && Text(c) == Text(colors[0])) => Str(Text(colors[0])!),
                    _ when text is "" => null,
                    _ => _values.Code.GetValueOrDefault($"{at}/{key}") ?? Literal(value),
                };
                if (code != null) args.Add($"{CodeNames.Snake(key)}={code}");
            }

            Line($"{Owned(made)} = {CodeReader.TimerWord}({string.Join(", ", args)})");
        }
    }
}

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Timers;

namespace Card_Game_Engine.Tests.Timers;

/// <summary>v0.60: the browser draws a timer's looks, the server tells the AI and the checker their names: one list, kept twice.</summary>
public class TimerLooksTests
{
    private static string Browser(string file, [CallerFilePath] string source = "") => File.ReadAllText(
        Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "Card_Game_Engine", "ClientApp", "src", "app", "shared", "table-value", file));

    private static IEnumerable<string> Quoted(string text) => Regex.Matches(text, "'([^']+)'").Select(m => m.Groups[1].Value);

    [Fact]
    public void The_looks_are_the_browsers()
    {
        var list = Regex.Match(Browser("table-value.ts"), @"TABLE_LOOKS = \[(.*?)\];", RegexOptions.Singleline).Groups[1].Value;
        Assert.Equal(Quoted(list).OrderBy(l => l), TimerLooks.All.Select(l => l.Id).OrderBy(l => l));
    }

    [Fact]
    public void So_are_the_places_and_the_usual_look()
    {
        var code = Browser("timers.ts");
        Assert.Equal(TimerPlaces.All.OrderBy(p => p), Quoted(Regex.Match(code, @"TIMER_PLACES = \[([^\]]+)\]").Groups[1].Value).OrderBy(p => p));
        Assert.Contains($"USUAL_LOOK = '{TimerLooks.Usual}'", code);
    }
}

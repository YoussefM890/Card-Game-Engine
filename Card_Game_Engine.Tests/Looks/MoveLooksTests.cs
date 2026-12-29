using System.Text.RegularExpressions;
using Card_Game_Engine.Engine;
using Card_Game_Engine.Engine.Looks;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Tests.Looks;

/// <summary>v0.56: the looks of a move and how long they take are the same here and in the browser's library.</summary>
public class MoveLooksTests
{
    private static string Browser(string file) => BrowserFile("src", "app", "shared", "card-moves", file);

    private static string BrowserFile(params string[] file)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        for (var at = new DirectoryInfo(Source()); at != null; at = at.Parent)
        {
            var path = Path.Combine([at.FullName, "Card_Game_Engine", "ClientApp", ..file]);
            if (File.Exists(path)) return File.ReadAllText(path);
        }

        throw new FileNotFoundException(Path.Combine(file), folder.FullName);
    }

    private static string Source([System.Runtime.CompilerServices.CallerFilePath] string path = "") => Path.GetDirectoryName(path)!;

    private static Dictionary<string, int> Numbers(string text, string name)
    {
        var body = Regex.Match(text, name + @"\s*=\s*\{(.*?)\} as const", RegexOptions.Singleline).Groups[1].Value;
        return Regex.Matches(Regex.Replace(body, @"/\*.*?\*/", "", RegexOptions.Singleline), @"(\w+):\s*(\d+)")
            .ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value));
    }

    [Fact]
    public void TheBrowserKnowsTheSameTimes()
    {
        var ms = Numbers(Browser("timing.ts"), "MOVE_MS");
        var here = new Dictionary<string, int>
        {
            ["slide"] = MotionTiming.SlideMs, ["slideOff"] = MoveTiming.SlideOffMs, ["stagger"] = MotionTiming.StaggerMs,
            ["staggerBudget"] = MotionTiming.StaggerBudgetMs, ["cardGap"] = MotionTiming.CardGapMs, ["cardBudget"] = MotionTiming.CardBudgetMs,
            ["flip"] = MotionTiming.FlipMs, ["sort"] = MotionTiming.SortMs, ["gather"] = MoveTiming.GatherMs, ["gathered"] = MoveTiming.GatheredMs,
            ["dealGap"] = MoveTiming.DealGapMs, ["dealBudget"] = MoveTiming.DealBudgetMs, ["dealRoom"] = MoveTiming.DealRoomMs, ["pickLift"] = MoveTiming.PickLiftMs, ["pickEach"] = MoveTiming.PickEachMs,
            ["pickBudget"] = MoveTiming.PickBudgetMs, ["bigIn"] = MoveTiming.BigInMs, ["bigGap"] = MoveTiming.BigGapMs,
            ["bigGapBudget"] = MoveTiming.BigGapBudgetMs, ["bigStay"] = MoveTiming.BigStayMs, ["bigStayBurns"] = MoveTiming.BigStayBurnsMs,
            ["bigOut"] = MoveTiming.BigOutMs, ["bigOutGap"] = MoveTiming.BigOutGapMs, ["bigOutBudget"] = MoveTiming.BigOutBudgetMs,
            ["catchGap"] = MoveTiming.CatchGapMs, ["catchBudget"] = MoveTiming.CatchBudgetMs,
            ["swap"] = MoveTiming.SwapMs, ["fade"] = MoveTiming.FadeMs, ["burn"] = MoveTiming.BurnMs, ["shatter"] = MoveTiming.ShatterMs,
            ["slam"] = MoveTiming.SlamMs, ["appear"] = MoveTiming.AppearMs, ["peek"] = MoveTiming.PeekMs,
        };
        Assert.Equal(MotionTiming.ShuffleMs, ms["split"] + ms["weave"]);
        foreach (var (name, value) in here) Assert.True(ms.TryGetValue(name, out var there) && there == value, $"{name}: {value} here, {ms.GetValueOrDefault(name)} in timing.ts");
        Assert.Equal(here.Count + 2, ms.Count);
    }

    /// <summary>One card from a pile, one each from six cells, a hand of 13, a deal to two empty hands, one each from ten piles: with every look the server waits until they lie there, and hardly longer.</summary>
    [Fact]
    public void AStepTakesAsLongHereAsOnTheBoard()
    {
        var times = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, int[]>>(BrowserFile("tests", "step-times.json"))!;
        Assert.Equal(80, times.Count);
        foreach (var (name, there) in times)
        {
            var look = name.Split(' ').Select(int.Parse).ToArray();
            CardMotion Move(int from, int cards = 1, bool spread = false, bool offPile = false, int? hand = null) => new(CardMotionKindEnum.Move, 0, from, hand ?? 9, cards, null,
                LandsAt: hand == null ? null : Enumerable.Range(0, cards).ToList(), Flying: cards, Leaves: look[0], Travels: look[1], Lands: look[2], Spread: spread, OffPile: offPile);
            var here = new[]
            {
                MoveTiming.StepMs([Move(0, offPile: true)]),
                MoveTiming.StepMs(Enumerable.Range(0, 6).Select(i => Move(i)).ToList()),
                MoveTiming.StepMs([Move(0, 13, spread: true)]),
                MoveTiming.StepMs([Move(0, 13, offPile: true, hand: 1), Move(0, 5, offPile: true, hand: 2)], new HashSet<int> { 1 }),
                MoveTiming.StepMs(Enumerable.Range(0, 10).Select(i => Move(i, offPile: true)).ToList()),
            };
            for (var i = 0; i < there.Length; i++) Assert.True(here[i] >= there[i] - 1 && here[i] <= there[i] + 60, $"look {name}, case {i}: {here[i]} here, {there[i]} on the board");
        }
    }

    /// <summary>v0.61: the same for a step the game shows fast, or all of it at once.</summary>
    [Theory]
    [InlineData("fast", MoveLooks.Quick)]
    [InlineData("atOnce", MoveLooks.AtOnce)]
    public void An_animation_takes_as_long_here_as_on_the_board(string name, int animation)
    {
        var there = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, double[]>>(BrowserFile("tests", "animation-times.json"))![name];
        List<CardMotion> Laid(int count, bool sameCell) => Enumerable.Range(0, count).Select(i => new CardMotion(CardMotionKindEnum.Move, 0, sameCell ? 1 : i, sameCell ? 100 + i : 9, 1, null,
            Flying: 1, OffPile: sameCell, Animation: animation)).ToList();
        var dealt = new[] { 13, 5 }.Select((cards, hand) => new CardMotion(CardMotionKindEnum.Move, 0, 1, hand + 2, cards, null,
            LandsAt: Enumerable.Range(0, cards).ToList(), Flying: cards, OffPile: true, Animation: animation)).ToList();
        var here = new[] { MoveTiming.StepMs(Laid(1, true)), MoveTiming.StepMs(Laid(64, true)), MoveTiming.StepMs(Laid(6, false)), MoveTiming.StepMs(dealt, new HashSet<int> { 2, 3 }) };
        for (var i = 0; i < there.Length; i++) Assert.True(here[i] >= there[i] - 1 && here[i] <= there[i] + 60, $"{name}, case {i}: {here[i]} here, {there[i]} on the board");
        Assert.Equal(4, there.Length);
    }

    [Theory]
    [InlineData("LEAVES", ActionParameterEnum.Leaves)]
    [InlineData("TRAVELS", ActionParameterEnum.Travels)]
    [InlineData("LANDS", ActionParameterEnum.Lands)]
    public void TheBrowserKnowsTheSameLooks(string name, ActionParameterEnum id)
    {
        var options = EngineRegistry.GetAction((int)ActionEnum.MoveCard)!.Definition.Parameters.Single(p => p.Id == (int)id).Options;
        Assert.Equal(options.Select(o => int.Parse((string)o.Value)), Numbers(Browser("looks.ts"), name).Values);
    }
}

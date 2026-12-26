using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Simulation;

/// <summary>What Simulate found, for the builder's Test page. Problems first, then numbers for the graphs.</summary>
public class SimulationReport
{
    /// <summary>Games asked for, and played (fewer when the time limit stopped the run).</summary>
    public int GamesAsked { get; init; }
    public int Games { get; init; }
    public bool TimedOut { get; init; }
    public double Seconds { get; init; }

    public int Finished { get; init; }
    public int Stuck { get; init; }
    public int HitMoveCap { get; init; }
    public int Crashed { get; init; }

    /// <summary>Moves (bot moves and button presses) and rule actions per game, one entry per game played.</summary>
    public List<int> Moves { get; init; } = new();
    public List<int> Actions { get; init; } = new();

    public List<CountItem> Endings { get; init; } = new();

    /// <summary>v0.58: how often each seat won ("Is my game fair?"), and with which bots.</summary>
    public Fairness Wins { get; init; } = new();

    /// <summary>v0.58: how bots that would think ahead decided where several players act at once (null: as their level says).</summary>
    public string? BotsNote { get; init; }

    public List<RuleStat> Rules { get; init; } = new();
    public List<CountItem> Buttons { get; init; } = new();
    public List<VariableStat> Variables { get; init; } = new();
    public List<CountItem> Problems { get; init; } = new();
    public List<CountItem> Traps { get; init; } = new();

    /// <summary>Games where a card went missing or was in two places, with the first such game.</summary>
    public int CardProblems { get; init; }
    public string? CardProblemExample { get; init; }

    public List<TestResult> Tests { get; init; } = new();

    /// <summary>The first few games that got stuck, hit the move cap or crashed.</summary>
    public List<GameExample> Examples { get; init; } = new();

    /// <summary>
    /// v0.41, Vary the options: the options of the games that got stuck, hit the move cap, crashed or failed a
    /// test, with how many games each set went wrong in. Null when the options weren't varied.
    /// </summary>
    public List<CountItem>? FailingOptions { get; init; }

    /// <summary>Vary the options: how many games were played with each option value ("Mode = Hard").</summary>
    public List<CountItem>? OptionValues { get; init; }

    internal static SimulationReport Build(global::CreateGame game, List<GameTest> tests, List<GameResult> results,
        int asked, double seconds, bool timedOut, string? botsNote = null)
    {
        // A throwaway room gives rule paths, variable names and owners exactly as the games had them.
        var room = new Room("sim-report");
        room.LoadGame(game);

        var played = results.Where(r => r.Outcome != GameOutcomeEnum.Unfinished).ToList();
        int Outcome(GameOutcomeEnum o) => played.Count(r => r.Outcome == o);

        return new SimulationReport
        {
            GamesAsked = asked,
            Games = played.Count,
            TimedOut = timedOut,
            Seconds = Math.Round(seconds, 1),
            Finished = Outcome(GameOutcomeEnum.Finished),
            Stuck = Outcome(GameOutcomeEnum.Stuck),
            HitMoveCap = Outcome(GameOutcomeEnum.MoveCap),
            Crashed = Outcome(GameOutcomeEnum.Crashed),
            Moves = played.Select(r => r.Moves).ToList(),
            Actions = played.Select(r => r.Actions).ToList(),
            Endings = Counts(played.Where(r => r.Ending != null).Select(r => r.Ending!)),
            Wins = Fairness.Of(room, played),
            BotsNote = botsNote,
            Rules = RuleStats(room, played),
            Buttons = played.SelectMany(r => r.Buttons)
                .GroupBy(b => b.Key)
                .Select(g => new CountItem(g.Key, g.Sum(b => b.Value), g.Count()))
                .OrderByDescending(b => b.Count).ToList(),
            Variables = VariableStats(room, played),
            Problems = Counts(played.SelectMany(r => r.Problems)),
            Traps = Counts(played.SelectMany(r => r.Traps)),
            CardProblems = played.Count(r => r.CardProblem != null),
            CardProblemExample = played.FirstOrDefault(r => r.CardProblem != null) is { } c
                ? $"Game {c.Number}: {c.CardProblem}"
                : null,
            Tests = tests.Select((t, i) => TestResult.Of(t, i, played)).ToList(),
            Examples = played.Where(r => r.Example != null).Take(3).Select(r => r.Example!).ToList(),
            FailingOptions = played.Any(r => r.Options != null)
                ? Counts(played.Where(r => r.Options != null && r.WentWrong).Select(r => r.Options!))
                : null,
            OptionValues = played.Any(r => r.Options != null)
                ? Counts(played.Where(r => r.Options != null).SelectMany(r => r.Options!.Split(", ")))
                    .OrderBy(c => c.Text).ToList()
                : null,
        };
    }

    /// <summary>How many times each text came up, and in how many games (one game counts each text once).</summary>
    private static List<CountItem> Counts(IEnumerable<string> texts) =>
        texts.GroupBy(t => t).Select(g => new CountItem(g.Key, g.Count(), g.Count()))
            .OrderByDescending(c => c.Count).ToList();

    private static List<RuleStat> RuleStats(Room room, List<GameResult> played)
    {
        // Rules are matched by their place in the game (each game had its own copy of them).
        var byPath = new Dictionary<string, (int Fired, int Games)>();
        foreach (var result in played)
        {
            foreach (var (rule, count) in result.Rules)
            {
                var path = result.Paths.GetValueOrDefault(rule);
                if (path == null) continue;
                var (fired, games) = byPath.GetValueOrDefault(path);
                byPath[path] = (fired + count, games + 1);
            }
        }

        return room.AllRules().Select(r =>
        {
            var (fired, games) = byPath.GetValueOrDefault(r.Path);
            return new RuleStat(r.Path, room.RuleNumber(r.Rule) ?? r.Path, room.RuleTitle(r.Rule), fired, games);
        }).ToList();
    }

    private static List<VariableStat> VariableStats(Room room, List<GameResult> played)
    {
        var stats = new List<VariableStat>();
        foreach (var def in room.Variables.Where(v => v.Scope != VariableScopeEnum.Card))
        foreach (var owner in VariableStore.OwnersOf(def, room.Players, room.Teams))
        {
            var tracks = played.Select(r => r.Variables.GetValueOrDefault((def.Id, owner))).Where(t => t != null).ToList();
            if (tracks.Count == 0) continue;
            var numbers = tracks.Where(t => t!.EndNumber != null).Select(t => t!.EndNumber!.Value).ToList();
            stats.Add(new VariableStat(
                def.Name + Simulator.OwnerSuffix(room, def, owner),
                tracks.Where(t => t!.Min != null).Select(t => t!.Min!.Value).DefaultIfEmpty().Min(),
                tracks.Where(t => t!.Max != null).Select(t => t!.Max!.Value).DefaultIfEmpty().Max(),
                numbers.Count > 0 ? Math.Round(numbers.Average(), 2) : null,
                def.Type == VariableTypeEnum.Number ? numbers : null,
                Counts(tracks.Where(t => t!.End != null).Select(t => t!.End!)).Take(12).ToList()));
        }

        return stats;
    }
}

public record CountItem(string Text, int Count, int Games);

/// <summary>
/// A rule: times it fired in all games, and in how many games. Path tells it from the others, Number is the builder's
/// ("15.9"; every row's copy of a rule has the same one, and the description says which row).
/// </summary>
public record RuleStat(string Path, string Number, string? Description, int Fired, int Games);

/// <summary>
/// A variable (per owner): lowest and highest value seen in any game, average at the end, the end values of number
/// variables (for a histogram), and the most common end values.
/// </summary>
public record VariableStat(string Name, double? Lowest, double? Highest, double? AverageAtEnd, List<double>? EndNumbers,
    List<CountItem> EndValues);

public class TestResult
{
    public string Name { get; init; } = "";
    public GameTestKindEnum Kind { get; init; }
    public string Formula { get; init; } = "";

    /// <summary>Pass/fail tests: whether it held. Measures always pass.</summary>
    public bool Passed { get; init; }

    /// <summary>Games where it failed (Always, Never, At the end) or happened (Sometimes).</summary>
    public int Games { get; init; }

    public string? Error { get; init; }
    public GameExample? Example { get; init; }

    /// <summary>Measure: the values at the end of finished games and how often each came up.</summary>
    public List<CountItem> Values { get; init; } = new();
    public List<double>? Numbers { get; init; }

    internal static TestResult Of(GameTest test, int index, List<GameResult> played)
    {
        var error = played.Select(r => r.TestErrors[index]).FirstOrDefault(e => e != null);
        var name = string.IsNullOrWhiteSpace(test.Name) ? test.Formula : test.Name!;
        switch (test.Kind)
        {
            case GameTestKindEnum.Sometimes:
            {
                var happened = played.Count(r => r.Happened[index]);
                return new TestResult
                {
                    Name = name, Kind = test.Kind, Formula = test.Formula, Error = error,
                    Passed = happened > 0 && error == null, Games = happened,
                };
            }
            case GameTestKindEnum.Measure:
            {
                var values = played.Select(r => r.Measures[index]).Where(v => v != null).Select(v => v!).ToList();
                var numbers = values.Select(v => double.TryParse(v, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : (double?)null).ToList();
                return new TestResult
                {
                    Name = name, Kind = test.Kind, Formula = test.Formula, Error = error, Passed = error == null,
                    Games = values.Count,
                    Values = values.GroupBy(v => v).Select(g => new CountItem(g.Key, g.Count(), g.Count()))
                        .OrderByDescending(c => c.Count).Take(20).ToList(),
                    Numbers = numbers.Count > 0 && numbers.All(n => n != null) ? numbers.Select(n => n!.Value).ToList() : null,
                };
            }
            default:
            {
                var failed = played.Where(r => r.FailedAt[index] != null).ToList();
                return new TestResult
                {
                    Name = name, Kind = test.Kind, Formula = test.Formula, Error = error,
                    Passed = failed.Count == 0 && error == null, Games = failed.Count,
                    Example = failed.FirstOrDefault()?.FailedAt[index],
                };
            }
        }
    }
}

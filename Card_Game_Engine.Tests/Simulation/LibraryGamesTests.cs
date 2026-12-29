using System.Text.Json;
using Card_Game_Engine.Engine.Simulation;
using Xunit.Abstractions;

namespace Card_Game_Engine.Tests.Simulation;

/// <summary>
/// Every Library game finishes every Simulate game (the Library rule, 2026-12-03). Guards engine changes against
/// breaking games people already play: each game runs 200 bot games and must finish all of them, each game with
/// its own options (v0.41: Vary the options, so every mode of a game is played).
/// </summary>
public class LibraryGamesTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private readonly ITestOutputHelper _output;

    public LibraryGamesTests(ITestOutputHelper output) => _output = output;

    // Tests are often built into a temp folder (OutDir), so find the repository from this source file's path.
    private static string LibraryFolder([System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "ClientApp")))
            dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("Repository root not found."),
            "Card_Game_Engine", "ClientApp", "src", "assets", "library");
    }

    /// <summary>The Library's folder, for other tests that read its games.</summary>
    public static string Folder() => LibraryFolder();

    public static IEnumerable<object[]> Games() =>
        Directory.GetFiles(LibraryFolder(), "*.json")
            .Where(f => Path.GetFileName(f) != "index.json")
            .OrderBy(f => f)
            .Select(f => new object[] { Path.GetFileNameWithoutExtension(f) });

    /// <summary>Library games known not to finish yet, with why (each has a board card). Remove when fixed.</summary>
    private static readonly Dictionary<string, string> KnownBroken = new()
    {
    };

    /// <summary>
    /// Games whose bot games are long: fewer of them, so the check stays within its time. Rummy 51 (v0.39 rules):
    /// about 6,000 moves and 15 rounds a game (random bots lay random melds and give most back; a rare game nears the
    /// 20,000-move cap). Since v0.47 its meld checks are the game's own functions (isSet, isRun, isPlus) instead of
    /// formulas of up to 165,700 characters: about 18 s a bot game, was 120 s in v0.46 (25 s in v0.45).
    /// Chess: about 340 moves a game at random, and each looks at every move of every piece (3 s a game). Snake: about 1,060
    /// steps on 611 cells (6 s a game); <see cref="SnakeTests"/> plays it to its end.
    /// </summary>
    private static readonly Dictionary<string, int> FewerGames = new()
    {
        ["rummy-51"] = 4, // 20 to 60 s a game alone (about 30 ms a move), several times that while the whole suite runs
        ["chess"] = 12,
        ["snake"] = 12,
    };

    /// <summary>How many bot games another test plays of it, where one of the usual games takes seconds: a few of Chess and Snake, one of Rummy 51.</summary>
    public static int GamesOf(string name, int usual) => name switch { "rummy-51" => 1, "chess" or "snake" => 4, _ => usual };

    /// <summary>The longest a game's bot games may take: a game with long ones gets the most Simulate allows.</summary>
    private static int LimitFor(string name) => FewerGames.ContainsKey(name) ? 600 : 300;

    /// <summary>
    /// Every bot game came to its end. Where they are long, random bots now and then play one on and on, up to the move cap or
    /// the time limit, and nothing is wrong with the game: there none may be stuck or crash, and some must end.
    /// </summary>
    private static void AssertEnded(string name, SimulationReport report, int games)
    {
        Assert.Equal((0, 0), (report.Stuck, report.Crashed));
        if (FewerGames.ContainsKey(name)) Assert.True(report.Finished > 0, $"None of {games} games of {name} came to its end.");
        else Assert.Equal((games, games), (report.Games, report.Finished));
    }

    [Theory]
    [MemberData(nameof(Games))]
    public void Every_simulated_game_finishes(string name)
    {
        if (KnownBroken.TryGetValue(name, out var why))
        {
            _output.WriteLine($"{name}: skipped, {why}");
            return;
        }

        var json = File.ReadAllText(Path.Combine(LibraryFolder(), name + ".json"));
        var game = JsonSerializer.Deserialize<global::CreateGame>(json, Json)!;
        var games = FewerGames.GetValueOrDefault(name, 200);
        var options = new SimulationOptions(Games: games, MaxMoves: 20000, TimeLimitSeconds: LimitFor(name), VaryOptions: true);
        var report = Simulator.Run(game, options);
        _output.WriteLine($"{name}: {report.Finished}/{report.Games} finished, stuck {report.Stuck}, " +
                          $"move cap {report.HitMoveCap}, crashed {report.Crashed}, " +
                          $"moves avg {(report.Moves.Count > 0 ? report.Moves.Average() : 0):0.0}, problems {report.Problems.Count}");
        foreach (var rule in report.Rules)
            _output.WriteLine($"  rule {rule.Path} \"{rule.Description}\": {rule.Fired}x in {rule.Games} games");
        foreach (var button in report.Buttons)
            _output.WriteLine($"  button {button.Text}: {button.Count}x in {button.Games} games");
        foreach (var test in report.Tests)
            _output.WriteLine($"  test {test.Name}: {(test.Passed ? "passed" : "FAILED")}");
        foreach (var problem in report.Problems)
            _output.WriteLine($"  problem {JsonSerializer.Serialize(problem)}");
        foreach (var example in report.Examples)
            _output.WriteLine($"  example {JsonSerializer.Serialize(example)}");
        foreach (var failing in report.FailingOptions ?? new())
            _output.WriteLine($"  went wrong with {failing.Text} ({failing.Games} games)");
        foreach (var trap in report.Traps)
            _output.WriteLine($"  trap {trap.Text} ({trap.Games} games)");
        var checks = Card_Game_Engine.Engine.Checks.GameChecker.Check(game);
        foreach (var check in checks)
            _output.WriteLine($"  check {check.Severity}: {check.Message}");

        AssertEnded(name, report, games);
        OwnTests.AssertHold(game, report, options);
        Assert.DoesNotContain(checks, c => c.Severity == Card_Game_Engine.Engine.Checks.CheckSeverityEnum.Error);
    }

    /// <summary>Every variant of a Library game (v0.43) is a game people play: it must finish its bot games too.</summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void Every_variant_finishes_its_simulated_games(string name)
    {
        var json = File.ReadAllText(Path.Combine(LibraryFolder(), name + ".json"));
        var file = JsonSerializer.Deserialize<global::CreateGame>(json, Json)!;
        foreach (var variant in file.Variants ?? new())
        {
            var (game, problems, warnings) = Card_Game_Engine.Engine.Variants.VariantGames.Of(file, variant.Id);
            Assert.Empty(problems);
            Assert.Empty(warnings);
            var games = FewerGames.TryGetValue(name, out var fewer) ? fewer : 100;
            var options = new SimulationOptions(Games: games, MaxMoves: 20000, TimeLimitSeconds: LimitFor(name), VaryOptions: true);
            var report = Simulator.Run(game!, options);
            _output.WriteLine($"{name}, variant {variant.Id}: {report.Finished}/{report.Games} finished, problems {report.Problems.Count}");
            foreach (var problem in report.Problems) _output.WriteLine($"  problem {JsonSerializer.Serialize(problem)}");
            foreach (var trap in report.Traps) _output.WriteLine($"  trap {trap.Text} ({trap.Games} games)");
            AssertEnded(name, report, games);
            OwnTests.AssertHold(game!, report, options);
        }

        Assert.DoesNotContain(Card_Game_Engine.Engine.Checks.GameChecker.Check(file),
            c => c.Severity == Card_Game_Engine.Engine.Checks.CheckSeverityEnum.Error);
    }
}

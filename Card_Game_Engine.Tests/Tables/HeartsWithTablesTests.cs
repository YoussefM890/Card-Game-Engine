using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Models.Global.Classes;
using Xunit.Abstractions;

namespace Card_Game_Engine.Tests.Tables;

/// <summary>
/// The proof on a whole game (v0.45): the Library's Hearts of that time (hearts-with-tables.json; the Library's has other
/// rules since v0.60) has every part that used to be written once per seat written once for each row of a Seats table. It opens out into as many rules, buttons and permission lines as
/// the Hearts written seat by seat had (hearts-seat-by-seat.json, the Library's file before v0.45), the checker
/// finds no error in it, and bots finish every game of it.
/// </summary>
public class HeartsWithTablesTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private readonly ITestOutputHelper _output;

    public HeartsWithTablesTests(ITestOutputHelper output) => _output = output;

    private static string Folder([System.Runtime.CompilerServices.CallerFilePath] string source = "") => Path.GetDirectoryName(source)!;

    private static global::CreateGame Read(string path) => JsonSerializer.Deserialize<global::CreateGame>(File.ReadAllText(path), Json)!;

    private static global::CreateGame WithTables() => Read(Path.Combine(Folder(), "hearts-with-tables.json"));

    private static global::CreateGame Library() => Read(Path.Combine(Folder(), "hearts-seat-by-seat.json"));

    private static int Count(List<Rule>? rules) => (rules ?? new()).Sum(r => RuleItems.WithInner(r).Count());

    private static int Steps(List<Rule>? rules) => (rules ?? new()).Sum(r => RuleItems.AllSteps(r).Count());

    [Fact]
    public void It_opens_out_into_the_game_written_seat_by_seat()
    {
        var written = WithTables();
        var (opened, problems) = TableOpening.Open(written);
        var library = Library();
        Assert.Empty(problems);
        Assert.Equal(27, Count(written.Rules));
        Assert.Equal(Count(library.Rules), Count(opened.Rules));
        Assert.Equal(Steps(library.Rules), Steps(opened.Rules));
        Assert.Equal(library.ManualTriggers.Select(b => b.Id), opened.ManualTriggers.Select(b => b.Id));
        Assert.Equal(library.ManualTriggers.Select(b => b.VisibleTo.Single()), opened.ManualTriggers.Select(b => b.VisibleTo.Single()));
        Assert.Equal(library.Permissions!.Entries.Count, opened.Permissions!.Entries.Count);
        Assert.Equal(library.Permissions.Entries.SelectMany(e => e.Cells).OrderBy(c => c), opened.Permissions.Entries.SelectMany(e => e.Cells).OrderBy(c => c));
    }

    [Fact]
    public void The_checker_finds_no_error_in_it()
    {
        var checks = GameChecker.Check(WithTables());
        foreach (var check in checks) _output.WriteLine($"{check.Severity}: {check.Message}");
        Assert.DoesNotContain(checks, c => c.Severity == CheckSeverityEnum.Error);
        // And nothing the Hearts written seat by seat was not told too
        // (v0.49: the old file's Phase choice Passing shares its name with the variable Passing, which the Library's
        // Hearts renamed to Pass; that warning is the old file's alone)
        var library = GameChecker.Check(Library()).Count(c => c.Severity == CheckSeverityEnum.Warning && !c.Message.Contains("is also the name of"));
        Assert.Equal(library, checks.Count(c => c.Severity == CheckSeverityEnum.Warning));
    }

    [Fact]
    public void Bots_finish_every_game_of_it()
    {
        var report = Simulator.Run(WithTables(), new SimulationOptions(Games: 100, MaxMoves: 20000, TimeLimitSeconds: 300, VaryOptions: true));
        _output.WriteLine($"{report.Finished}/{report.Games} finished, stuck {report.Stuck}, move cap {report.HitMoveCap}, crashed {report.Crashed}, " +
                          $"moves avg {(report.Moves.Count > 0 ? report.Moves.Average() : 0):0.0}, problems {report.Problems.Count}");
        foreach (var test in report.Tests) _output.WriteLine($"  test {test.Name}: {(test.Passed ? "passed" : "FAILED")}");
        foreach (var problem in report.Problems) _output.WriteLine($"  problem {JsonSerializer.Serialize(problem)}");
        foreach (var example in report.Examples) _output.WriteLine($"  example {JsonSerializer.Serialize(example)}");
        Assert.Equal(report.Games, report.Finished);
        Assert.Empty(report.Problems);
        Assert.Equal(7, report.Tests.Count); // the test written for each row is four tests
        Assert.All(report.Tests, t => Assert.True(t.Passed, t.Name));
    }
}

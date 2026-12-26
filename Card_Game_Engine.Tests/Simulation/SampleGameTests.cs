using System.Text.Json;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Simulation;
using Xunit.Abstractions;

namespace Card_Game_Engine.Tests.Simulation;

/// <summary>
/// v0.53: the version's sample game (the Import page's first) checks clean and every bot game ends, as a Library game
/// must. Three Ropes shows the Variable column: one Add To rope.Pull step for each rope, and rope.Grip.of(Red).
/// </summary>
public class SampleGameTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };
    private readonly ITestOutputHelper _output;

    public SampleGameTests(ITestOutputHelper output) => _output = output;

    public static string Sample(string file, [System.Runtime.CompilerServices.CallerFilePath] string source = "")
    {
        var dir = new DirectoryInfo(Path.GetDirectoryName(source)!);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Card_Game_Engine", "ClientApp"))) dir = dir.Parent;
        return File.ReadAllText(Path.Combine(dir!.FullName, "Card_Game_Engine", "ClientApp", "src", "assets", "sample-games", file));
    }

    [Theory]
    [InlineData("v0.53-three-ropes.json")]
    [InlineData("v0.54-lighthouse.json")]
    [InlineData("v0.59-frostfire-duel.json")]
    [InlineData("v0.60-last-train.json")]
    public void A_sample_checks_clean_and_every_bot_game_ends(string file)
    {
        var json = Sample(file);
        var checks = GameChecker.Check(JsonSerializer.Deserialize<global::CreateGame>(json, Json)!);
        foreach (var check in checks) _output.WriteLine($"{check.Severity}: {check.Message}");
        Assert.DoesNotContain(checks, c => c.Severity == CheckSeverityEnum.Error);

        var report = Simulator.Run(JsonSerializer.Deserialize<global::CreateGame>(json, Json)!,
            new SimulationOptions(Games: 100, MaxMoves: 5000, TimeLimitSeconds: 120));
        _output.WriteLine($"{report.Finished}/{report.Games} finished, stuck {report.Stuck}, problems {report.Problems.Count}");
        foreach (var ending in report.Endings) _output.WriteLine($"  ending {ending.Text}: {ending.Count}");
        foreach (var rule in report.Rules) _output.WriteLine($"  rule {rule.Path} \"{rule.Description}\": {rule.Fired}x in {rule.Games} games");
        foreach (var variable in report.Variables)
            _output.WriteLine($"  {variable.Name}: {variable.Lowest} to {variable.Highest}, at the end {variable.AverageAtEnd:0.0}");
        foreach (var problem in report.Problems) _output.WriteLine($"  problem {problem.Text} ({problem.Count})");
        Assert.Equal(100, report.Games);
        Assert.Equal(100, report.Finished);
        Assert.Empty(report.Problems);
    }
}

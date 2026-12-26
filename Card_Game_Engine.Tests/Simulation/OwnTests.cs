using Card_Game_Engine.Engine.Simulation;

namespace Card_Game_Engine.Tests.Simulation;

/// <summary>
/// A game's own tests after its bot games. One that has to happen sometimes needs luck: random bots reach 2 Shells with four
/// hands of In Sync in about 1 game of 40, so 100 games miss it now and then though nothing is wrong. One that wasn't seen
/// gets more games, ten times as many in all, before it counts as never.
/// </summary>
public static class OwnTests
{
    public static void AssertHold(global::CreateGame game, SimulationReport report, SimulationOptions options)
    {
        var missing = report.Tests.Where(t => !t.Passed).ToList();
        Assert.All(missing, t => Assert.True(t.Kind == GameTestKindEnum.Sometimes && t.Error == null, $"{game.Name}: test \"{t.Name}\" failed. {t.Error}"));
        for (var more = 0; more < 9 && missing.Count > 0; more++)
        {
            var again = Simulator.Run(game, options with { Seed = options.Seed + more + 1 });
            missing.RemoveAll(t => again.Tests.First(x => x.Name == t.Name).Passed);
        }

        Assert.True(missing.Count == 0, $"{game.Name}: never seen in {10 * options.Games} games: {string.Join(", ", missing.Select(t => t.Name))}");
    }
}

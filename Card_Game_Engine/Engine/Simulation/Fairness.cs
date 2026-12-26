using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Simulation;

/// <summary>How often one seat won, of the games where End Game said who won.</summary>
/// <param name="Percent">Of those games, 0 to 100.</param>
/// <param name="Fair">What an equal chance would give this seat, 0 to 100 (25 with four seats and one winner).</param>
public record SeatWins(int PlayerId, string Name, int Won, double Percent, double Fair);

/// <summary>
/// v0.58, "Is my game fair?": who won the simulated games, seat by seat. Only games whose End Game says it count;
/// a game that never does has no seats here, and the report says how to change that.
/// </summary>
public class Fairness
{
    /// <summary>Finished games that said who won (draws and "nobody" included), and those that didn't.</summary>
    public int Games { get; init; }

    public int NotSaid { get; init; }
    public int Draws { get; init; }
    public int Nobody { get; init; }
    public List<SeatWins> Seats { get; init; } = new();

    /// <summary>Sides that won, when the game names sides: how often each did.</summary>
    public List<SeatWins> Teams { get; init; } = new();

    /// <summary>Percent a seat may be off by chance alone in this many games (19 times in 20).</summary>
    public double Chance { get; init; }

    /// <summary>In every game all players won or nobody did: no seat to compare with another.</summary>
    public bool Together { get; init; }

    /// <summary>What the numbers say, in a sentence.</summary>
    public string Verdict { get; init; } = "";

    internal static Fairness Of(Room room, List<GameResult> played)
    {
        var finished = played.Where(r => r.Outcome == GameOutcomeEnum.Finished).ToList();
        var said = finished.Where(r => r.Won.Kind != WhoWonEnum.NotSaid).ToList();
        var players = room.Players;
        if (said.Count == 0)
            return new Fairness
            {
                NotSaid = finished.Count,
                Verdict = finished.Count == 0
                    ? "No game was finished, so nobody won yet."
                    : "End Game doesn't say who won in this game. Fill in \"Who won\" on its End Game steps to see how often each seat wins.",
            };

        SeatWins Count(int id, string name, Func<WhoWon, bool> wins, double fair)
        {
            var won = said.Count(r => wins(r.Won));
            return new SeatWins(id, name, won, Percent(won, said.Count), Math.Round(100 * fair, 1));
        }

        // The equal chance: every game's winners, spread evenly over the seats
        var share = said.Average(r => r.Won.PlayerIds.Count / (double)Math.Max(1, players.Count));
        var seats = players.Select(p => Count(p.Id, p.Role, w => w.PlayerIds.Contains(p.Id), share)).ToList();
        var teamShare = room.Teams.Count == 0 ? 0 : said.Average(r => r.Won.TeamIds.Count / (double)room.Teams.Count);
        var teams = teamShare == 0
            ? new List<SeatWins>()
            : room.Teams.Select(t => Count(t.Id, t.Name, w => w.TeamIds.Contains(t.Id), teamShare)).ToList();
        var (compared, chance) = teams.Count > 0 ? (teams, teamShare) : (seats, share);
        var together = players.Count > 1 && said.All(r => r.Won.Kind == WhoWonEnum.Nobody || r.Won.PlayerIds.Count == players.Count);
        var off = 1.96 * Math.Sqrt(chance * (1 - chance) / said.Count);
        return new Fairness
        {
            Games = said.Count, NotSaid = finished.Count - said.Count,
            Draws = said.Count(r => r.Won.Kind == WhoWonEnum.Draw), Nobody = said.Count(r => r.Won.Kind == WhoWonEnum.Nobody),
            Seats = seats, Teams = teams, Chance = Math.Round(100 * off, 1), Together = together,
            Verdict = !together ? Say(compared, said.Count, chance)
                : share == 0 ? $"Nobody won any of the {said.Count} games."
                : $"Everyone wins or loses together: {Percent(said.Count(r => r.Won.Kind != WhoWonEnum.Nobody), said.Count)}% of the games were won.",
        };
    }

    /// <summary>
    /// A difference is only called one when chance hardly explains it: the more seats, the further one of them is off by
    /// chance, so the line moves with their number.
    /// </summary>
    private static string Say(List<SeatWins> seats, int games, double chance)
    {
        if (seats.Count < 2 || chance <= 0 || chance >= 1) return seats.Count == 1 ? "One player: this game is played against the rules, not against others." : "";
        if (games < 30) return $"Only {games} {(games == 1 ? "game" : "games")} to go by: play more before trusting these numbers.";
        var spread = Math.Sqrt(games * chance * (1 - chance));
        var line = 1.8 + 0.25 * Math.Log2(seats.Count);
        var most = seats.MaxBy(s => s.Won)!;
        var least = seats.MinBy(s => s.Won)!;
        var over = (most.Won - games * chance) / spread;
        var under = (games * chance - least.Won) / spread;
        if (over < line && under < line)
            return "Fair as far as these games show: no seat wins more often than chance explains.";
        return over >= under
            ? $"{most.Name} wins more often than chance explains ({most.Percent:0}% of the games, {most.Fair:0}% would be equal)."
            : $"{least.Name} wins less often than chance explains ({least.Percent:0}% of the games, {least.Fair:0}% would be equal).";
    }

    private static double Percent(int won, int games) => Math.Round(100.0 * won / games, 1);
}

using System.Text.Json;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Engine.Simulation;

/// <summary>
/// v0.58: Simulate with bots that think ahead. What practice teaches about the game is learned once for all games of
/// the run; a thought plays a fixed number of pretend games, so a seed gives the same games on any computer.
/// </summary>
internal sealed class ThinkingBots
{
    private readonly IReadOnlyList<BotLevel> _levels;
    private readonly Lazy<Judge> _judge;

    /// <param name="stop">The run ended (Stop, or its time is over): the practice too.</param>
    public ThinkingBots(IReadOnlyList<BotLevel> levels, string game, CancellationToken stop)
    {
        _levels = levels;
        _judge = new Lazy<Judge>(() => Learn(game, stop));
    }

    private static Judge Learn(string game, CancellationToken stop)
    {
        var room = PracticeTable.Of(JsonSerializer.Deserialize<global::CreateGame>(game, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!);
        return Judge.Practise(room, room.Opening, room.BotGoal, TimeSpan.FromSeconds(20), new Random(1), stop, games: 60);
    }

    private BotLevel LevelOf(Room room, int seat) => _levels[room.Players.FindIndex(p => p.Id == seat) % _levels.Count];

    /// <summary>All act at once and the game doesn't say what counts, or it never says who won: every bot is random, as in a room.</summary>
    public bool AtRandom => _judge.Value is { NoTurns: true, ByWhatCounts: false } or { NothingToGoBy: true };

    /// <summary>How the bots decided, when it isn't by thinking ahead: said with the results.</summary>
    public string? Note => _judge.Value.NothingToGoBy
        ? "This game never says who won, so Medium and Hard bots had nothing to play for and played at random. " +
          "Fill in \"Who won?\" on the game's End Game steps to change that."
        : !_judge.Value.NoTurns ? null : AtRandom && _judge.Value.Findings != null
        ? "In this game several players act at the same time, and practice couldn't tell how much each line of \"What counts\" matters, " +
          "so Medium and Hard bots played at random. A single line is followed exactly."
        : AtRandom
        ? "In this game several players act at the same time and it doesn't say what counts, so Medium and Hard bots played at random. " +
          "Fill in \"What counts for bots\", under \"Who plays\", to change that."
        : "In this game several players act at the same time, so Medium and Hard bots didn't think ahead: they did what stands best " +
          "right after it, by what counts in this game.";

    /// <summary>Tells the game its bots think: they keep in mind what they saw, and think about the rules' questions too.</summary>
    public void Seat(Room room)
    {
        room.KeepsMemory = true;
        if (AtRandom) return;
        foreach (var bot in room.Bots) bot.Level = LevelOf(room, bot.PlayerId).Key;
    }

    /// <summary>The next seat that has something to do, and what it chose.</summary>
    public (int Seat, BotIntention? Intention) Next(Room room, int last, CancellationToken cancel)
    {
        if (AtRandom) return Simulator.NextSeat(room, last);
        if (room.RuleService.Asking is { } question)
        {
            var asked = question.Waiting.FirstOrDefault();
            return asked == 0 ? (0, null) : (asked, Choose(room, asked, cancel) ?? new BotIntention(BotIntentionKindEnum.Answer, "Answer the question"));
        }

        var seats = room.Players.Select(p => p.Id).ToList();
        var start = seats.IndexOf(last) + 1;
        var waiting = new List<(BotSeat Bot, BotIntention Choice)>();
        for (var k = 0; k < seats.Count; k++)
        {
            var seat = seats[(start + k) % seats.Count];
            if (!SeatOptions.Any(room, seat)) continue;
            var bot = room.GetBot(seat);
            if (bot != null) bot.Wait = 0;
            var choice = LevelOf(room, seat).TakesTime ? Choose(room, seat, cancel) ?? BotService.Pick(room, seat) : BotService.Pick(room, seat);
            if (choice == null) continue;
            if (bot is not { Wait: > 0 } && waiting.Count == 0) return (seat, choice);
            waiting.Add((bot ?? new BotSeat(seat), choice));
        }

        // All act at once and the first would rather wait: whoever minds least, as in a room
        if (waiting.Count == 0) return (0, null);
        var goes = BotSeat.WhoGoes(waiting.Select(w => w.Bot).ToList());
        return (goes.PlayerId, waiting.First(w => w.Bot == goes).Choice);
    }

    private BotIntention? Choose(Room room, int seat, CancellationToken cancel)
    {
        // (its own chance, drawn from the game's, so the game's other draws stay the same whatever it thinks)
        var thought = LevelOf(room, seat).For(_judge.Value).InSimulate.Choose(room, GameState.Capture(room), seat, _judge.Value, 1, new Random(room.Random.Next()), cancel);
        if (room.GetBot(seat) is { } bot) bot.Wait = thought.Wait;
        return thought.Choice is { Answer: { } answer }
            ? new BotIntention(BotIntentionKindEnum.Answer, "Answer the question", Answer: answer)
            : thought.Choice?.Intention;
    }
}

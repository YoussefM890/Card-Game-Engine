using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>
/// v0.58: a way a bot decides what to do. <see cref="BotLevels"/> names the ones a host can choose; a new way (one that
/// asks an AI model, one that plays fixed rules) is a class here and a line there. One that has no reason to choose
/// anything gives no choice (<see cref="Thought.None"/>): the bot then picks at random, as Easy bots do.
/// </summary>
public interface IBotMind
{
    /// <summary>
    /// Deciding takes time: it is done beside the game, on a copy of it. False: the bot picks at random as it always
    /// did (<see cref="Services.BotService.Pick(Room, int)"/>), at once, and answers a question with what is proposed.
    /// </summary>
    bool TakesTime { get; }

    /// <param name="room">Only what doesn't change while a game is played may be read from it.</param>
    /// <param name="now">The game when it was asked, with what each seat remembers.</param>
    /// <param name="share">The part of its usual time it may take (1: all; less when many bots think at once).</param>
    Thought Choose(Room room, GameState now, int seat, Judge judge, double share, Random random, CancellationToken stop);
}

public sealed class RandomMind : IBotMind
{
    public bool TakesTime => false;

    public Thought Choose(Room room, GameState now, int seat, Judge judge, double share, Random random, CancellationToken stop) => Thought.None;
}

/// <summary>Plays pretend games before each move (<see cref="Thinker"/>).</summary>
public sealed class SearchMind : IBotMind
{
    private readonly ThinkingBudget _budget;

    public SearchMind(ThinkingBudget budget) => _budget = budget;

    public bool TakesTime => true;

    public Thought Choose(Room room, GameState now, int seat, Judge judge, double share, Random random, CancellationToken stop) =>
        Thinker.Think(room, now, seat, judge, _budget with { Time = _budget.Time * share, Minds = share < 1 ? Math.Min(1, _budget.Minds) : _budget.Minds }, random, stop);
}

/// <summary>Tries each thing once and does what stands best right after it (<see cref="Greedy"/>).</summary>
public sealed class GreedyMind : IBotMind
{
    private readonly ThinkingBudget _budget;

    public GreedyMind(ThinkingBudget budget) => _budget = budget;

    public bool TakesTime => true;

    public Thought Choose(Room room, GameState now, int seat, Judge judge, double share, Random random, CancellationToken stop) =>
        Greedy.Choose(room, now, seat, judge, _budget with { Time = _budget.Time * share }, random, stop);
}

/// <summary>A level's way to decide.</summary>
/// <param name="InRoom">In a room, where people wait for it: by the clock.</param>
/// <param name="InSimulate">In Simulate: by a number of pretend games, so the same seed plays the same game on any computer.</param>
public sealed record BotWay(IBotMind InRoom, IBotMind InSimulate);

/// <param name="Key">What the room, Simulate and the browser call it.</param>
/// <param name="Turns">How it decides in a game where the players act in turn.</param>
/// <param name="AtOnce">How it decides where several act at the same time and the game says what counts.</param>
public sealed record BotLevel(string Key, string Name, string About, BotWay Turns, BotWay AtOnce)
{
    public bool TakesTime => Turns.InRoom.TakesTime;

    /// <summary>
    /// How it decides in the game the judge knows. At random: all at once and nothing said about what counts, or a game
    /// that never says who won.
    /// </summary>
    public BotWay For(Judge judge) =>
        judge.NothingToGoBy ? BotLevels.Easy.Turns : !judge.NoTurns ? Turns : judge.ByWhatCounts ? AtOnce : BotLevels.Easy.Turns;
}

public static class BotLevels
{
    private static readonly RandomMind AtRandom = new();

    /// <summary>In Simulate only the number of pretend games counts; the time is there for a game that is very slow.</summary>
    private static SearchMind Games(int games, int minds = 0) => new(new ThinkingBudget(TimeSpan.FromSeconds(20), games, minds));

    /// <summary>For games in which all act at once: on so many guesses of what it doesn't know, in a room at most this long.</summary>
    private static BotWay Guesses(int guesses, int milliseconds) => new(
        new GreedyMind(new ThinkingBudget(TimeSpan.FromMilliseconds(milliseconds), guesses)),
        new GreedyMind(new ThinkingBudget(TimeSpan.FromSeconds(20), guesses)));

    public static readonly BotLevel Easy = new("easy", "Easy", "Does anything it may do, at random.",
        new BotWay(AtRandom, AtRandom), new BotWay(AtRandom, AtRandom));

    public static readonly BotLevel Medium = new("medium", "Medium", "Thinks ahead for a moment before each move.",
        new BotWay(new SearchMind(new ThinkingBudget(TimeSpan.FromMilliseconds(250))), Games(24)), Guesses(24, 100));

    public static readonly BotLevel Hard = new("hard", "Hard", "Thinks ahead for about a second before each move.",
        new BotWay(new SearchMind(new ThinkingBudget(TimeSpan.FromMilliseconds(1000), Minds: 4)), Games(96, minds: 1)), Guesses(96, 400));

    /// <summary>From the weakest to the strongest, as they are offered.</summary>
    public static readonly IReadOnlyList<BotLevel> All = new[] { Easy, Medium, Hard };

    /// <summary>The level with this key; an unknown one is Easy.</summary>
    public static BotLevel Get(string? key) => All.FirstOrDefault(l => string.Equals(l.Key, key, StringComparison.OrdinalIgnoreCase)) ?? Easy;
}

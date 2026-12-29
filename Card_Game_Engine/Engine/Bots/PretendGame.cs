using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>
/// v0.58: one pretend room and how a pretend game goes on in it: every seat does something random it may do, in turn,
/// as in Simulate, until the game ends or enough was played.
/// </summary>
public sealed class PretendGame
{
    private readonly int[] _seats;

    public PretendGame(Room real, Random random)
    {
        Room = real.Pretend(random);
        Room.BotsAnswerAtRandom = true;
        _seats = real.Players.Select(p => p.Id).ToArray();
    }

    public Room Room { get; }

    public IReadOnlyList<int> Seats => _seats;

    /// <summary>Moves made in all pretend games so far (what the search's time is worth).</summary>
    public long Moves { get; private set; }

    /// <summary>
    /// Goes on with random moves after <paramref name="last"/> acted. Stops after <paramref name="most"/> moves, when the
    /// game ends or when nobody can do anything. Returns how many moves were made.
    /// </summary>
    public int Play(int last, int most, CancellationToken stop, Action<int>? after = null)
    {
        var moves = 0;
        while (moves < most && !Room.Ended && !stop.IsCancellationRequested)
        {
            // v0.61: a game that goes on by itself does so in between
            if (Room.RuleService.ShortTimerIsFirst() && Room.RuleService.EndNextTimer())
            {
                moves++;
                Room.PendingMotions.Clear();
                after?.Invoke(moves);
                continue;
            }

            if (Next(last) is var (seat, does))
            {
                BotService.Do(Room, last = seat, does);
                Room.RuleService.TellTimerEnds();
            }
            else if (!Room.RuleService.EndNextTimer()) break; // v0.60: nobody can do anything until a timer ends

            moves++;
            Room.PendingMotions.Clear();
            after?.Invoke(moves);
        }

        Moves += moves;
        return moves;
    }

    /// <summary>The next seat after <paramref name="last"/> that can do something, and something random it may do (null: nobody can).</summary>
    public (int Seat, BotIntention Does)? Next(int last)
    {
        var index = Array.IndexOf(_seats, last);
        for (var k = 1; k <= _seats.Length; k++)
        {
            var seat = _seats[(index + k) % _seats.Length];
            if (SeatOptions.Quick(Room, seat) is { } does) return (seat, does);
        }

        return null;
    }

    /// <summary>v0.61: a seat does one thing it may do now (<see cref="Next"/>, <see cref="SeatOptions.Of(Room, int, Random, CancellationToken)"/>).</summary>
    public void Do(int seat, BotIntention does)
    {
        Moves++;
        BotService.Do(Room, seat, does);
        Room.RuleService.TellTimerEnds();
        Room.PendingMotions.Clear();
    }

    /// <summary>Does one option of a seat, as the guess has the cards. False: it can't be done in this guess.</summary>
    public bool Try(int seat, SeatOption option, Guess guess)
    {
        Moves++;
        var done = option.Answer is { } answer
            ? Room.RuleService.Answer(seat, answer) == null
            : BotService.Perform(Room, seat, guess.Of(option.Intention!)) == null;
        Room.RuleService.TellTimerEnds(); // v0.60
        return done;
    }

    /// <summary>A whole game from its start (the state just before Game Start).</summary>
    public void Start(GameState opening)
    {
        opening.Restore(Room);
        Room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart, null, "");
        Room.PendingMotions.Clear();
    }
}

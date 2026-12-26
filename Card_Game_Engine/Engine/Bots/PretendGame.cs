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
        var index = Array.IndexOf(_seats, last);
        var moves = 0;
        while (moves < most && !Room.Ended && !stop.IsCancellationRequested)
        {
            BotIntention? next = null;
            for (var k = 1; k <= _seats.Length; k++)
            {
                var seat = (index + k) % _seats.Length;
                if (SeatOptions.Quick(Room, _seats[seat]) is not { } found) continue;
                (next, index) = (found, seat);
                break;
            }

            // v0.60: nobody can do anything until a timer ends
            if (next == null)
            {
                if (!Room.RuleService.EndNextTimer()) break;
            }
            else
            {
                BotService.Do(Room, _seats[index], next);
                Room.RuleService.TellTimerEnds();
            }

            moves++;
            Room.PendingMotions.Clear();
            after?.Invoke(moves);
        }

        Moves += moves;
        return moves;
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

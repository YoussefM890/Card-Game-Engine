using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Services;

/// <summary>
/// v0.58: where bots think, for the whole server. Thinking runs beside the games on threads of its own, at most on half
/// the processors at a time, so the people in all rooms are answered as fast as ever; when many bots think at once each
/// thinks shorter instead of making everyone wait. Also keeps what practice taught about each game, so the same game
/// opened again (another room, Play again) starts with it.
/// </summary>
public static class BotThinking
{
    /// <summary>Bots thinking at the same time on this server.</summary>
    private static readonly int Places = Math.Clamp(Environment.ProcessorCount / 2, 1, 6);

    private static readonly SemaphoreSlim Free = new(Places);
    private static int _wanting;

    /// <summary>Practice before the first thought about a game: this long at most.</summary>
    private static readonly TimeSpan Practice = TimeSpan.FromSeconds(3);

    private const int GamesKept = 40;
    private static readonly ConcurrentDictionary<string, (Task<Judge> Judge, long Used)> Judges = new();
    private static long _uses;

    /// <summary>
    /// What thinking needs of a room, taken while the room is held (<see cref="Look"/>): its settings, the game as it is
    /// now and what bots know about it. From then on the room may change, start again or load another game: nothing of
    /// that reaches the thoughts and the practice that still go on.
    /// </summary>
    public sealed record TableNow(Room Settings, GameState Now, Task<Judge> Judge);

    /// <summary>Call it while holding the room's gate.</summary>
    public static TableNow Look(Room room)
    {
        var now = GameState.Capture(room);
        return new(room.Pretend(new Random()), now, JudgeOf(room, now));
    }

    /// <summary>Chooses for a seat at the table as it was looked at; no choice: nothing speaks for one thing or another.</summary>
    public static async Task<Thought> Choose(TableNow table, int seat, BotLevel level, CancellationToken stop)
    {
        stop.ThrowIfCancellationRequested();
        var judge = await table.Judge.WaitAsync(stop);
        var mind = level.For(judge).InRoom;
        return await Aside(share => mind.Choose(table.Settings, table.Now, seat, judge, share, new Random(), stop), stop);
    }

    /// <summary>
    /// What bots know about the room's game; practised once, the first time it is asked. Call it while holding the
    /// room's gate. A practice that failed is not kept for other rooms, and this room tries again with its next game.
    /// </summary>
    public static Task<Judge> JudgeOf(Room room, GameState now)
    {
        if (room.Judge is { } known) return known;
        var key = Key(room);
        lock (Judges)
        {
            var judge = Judges.TryGetValue(key, out var kept) && !Failed(kept.Judge)
                ? kept.Judge
                : Learn(room.Pretend(new Random()), room.Opening ?? now, room.BotGoal);
            Judges[key] = (judge, Interlocked.Increment(ref _uses));
            ForgetOldest();
            return room.Judge = judge;
        }
    }

    private static bool Failed(Task<Judge> judge) =>
        judge.IsFaulted || judge.IsCanceled || judge.IsCompletedSuccessfully && !judge.Result.Practised;

    /// <summary>The practice, beside the games. When it fails the bots go on without it: they still play their pretend games.</summary>
    private static Task<Judge> Learn(Room settings, GameState opening, IReadOnlyList<string> lines) => Task.Run(async () =>
    {
        try
        {
            return await Aside(_ => Judge.Practise(settings, opening, lines, Practice, new Random(1), default), default);
        }
        catch (Exception e)
        {
            Console.WriteLine($"Bots couldn't practise {settings.GameName}: {e}");
            return Judge.Practise(settings, null, lines, Practice, new Random(1), default);
        }
    });

    private static void ForgetOldest()
    {
        while (Judges.Count > GamesKept) Judges.TryRemove(Judges.MinBy(j => j.Value.Used).Key, out _);
    }

    /// <summary>
    /// The builder's "Let bots practise now": what practice finds about several lines of what counts, exactly as a room
    /// with this game finds it. One more thought in the queue; who stops waiting stops it.
    /// </summary>
    public static async Task<WhatCountsFindings?> Practise(global::CreateGame game, CancellationToken stop)
    {
        var judge = await Aside(_ =>
        {
            using var hush = QuietConsole.Hush();
            var room = Engine.Simulation.PracticeTable.Of(game);
            if (room.BotGoal.Count < 2) return null;
            var key = Key(room);
            if (Judges.TryGetValue(key, out var known) && known.Judge.IsCompletedSuccessfully && !Failed(known.Judge)) return known.Judge.Result;
            var found = Judge.Practise(room, room.Opening, room.BotGoal, Practice, new Random(1), stop);
            // The next room with this game starts with it (a stopped practice taught nothing whole)
            if (!stop.IsCancellationRequested) Judges[key] = (Task.FromResult(found), Interlocked.Increment(ref _uses));
            ForgetOldest();
            return found;
        }, stop);
        stop.ThrowIfCancellationRequested();
        return judge?.Findings;
    }

    /// <summary>The same game with the same options: what practice taught holds for it too.</summary>
    private static string Key(Room room)
    {
        var options = string.Join(";", room.Options.OrderBy(o => o.Key).Select(o => $"{o.Key}={o.Value}"));
        // (what only people see teaches bots nothing: the builder sends the game without its pictures)
        var game = JsonSerializer.SerializeToNode(room.SavedGame)!.AsObject();
        foreach (var part in new[] { nameof(global::CreateGame.Pictures), nameof(global::CreateGame.Files), nameof(global::CreateGame.Effects), nameof(global::CreateGame.Tests), nameof(global::CreateGame.Description), nameof(global::CreateGame.Appearance) })
            game.Remove(part);
        var file = JsonSerializer.SerializeToUtf8Bytes(game);
        return Convert.ToHexString(SHA256.HashData(file)) + "|" + options + "|" + string.Join("|", room.BotGoal);
    }

    /// <summary>Runs on a thread of its own, behind everything else the server does, once a place is free.</summary>
    private static async Task<T> Aside<T>(Func<double, T> work, CancellationToken stop)
    {
        var wanting = Interlocked.Increment(ref _wanting);
        try
        {
            await Free.WaitAsync(stop);
            try
            {
                var share = Math.Clamp((double)Places / wanting, 0.2, 1);
                return await Task.Factory.StartNew(() =>
                {
                    Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;
                    return work(share);
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }
            finally
            {
                Free.Release();
            }
        }
        finally
        {
            Interlocked.Decrement(ref _wanting);
        }
    }
}

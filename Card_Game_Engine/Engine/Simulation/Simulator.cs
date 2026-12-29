using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.CreateGame.Classes;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Engine.Simulation;

/// <param name="VaryOptions">
/// v0.41: each game draws its own allowed value for every option (a free number field keeps its default) and bots
/// answer Ask at random, so a run covers every mode; the report names the options of the games that went wrong.
/// </param>
/// <param name="Seed">The same seed plays the same games (v0.50): each game gets its own random from it. Null: random.</param>
/// <param name="Bots">
/// v0.58: how well the bots play (<see cref="Card_Game_Engine.Engine.Bots.BotLevels"/>): one level for every seat, or one
/// a seat in seat order ("easy,hard"). Null: Easy, at random. Bots that think ahead are far slower: fewer games fit in
/// the time.
/// </param>
/// <param name="TimeRunsOut">
/// v0.60: now and then the next timer ends before a bot acts, so what a game does when somebody is too slow is played
/// too. (No time passes while bots play: without this a timer only ends when nobody can do anything.)
/// </param>
public record SimulationOptions(int Games = 200, int MaxMoves = 2000, int TimeLimitSeconds = 60, bool VaryOptions = false, int? Seed = null,
    string? Bots = null, bool TimeRunsOut = true);

/// <summary>
/// Simulate: plays a game many times on the server only, with a random bot in every seat, no animations, pauses or
/// people, and reports what happened. Nothing here knows any particular game: it collects what every game has
/// (rules, buttons, variables, cards, endings) and runs the game's own tests (<see cref="GameTest"/>).
/// Random bots aren't strategy: win rates are hints, not proof. Bots that think ahead (v0.58) tell more, and take longer.
/// </summary>
public static class Simulator
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Log lines kept per game, for the examples of stuck games and failed tests.</summary>
    private const int LogLinesPerGame = 40;

    /// <summary>v0.60: one move in so many, somebody is too slow (<see cref="SimulationOptions.TimeRunsOut"/>).</summary>
    private const int TooSlowOneIn = 25;

    public static SimulationReport Run(global::CreateGame game, SimulationOptions options, CancellationToken cancel = default)
    {
        var games = Math.Clamp(options.Games, 1, 5000);
        var maxMoves = Math.Clamp(options.MaxMoves, 10, 20000);
        var limit = TimeSpan.FromSeconds(Math.Clamp(options.TimeLimitSeconds, 1, 600));

        // "For each row" parts (v0.45) are opened once here, so the tests written for each row are tests of their own
        game = Card_Game_Engine.Engine.Tables.TableOpening.Open(game).Game;

        // Each game gets its own copy: setting a game up writes into it (teams on players, ...).
        var json = JsonSerializer.Serialize(game);
        var tests = (game.Tests ?? new()).Where(t => !string.IsNullOrWhiteSpace(t.Formula)).ToList();

        var levels = (options.Bots ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Card_Game_Engine.Engine.Bots.BotLevels.Get).ToList();

        var watch = Stopwatch.StartNew();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(limit);
        var thinking = levels.Any(l => l.TakesTime) ? new ThinkingBots(levels, json, timeout.Token) : null;
        var results = new ConcurrentBag<GameResult>();
        try
        {
            Parallel.For(0, games, new ParallelOptions
            {
                CancellationToken = timeout.Token,
                // Leave room for the live games (and the people playing them) on the same machine.
                MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2),
            }, i =>
            {
                var copy = JsonSerializer.Deserialize<global::CreateGame>(json, Json)!;
                results.Add(PlayOne(i + 1, copy, tests, maxMoves, options.VaryOptions, timeout.Token, options.Seed, thinking, options.TimeRunsOut));
            });
        }
        catch (OperationCanceledException)
        {
            // Time limit: report the games that finished.
        }

        return SimulationReport.Build(game, tests, results.OrderBy(r => r.Number).ToList(), games,
            watch.Elapsed.TotalSeconds, timeout.IsCancellationRequested && !cancel.IsCancellationRequested, thinking?.Note);
    }

    private static GameResult PlayOne(int number, global::CreateGame game, List<GameTest> tests, int maxMoves,
        bool varyOptions, CancellationToken cancel, int? seed = null, ThinkingBots? thinking = null,
        bool timeRunsOut = true)
    {
        var result = new GameResult(number, tests.Count);
        var room = new Room($"sim-{number}") { Log = new GameLog(LogLinesPerGame), Observer = result };
        if (seed is { } s) room.Random = new Random(unchecked(s * 1_000_003 + number)); // (HashCode differs per run)
        try
        {
            room.LoadGame(game);
            if (varyOptions) VaryOptions(room, result);
            room.AllowUndo = false;
            foreach (var (rule, path) in room.AllRules()) result.Paths[rule] = path;
            foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id));
            thinking?.Seat(room);
            result.TrackVariables(room);
            result.StartCards = CountCards(room, out _);

            room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
            AfterEvent(room, result, tests, 0);

            var last = -1;
            var refused = 0;
            while (!room.Ended)
            {
                if (cancel.IsCancellationRequested) throw new OperationCanceledException();
                if (result.Moves >= maxMoves)
                {
                    result.Outcome = GameOutcomeEnum.MoveCap;
                    break;
                }

                // v0.60: somebody is too slow (chance is only drawn while a timer runs, so other games play as before)
                // (with a rule for a moment before the end, half of the time only that long)
                // v0.61: a short timer goes on all the time, however quick they are
                if (timeRunsOut && room.Timers.Next is { } timer && (timer.IsShort && !room.IsAsking
                        ? room.RuleService.ShortTimerIsFirst() && room.RuleService.EndNextTimer()
                        : room.Random.Next(TooSlowOneIn) == 0 && room.RuleService.EndNextTimer(toAnEnd: room.RuleService.NextMoment() == null || room.Random.Next(2) == 0)))
                {
                    result.Moves++;
                    AfterEvent(room, result, tests, result.Moves);
                    continue;
                }

                // Seats take turns like Auto bots do: the next seat after the last one to act that has something to do.
                var (seat, intention) = thinking?.Next(room, last, cancel) ?? NextSeat(room, last);
                if (intention == null && room.RuleService.EndNextTimer()) // v0.60: everybody waits for a timer
                {
                    result.Moves++;
                    AfterEvent(room, result, tests, result.Moves);
                    continue;
                }

                if (intention == null)
                {
                    result.Outcome = GameOutcomeEnum.Stuck;
                    break;
                }

                var problem = BotService.Perform(room, seat, intention);
                room.RuleService.TellTimerEnds(); // v0.60: a time that was over while the rules waited for this answer
                last = seat;
                if (problem != null)
                {
                    // A fresh pick should always be allowed; if the engine keeps refusing, the game can't go on.
                    result.Problem($"A legal-looking move was refused: {problem}");
                    if (++refused > 3 * room.Players.Count)
                    {
                        result.Outcome = GameOutcomeEnum.Stuck;
                        break;
                    }

                    continue;
                }

                refused = 0;
                result.Moves++;
                if (intention.Kind == BotIntentionKindEnum.Button)
                    result.Count(result.Buttons, room.ManualTriggers.FirstOrDefault(b => b.Id == intention.ButtonId)?.Name ?? "?");
                AfterEvent(room, result, tests, result.Moves);
            }

            if (room.Ended)
            {
                result.Outcome = GameOutcomeEnum.Finished;
                result.Won = room.Won;
                result.Ending = Ending(room.EndTitle, room.EndText);
                AtEnd(room, result, tests);
            }
        }
        catch (OperationCanceledException)
        {
            result.Outcome = GameOutcomeEnum.Unfinished;
        }
        catch (Exception e)
        {
            result.Outcome = GameOutcomeEnum.Crashed;
            result.Problem($"The game crashed: {e.Message}");
        }

        result.Actions = room.Log.Step;
        if (result.Outcome is GameOutcomeEnum.Stuck or GameOutcomeEnum.MoveCap or GameOutcomeEnum.Crashed)
            result.Example = Example(room, result);
        return result;
    }

    /// <summary>Simulate's Vary the options: a random allowed value per option, and bots answering Ask at random.</summary>
    private static void VaryOptions(Room room, GameResult result)
    {
        var random = room.Random == Random.Shared ? new Random(HashCode.Combine(result.Number, Environment.TickCount)) : room.Random;
        room.BotsAnswerAtRandom = true;
        var shown = new List<string>();
        foreach (var def in room.Variables.Where(Asking.IsOption))
        {
            if (Asking.RandomValue(def, room.Players, random) is { } value) room.Options[def.Id] = value;
            shown.Add($"{def.Name} = {Asking.Display(def, room.ChosenOption(def), room.Players)}");
        }

        result.Options = shown.Count > 0 ? string.Join(", ", shown) : null;
    }

    internal static (int Seat, BotIntention? Intention) NextSeat(Room room, int last)
    {
        var seats = room.Players.Select(p => p.Id).ToList();
        var start = seats.IndexOf(last) + 1;
        for (var k = 0; k < seats.Count; k++)
        {
            var seat = seats[(start + k) % seats.Count];
            if (BotService.Pick(room, seat) is { } intention) return (seat, intention);
        }

        return (0, null);
    }

    /// <summary>After every event: tests that hold always/never/sometimes, variable ranges, cards.</summary>
    private static void AfterEvent(Room room, GameResult result, List<GameTest> tests, int move)
    {
        // Nobody reads these here; don't let them pile up.
        room.PendingMessages.Clear();
        room.PendingSounds.Clear();
        room.PendingMotions.Clear();
        room.PendingProblems.Clear();

        // v0.58: bots that think are asked like people: a rule waits half done meanwhile, and what always holds may not yet
        if (room.IsAsking) return;

        result.SampleVariables(room);

        var cards = CountCards(room, out var duplicated);
        if (duplicated && result.CardProblem == null)
            result.CardProblem = $"A card was in two places at once after move {move}.";
        else if (cards != result.StartCards && result.CardProblem == null)
            result.CardProblem = $"The table had {cards} cards after move {move} instead of {result.StartCards}.";

        for (var t = 0; t < tests.Count; t++)
        {
            var test = tests[t];
            if (test.Kind is not (GameTestKindEnum.Always or GameTestKindEnum.Never or GameTestKindEnum.Sometimes)) continue;
            var value = Evaluate(room, test, result, t);
            if (value is not { } holds) continue;
            switch (test.Kind)
            {
                case GameTestKindEnum.Always when !holds:
                case GameTestKindEnum.Never when holds:
                    result.Fail(t, move, room);
                    break;
                case GameTestKindEnum.Sometimes when holds:
                    result.Happened[t] = true;
                    break;
            }
        }
    }

    private static void AtEnd(Room room, GameResult result, List<GameTest> tests)
    {
        for (var t = 0; t < tests.Count; t++)
        {
            var test = tests[t];
            if (test.Kind == GameTestKindEnum.AtEnd)
            {
                if (Evaluate(room, test, result, t) == false) result.Fail(t, result.Moves, room);
            }
            else if (test.Kind == GameTestKindEnum.Measure)
            {
                try
                {
                    var value = Expression.Evaluate(test.Formula, new ExpressionContext(room, GameSnapshot.LiveOf(room)));
                    result.Measures[t] = value.Bool is { } b ? (b ? "yes" : "no") : value.ToString();
                }
                catch (ExpressionException e)
                {
                    result.TestErrors[t] ??= e.Message;
                }
            }
        }
    }

    private static bool? Evaluate(Room room, GameTest test, GameResult result, int index)
    {
        try
        {
            return Expression.Evaluate(test.Formula, new ExpressionContext(room, GameSnapshot.LiveOf(room))).AsBool();
        }
        catch (ExpressionException e)
        {
            result.TestErrors[index] ??= e.Message;
            return null;
        }
    }

    /// <summary>Cards on the table, and whether any card id is in two places.</summary>
    private static int CountCards(Room room, out bool duplicated)
    {
        var seen = new HashSet<int>();
        var count = 0;
        duplicated = false;
        foreach (var cell in room.Grid)
        foreach (var card in cell.Cards)
        {
            count++;
            if (!seen.Add(card.Id)) duplicated = true;
        }

        return count;
    }

    private static readonly Regex Digits = new(@"-?\d+");

    /// <summary>How a game ended, numbers replaced by # so "Gold wins 62 to 40" and "Gold wins 61 to 38" count together.</summary>
    private static string Ending(string? title, string? text)
    {
        var parts = new[] { title, text }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => Digits.Replace(p!.Trim(), "#"));
        var ending = string.Join(": ", parts);
        return ending.Length == 0 ? "Game over" : ending;
    }

    private static GameExample Example(Room room, GameResult result) => new(
        result.Number,
        result.Moves,
        result.WithOptions(room.Log.Entries.Select(e => $"{e.Step,5}  {e.Text(room)}")),
        Snapshot(room))
    {
        Seats = result.Outcome == GameOutcomeEnum.Stuck ? SeatsAtEnd(room) : null,
        Cells = CellsAtEnd(room),
    };

    /// <summary>
    /// v0.46: where the cards are when the game stopped, cell by cell ("Seat 3 hand (cell 13): 2"), so a game that
    /// never ends shows why (Opus, Old Maid "Offer" round 9: two players passed cards for 2,000 moves and the report
    /// only showed the moves). Labeled cells and every cell holding cards, at most 16.
    /// </summary>
    private static List<string> CellsAtEnd(Room room) =>
        room.Grid.Select((cell, id) => (cell, id))
            .Where(x => x.cell.Cards.Count > 0 || !string.IsNullOrWhiteSpace(x.cell.Label))
            .Where(x => !x.cell.Unused)
            .Take(16)
            .Select(x => $"{(string.IsNullOrWhiteSpace(x.cell.Label) ? "cell " + x.id : $"{x.cell.Label!.Trim()} (cell {x.id})")}: {x.cell.Cards.Count}")
            .ToList();

    /// <summary>Where a button's picks look and how many cards are there (": it picks from cell 26 (0 cards)").</summary>
    private static string PickCells(Room room, ManualTrigger button)
    {
        var cells = button.Picks.SelectMany(p => p.From).Distinct().Where(c => c >= 0 && c < room.Grid.Count).Take(6)
            .Select(c => $"cell {c} ({room.Grid[c].Cards.Count} cards)").ToList();
        return cells.Count == 0 ? "" : $": it picks from {string.Join(", ", cells)}";
    }

    /// <summary>
    /// Why nobody could do anything: for each seat its buttons with the reason each could not be pressed
    /// (not shown, not available with its condition, no cards to pick) and whether it had a card to move by hand.
    /// </summary>
    internal static List<string> SeatsAtEnd(Room room)
    {
        var lines = new List<string>();
        if (room.IsPaused) lines.Add(room.IsAsking ? "The rules wait for an answer to a question." : "The rules are paused.");
        foreach (var player in room.Players)
        {
            var buttons = new List<string>();
            foreach (var button in room.ManualTriggers.Where(t => room.IsManualTriggerFor(t, player.Id)))
            {
                string state;
                try
                {
                    if (!room.IsManualTriggerShown(button, player.Id))
                        state = $"not shown: {button.ShownWhen}";
                    else if (room.IsManualTriggerAvailable(button, player.Id) != true)
                        state = string.IsNullOrWhiteSpace(button.AvailableWhen) ? "not available" : $"not available: {button.AvailableWhen}";
                    else if (button.Picks.Count > 0 && !Enumerable.Range(0, 8).Any(_ =>
                                 PickEngine.RandomSelection(room, player.Id, button, room.Random) != null))
                        state = "available, but there are no cards to pick for it" + PickCells(room, button);
                    else
                        state = "available";
                }
                catch (Exception e)
                {
                    state = $"can't be worked out: {e.Message}";
                }

                buttons.Add($"\"{button.Name}\" ({state})");
            }

            var moves = 0;
            try { moves = room.Grid.Count > 0 ? MovePermissionEngine.LegalMoves(room, player.Id).Count : 0; }
            catch { /* a broken permission: nothing to move */ }
            lines.Add($"{player.Role}: " + (buttons.Count == 0 ? "has no button" : string.Join(", ", buttons)) +
                      (moves > 0 ? "; may move cards by hand" : "; no card it may move by hand"));
        }

        return lines;
    }

    /// <summary>Every game, player and team variable as players would read it ("Phase = Playing").</summary>
    internal static List<string> Snapshot(Room room)
    {
        var lines = new List<string>();
        foreach (var def in room.Variables.Where(v => v.Scope != VariableScopeEnum.Card))
        foreach (var owner in VariableStore.OwnersOf(def, room.Players, room.Teams))
        {
            var value = room.VariableValues.Get(def.Id, owner);
            if (value == null) continue;
            lines.Add($"{def.Name}{OwnerSuffix(room, def, owner)} = {VariableValues.Display(def, value, room.Players)}");
        }

        return lines;
    }

    internal static string OwnerSuffix(Room room, VariableDefinition def, int owner) => def.Scope switch
    {
        VariableScopeEnum.Player => $" ({room.GetPlayer(owner)?.Role ?? owner.ToString(CultureInfo.InvariantCulture)})",
        VariableScopeEnum.Team => $" ({room.Teams.FirstOrDefault(t => t.Id == owner)?.Name ?? owner.ToString(CultureInfo.InvariantCulture)})",
        _ => "",
    };
}

public enum GameOutcomeEnum
{
    Finished = 0,
    Stuck = 1,
    MoveCap = 2,
    Crashed = 3,
    Unfinished = 4,
}

/// <summary>A stuck or failing game: its last log lines and its variables at that moment.</summary>
public record GameExample(int Game, int Move, List<string> Log, List<string> Variables)
{
    /// <summary>A stuck game: per seat, what it could do when the game stopped (its buttons and why not, cards to move).</summary>
    public List<string>? Seats { get; init; }

    /// <summary>How many cards each labeled cell (and every cell holding cards) has at that moment.</summary>
    public List<string>? Cells { get; init; }
}

/// <summary>Everything one simulated game reports; also the room's observer while it plays.</summary>
internal sealed class GameResult : IGameObserver
{
    public GameResult(int number, int tests)
    {
        Number = number;
        Happened = new bool[tests];
        FailedAt = new GameExample?[tests];
        TestErrors = new string?[tests];
        Measures = new string?[tests];
    }

    public int Number { get; }
    public GameOutcomeEnum Outcome { get; set; } = GameOutcomeEnum.Unfinished;
    public int Moves { get; set; }
    public int Actions { get; set; }
    public string? Ending { get; set; }

    /// <summary>v0.58: who won, as End Game said it.</summary>
    public WhoWon Won { get; set; } = WhoWon.NotSaid;

    public int StartCards { get; set; }
    public string? CardProblem { get; set; }
    public GameExample? Example { get; set; }

    public Dictionary<Rule, int> Rules { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>This game's rules by their builder path (each game has its own copy of the rules).</summary>
    public Dictionary<Rule, string> Paths { get; } = new(ReferenceEqualityComparer.Instance);
    public Dictionary<string, int> Buttons { get; } = new();
    public HashSet<string> Problems { get; } = new();
    public HashSet<string> Traps { get; } = new();

    public bool[] Happened { get; }
    public GameExample?[] FailedAt { get; }
    public string?[] TestErrors { get; }
    public string?[] Measures { get; }

    /// <summary>Per variable and owner: lowest and highest number seen, and the value at the end.</summary>
    public Dictionary<(int Variable, int Owner), VariableTrack> Variables { get; } = new();

    public void RuleFired(Rule rule) => Rules[rule] = Rules.GetValueOrDefault(rule) + 1;
    public void Problem(string text) => Problems.Add(text);
    public void Trap(string text) => Traps.Add(text);

    public void Count(Dictionary<string, int> counts, string key) => counts[key] = counts.GetValueOrDefault(key) + 1;

    public void Fail(int test, int move, Room room) =>
        FailedAt[test] ??= new GameExample(Number, move,
            WithOptions(room.Log.Entries.Select(e => $"{e.Step,5}  {e.Text(room)}")), Simulator.Snapshot(room));

    /// <summary>Vary the options: the options this game was played with ("Mode = Hard, Lives = 2"); else null.</summary>
    public string? Options { get; set; }

    /// <summary>A game's log lines, after a first line naming its options when they were varied.</summary>
    public List<string> WithOptions(IEnumerable<string> log) =>
        (Options == null ? log : log.Prepend($"Options: {Options}")).ToList();

    /// <summary>The game went wrong: stuck, out of moves, crashed, or a test failed in it.</summary>
    public bool WentWrong => Outcome is GameOutcomeEnum.Stuck or GameOutcomeEnum.MoveCap or GameOutcomeEnum.Crashed ||
                             FailedAt.Any(f => f != null);

    public void TrackVariables(Room room)
    {
        foreach (var def in room.Variables.Where(v => v.Scope != VariableScopeEnum.Card))
        foreach (var owner in VariableStore.OwnersOf(def, room.Players, room.Teams))
            Variables[(def.Id, owner)] = new VariableTrack();
    }

    public void SampleVariables(Room room)
    {
        foreach (var ((id, owner), track) in Variables)
        {
            var def = room.GetVariable(id);
            var value = room.VariableValues.Get(id, owner);
            if (def == null || value == null) continue;
            track.End = VariableValues.Display(def, value, room.Players);
            if (def.Type == VariableTypeEnum.Number && double.TryParse(value, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var n))
            {
                track.Min = Math.Min(track.Min ?? n, n);
                track.Max = Math.Max(track.Max ?? n, n);
                track.EndNumber = n;
            }
        }
    }
}

internal sealed class VariableTrack
{
    public double? Min { get; set; }
    public double? Max { get; set; }
    public double? EndNumber { get; set; }
    public string? End { get; set; }
}

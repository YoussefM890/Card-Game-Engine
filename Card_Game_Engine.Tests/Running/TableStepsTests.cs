using System.Text.Json;
using Card_Game_Engine.Engine.Looks;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Card_Game_Engine.Tests.Simulation;
using Action = Card_Game_Engine.Models.Global.Classes.Action;

namespace Card_Game_Engine.Tests.Running;

/// <summary>
/// v0.55: an update tells the board what the table looked like after each of its steps, so it can play them on a
/// table that is true at every step. What it tells is exactly the board each viewer would have had then.
/// </summary>
public class TableStepsTests
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static IEnumerable<object[]> Games() => LibraryGamesTests.Games();

    /// <summary>A table as a viewer has it, cell by cell.</summary>
    private static Dictionary<int, CellCards> Board(Room room, string viewer) => room.GetTransferGrid(viewer)
        .ToDictionary(c => c.Id, c => new CellCards(c.Id, c.TopCard, c.Cards, c.Count) { Under = c.Under });

    private static string Text(CellCards cell) => JsonSerializer.Serialize(cell);

    /// <summary>The scores a viewer reads, by variable and owner (v0.59).</summary>
    private static Dictionary<(int, int), string> Scores(Room room, string viewer) =>
        room.GetScores(room.GetPlayerIdForUser(viewer)).ToDictionary(v => (v.VariableId, v.OwnerId), v => v.Display);

    /// <summary>
    /// Plays a Library game with bots, one action at a time, and keeps what every seat and a spectator really had on
    /// their board after each action. Then what the update tells must rebuild exactly those boards.
    /// </summary>
    [Theory]
    [MemberData(nameof(Games))]
    public void Every_step_shows_each_viewer_the_board_they_had_then(string name)
    {
        var json = File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), name + ".json"));
        var room = new Room("steps") { Random = new Random(7), Debugger = new DebugSession { Mode = DebugModeEnum.Step } };
        room.AddUser(new User("watcher", true, "Watcher"));
        room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(json, Json)!);
        foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id));
        var viewers = room.Players.Select(p => BotSeat.UserIdFor(p.Id)).Append("watcher").ToList();
        var last = -1;
        var steps = 0;

        void Play(System.Action start)
        {
            var before = viewers.ToDictionary(v => v, v => Board(room, v));
            var scoresBefore = viewers.ToDictionary(v => v, v => Scores(room, v));
            var then = new Dictionary<int, Dictionary<string, Dictionary<int, CellCards>>>();
            var scoresThen = new Dictionary<int, Dictionary<string, Dictionary<(int, int), string>>>();
            void Keep()
            {
                then[room.MotionStep] = viewers.ToDictionary(v => v, v => Board(room, v));
                scoresThen[room.MotionStep] = viewers.ToDictionary(v => v, v => Scores(room, v));
            }

            var number = room.MotionStep;
            start();
            if (room.MotionStep != number) Keep();
            while (room.IsDebugPaused && room.RuleService.Step()) Keep();

            // v0.61: steps the game shows as one (Chess sets its board up at once) are told as the last of them
            var joined = room.Table.Pending.Select(s => s.Step).Except(Staging.Of(room).Steps.Select(s => s.Step)).ToHashSet();
            foreach (var viewer in viewers)
            {
                var board = before[viewer];
                var told = room.GetTransferSteps(viewer).ToDictionary(s => s.Step);
                var motions = room.GetTransferMotions(viewer).ToLookup(m => m.Step);
                var scores = scoresBefore[viewer];
                foreach (var step in then.Keys.OrderBy(s => s))
                {
                    if (joined.Contains(step))
                    {
                        Assert.False(told.ContainsKey(step) || motions[step].Any(), $"{name}, {viewer}: step {step} is told with a later one");
                        continue;
                    }

                    var old = new Dictionary<int, CellCards>(board);
                    foreach (var score in told.GetValueOrDefault(step)?.Scores ?? new()) scores[(score.VariableId, score.OwnerId)] = score.Display;
                    // Only values that nothing is watched in between may wait for the next step
                    if (motions[step].Any() || told.GetValueOrDefault(step)?.Cells.Count > 0) SameScores(scoresThen[step][viewer], scores, $"{name}, {viewer}, step {step}");
                    foreach (var cell in told.GetValueOrDefault(step)?.Cells ?? new())
                    {
                        Assert.NotEqual(Text(board[cell.Id]), Text(cell)); // nothing is told that this viewer can't tell
                        board[cell.Id] = cell;
                    }

                    foreach (var (id, cell) in then[step][viewer])
                        Assert.True(Text(cell) == Text(board[id]), $"{name}, {viewer}, step {step}, cell {id}:\n{Text(cell)}\n{Text(board[id])}");
                    CheckMoves(motions[step], old, board, $"{name}, {viewer}, step {step}");
                    steps++;
                }

                foreach (var (id, cell) in Board(room, viewer)) Assert.Equal(Text(cell), Text(board[id]));
                SameScores(Scores(room, viewer), scores, $"{name}, {viewer}, at the end");
            }

            room.PendingMotions.Clear();
            room.PendingMessages.Clear();
            room.Table.Sent();
        }

        Play(() => room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart));
        for (var move = 0; move < 40 && !room.Ended; move++)
        {
            var seats = room.Players.Select(p => p.Id).ToList();
            var next = Enumerable.Range(1, seats.Count).Select(k => seats[(seats.IndexOf(last) + k) % seats.Count])
                .Select(seat => (Seat: seat, Intention: BotService.Pick(room, seat))).FirstOrDefault(x => x.Intention != null);
            if (next.Intention == null) break;
            Play(() => BotService.Perform(room, next.Seat, next.Intention));
            last = next.Seat;
        }

        Play(() =>
        {
            room.Debugger!.ClearHistory();
            room.SetUpAgain();
        });
        Assert.True(steps > 20, $"{name}: only {steps} steps were played");
    }

    private static void SameScores(Dictionary<(int, int), string> real, Dictionary<(int, int), string> shown, string where) =>
        Assert.True(real.All(s => shown.GetValueOrDefault(s.Key) == s.Value) && real.Count == shown.Count, $"{where}: " +
            string.Join(", ", real.Where(s => shown.GetValueOrDefault(s.Key) != s.Value).Select(s => $"{s.Key} is {s.Value}, shown {shown.GetValueOrDefault(s.Key)}")));

    /// <summary>Where a move says its cards lay and land is where they are on this viewer's boards.</summary>
    private static void CheckMoves(IEnumerable<CardMotion> motions, Dictionary<int, CellCards> before,
        Dictionary<int, CellCards> after, string where)
    {
        foreach (var move in motions.Where(m => m.Kind == CardMotionKindEnum.Move))
        {
            Assert.Equal(move.Count, move.Places!.Count);
            if (before[move.From].Cards is { } from)
                Assert.All(move.Places, place => Assert.True(place >= 0 && place < from.Count, $"{where}: from place {place} of {from.Count}"));
            if (after[move.To!.Value].Cards is not { } to)
            {
                Assert.Null(move.LandsAt);
                continue;
            }

            Assert.Equal(move.Count, move.Flying);
            Assert.Equal(move.Count, move.LandsAt!.Count);
            if (move.Cards == null) continue; // cards collected for a new game: the board after the step says it all
            for (var i = 0; i < move.LandsAt.Count; i++)
                Assert.True(to[move.LandsAt[i]].Id == move.Cards![i].Id, $"{where}: card {i} lands at {move.LandsAt[i]}");
        }
    }

    // Seat 1's hand (0, a fan only they see), Seat 2's hand (1), a pile everyone sees (2), the deck (3, face down).
    private const string Small = """
        {
          "width": 4, "height": 1, "startingPosition": 3, "modules": ["variables"],
          "players": [{"id": -1, "role": "Seat 1"}, {"id": -2, "role": "Seat 2"}],
          "variables": [{"id": 1, "name": "Health", "scope": 3, "type": 0, "initialValue": "3", "visibility": {"audiences": [0]}},
                        {"id": 2, "name": "Points", "scope": 1, "type": 0, "visibility": {"audiences": [0]}},
                        {"id": 3, "name": "Secret", "scope": 1, "type": 0, "visibility": {"audiences": [2]}}],
          "grid": {
            "0": {"id": 0, "visibility": 4, "visibleTo": [-1], "layout": "fan"},
            "1": {"id": 1, "visibility": 4, "visibleTo": [-2], "layout": "fan"},
            "2": {"id": 2, "visibility": 2},
            "3": {"id": 3, "visibility": 3}
          },
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}, {"value": 7, "suit": 1}, {"value": 8, "suit": 4}],
          "rules": []
        }
        """;

    private static Action Do(ActionEnum action, params (ActionParameterEnum Id, string Value)[] parameters)
    {
        var made = new Action { Id = (int)action };
        made.Parameters.AddRange(parameters.Select(p => new Parameter { Id = (int)p.Id, Value = p.Value }));
        return made;
    }

    private static Action Move(int from, int to, int count) => Do(ActionEnum.MoveCard, (ActionParameterEnum.FromPosition, $"{from}"),
        (ActionParameterEnum.ToPosition, $"{to}"), (ActionParameterEnum.CardCount, $"{count}"));

    private static TestGame Watched(bool watched = true)
    {
        var game = new TestGame(Small);
        game.Room.Started = true;
        if (watched) game.Room.AddUser(new User("watcher", true, "Watcher"));
        game.Room.Bots.Add(new BotSeat(-1));
        game.Room.Bots.Add(new BotSeat(-2));
        return game;
    }

    private static List<TableStepView> Steps(TestGame game, int seat) => game.Room.GetTransferSteps(BotSeat.UserIdFor(seat));

    [Fact]
    public void A_card_that_comes_and_goes_in_one_update_is_shown_where_it_was_in_between()
    {
        var game = Watched();
        game.Room.RuleService.ProcessActions(new() { Move(3, 2, 1), Move(2, 0, 1) });
        var steps = Steps(game, -2);
        Assert.Equal(2, steps.Count);
        Assert.NotEqual(0, steps[0].Cells.Single(c => c.Id == 2).TopCard!.Id);
        Assert.Null(steps[1].Cells.Single(c => c.Id == 2).TopCard);
        // and it goes face down into a hand they don't see
        Assert.Equal(0, steps[1].Cells.Single(c => c.Id == 0).Cards!.Single().Id);
    }

    [Fact]
    public void Sorting_a_hand_is_told_only_to_the_one_who_sees_it()
    {
        var game = Watched();
        game.Room.RuleService.ProcessActions(new() { Move(3, 0, 4) });
        game.Room.Table.Sent();
        game.Room.RuleService.ProcessActions(new() { Do(ActionEnum.SortCards, (ActionParameterEnum.AtPositions, "0"), (ActionParameterEnum.By, "this.Rank")) });
        game.Room.RuleService.ProcessActions(new() { Do(ActionEnum.SortCards, (ActionParameterEnum.AtPositions, "0"), (ActionParameterEnum.By, "0 - this.Rank")) });
        Assert.NotEmpty(Steps(game, -1));
        Assert.All(Steps(game, -1), step => Assert.True(step.Sorted));
        Assert.Empty(Steps(game, -2));
        Assert.Empty(game.Room.GetTransferSteps("watcher"));
    }

    [Fact]
    public void A_card_value_changes_at_its_own_step()
    {
        var game = Watched();
        game.Room.RuleService.ProcessActions(new() { Move(3, 2, 1),
            Do(ActionEnum.ChangeVariable, (ActionParameterEnum.Variable, "1"), (ActionParameterEnum.AtPositions, "2"), (ActionParameterEnum.Value, "-2")) });
        Assert.Equal(new[] { "Health: 3", "Health: 1" }, Steps(game, -1).Select(s => s.Cells.Single(c => c.Id == 2).TopCard!.Info));
    }

    private static Action Points(int variable, int player, int by) => Do(ActionEnum.ChangeVariable, (ActionParameterEnum.Variable, $"{variable}"),
        (ActionParameterEnum.Players, $"{player}"), (ActionParameterEnum.Value, $"{by}"));

    private static string Told(IEnumerable<TableStepView> steps) => string.Join(" | ", steps.Select(s =>
        $"{(s.Cells.Count > 0 ? "cards " : "")}{string.Join(",", (s.Scores ?? new()).Select(v => $"{v.Name}{v.OwnerId}={v.Display}"))}"));

    [Fact]
    public void A_score_changes_at_its_own_step_and_only_for_those_who_may_read_it()
    {
        var game = Watched();
        game.Room.RuleService.ProcessActions(new() { Move(3, 2, 1), Points(2, -1, 2), Points(2, -1, 1), Points(3, -2, 5), Move(3, 2, 1), Points(2, -2, 4) });
        // Two changes with nothing to watch in between are one; seat 2's own secret is told to nobody else
        Assert.Equal("cards  | Points-1=3 | cards  | Points-2=4", Told(Steps(game, -1)));
        Assert.Equal("cards  | Points-1=3,Secret-2=5 | cards  | Points-2=4", Told(Steps(game, -2)));
        Assert.Equal(Told(Steps(game, -1)), Told(game.Room.GetTransferSteps("watcher")));
        // and the bots don't wait for a value outside the cards
        Assert.Equal(0, MotionTiming.EstimateMs(new(), Steps(game, -1).Where(s => s.Cells.Count == 0).ToList(), null));
    }

    [Fact]
    public void Values_that_change_very_often_never_make_the_board_jump()
    {
        var game = Watched();
        game.Room.RuleService.ProcessActions(Enumerable.Range(0, TableSteps.Most + 50).Select(_ => Points(2, -1, 1)).Append(Move(3, 2, 1)).ToList());
        Assert.False(game.Room.Table.TooMany);
        Assert.Equal($"Points-1={TableSteps.Most + 50} | cards ", Told(Steps(game, -1)));
    }

    [Fact]
    public void Nothing_is_kept_while_nobody_watches()
    {
        var game = Watched(false);
        game.Room.RuleService.ProcessActions(new() { Move(3, 2, 1) });
        Assert.Empty(game.Room.Table.Pending);
    }

    [Fact]
    public void Far_too_many_steps_are_not_sent_and_the_board_jumps_to_the_end()
    {
        var game = Watched();
        game.Room.RuleService.ProcessActions(Enumerable.Range(0, TableSteps.Most + 2).Select(i => i % 2 == 0 ? Move(3, 2, 1) : Move(2, 3, 1)).ToList());
        Assert.Empty(Steps(game, -1));
        Assert.Empty(game.Room.GetTransferMotions(BotSeat.UserIdFor(-1)));
        // The next update is played again
        game.Room.PendingMotions.Clear();
        game.Room.Table.Sent();
        game.Room.RuleService.ProcessActions(new() { Move(3, 2, 1) });
        Assert.Single(Steps(game, -1));
    }

    [Fact]
    public void Bots_wait_as_long_as_the_board_plays()
    {
        static CardMotion Moves(int step, int flying) => new(CardMotionKindEnum.Move, step, 0, 1, flying, null, Flying: flying);
        double Ms(List<CardMotion> motions, params TableStepView[] steps) => MotionTiming.EstimateMs(motions, steps.ToList(), null);
        Assert.Equal(380, Ms(new() { Moves(1, 1) }));
        Assert.Equal(380 + 70, Ms(new() { Moves(1, 1), Moves(1, 1) }));
        Assert.Equal(380 + 12 * 400.0 / 13, Ms(new() { Moves(1, 13) }), 3);
        Assert.Equal(380 + 420, Ms(new() { Moves(1, 1) }, new TableStepView(2, new(), true)));
        Assert.Equal(0, Ms(new(), new TableStepView(2, new(), false)));
    }

    [Fact]
    public void Every_card_seen_lying_on_its_own_flies_and_a_pile_flies_as_a_small_stack()
    {
        var game = Watched();
        game.Room.RuleService.ProcessActions(new() { Move(3, 2, 4), Move(2, 0, 4), Move(0, 3, 4) });
        Assert.Equal(new[] { 3, 4, 4 }, game.Room.PendingMotions.Select(m => m.Flying));
    }
}

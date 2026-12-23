using System.Text.Json;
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
        .ToDictionary(c => c.Id, c => new CellCards(c.Id, c.TopCard, c.Cards, c.Count));

    private static string Text(CellCards cell) => JsonSerializer.Serialize(cell);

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
            var then = new Dictionary<int, Dictionary<string, Dictionary<int, CellCards>>>();
            void Keep() => then[room.MotionStep] = viewers.ToDictionary(v => v, v => Board(room, v));
            var number = room.MotionStep;
            start();
            if (room.MotionStep != number) Keep();
            while (room.IsDebugPaused && room.RuleService.Step()) Keep();

            foreach (var viewer in viewers)
            {
                var board = before[viewer];
                var told = room.GetTransferSteps(viewer).ToDictionary(s => s.Step);
                var motions = room.GetTransferMotions(viewer).ToLookup(m => m.Step);
                foreach (var step in then.Keys.OrderBy(s => s))
                {
                    var old = new Dictionary<int, CellCards>(board);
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
          "variables": [{"id": 1, "name": "Health", "scope": 3, "type": 0, "initialValue": "3", "visibility": {"audiences": [0]}}],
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

using System.Text.Json;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;
using Card_Game_Engine.Tests.Simulation;
using Xunit.Abstractions;

namespace Card_Game_Engine.Tests.Looks;

/// <summary>
/// v0.56, cards that leave on the tap, over real games: what a player's screen is told beforehand is what the tap then
/// does, and it is the same whatever the cards are that this player can't see.
/// </summary>
public class EarlyMovesTests(ITestOutputHelper output)
{
    private const int Moves = 45;

    public static IEnumerable<object[]> Games() =>
        Directory.GetFiles(LibraryGamesTests.Folder(), "*.json").Select(Path.GetFileNameWithoutExtension)
            .Where(name => name != "index").Select(name => new object[] { name! });

    [Theory, MemberData(nameof(Games))]
    public void What_is_told_is_what_happens_and_gives_no_card_away(string name)
    {
        var random = new Random(5);
        var room = new Room("early") { Random = new Random(11), Log = new GameLog(50) };
        room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), name + ".json")),
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!);
        room.AllowUndo = false;
        foreach (var player in room.Players)
        {
            room.Bots.Add(new BotSeat(player.Id));
            room.AddUser(new User($"u{player.Id}", false, player.Role));
            room.UserPlayerAssociations.Add(new RoomUserPlayer { UserId = $"u{player.Id}", PlayerId = player.Id });
        }

        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        int told = 0, taps = 0, drops = 0, last = -1;
        for (var move = 0; move < Moves && !room.Ended; move++)
        {
            room.PendingMotions.Clear();
            var seats = room.Players.Select(p => p.Id).ToList();
            var turn = Enumerable.Range(1, seats.Count).Select(k => seats[(seats.IndexOf(last) + k) % seats.Count])
                .Select(seat => (Seat: seat, Does: BotService.Pick(room, seat))).FirstOrDefault(x => x.Does != null);
            if (turn.Does == null) break;

            if (Rehearsal.Of(room, $"u{turn.Seat}") is { } moment)
            {
                var now = GameState.Capture(room);
                var early = room.Rehearsal.For(moment, turn.Seat, null, () => false, int.MaxValue);
                told += early.Count(e => e.Cards.Count > 0);
                drops += early.Count(e => e.Drops.Count > 0);
                taps += PickEngine.View(room, turn.Seat)?.Starts.Sum(s => s.Cards.Count) ?? 0;
                taps += room.ManualTriggers.Count(t => t.IsButton && t.Picks.Count == 0 && room.IsManualTriggerAvailable(t, turn.Seat));

                foreach (var one in early.Where(e => e.Cards.Count > 0))
                {
                    Assert.Equal(one.Cards, Really(room, turn.Seat, one));
                    now.Restore(room);
                }

                Mix(room, turn.Seat, random);
                var other = room.Rehearsal.For(Rehearsal.Of(room, $"u{turn.Seat}")!, turn.Seat, null, () => false, int.MaxValue);
                Assert.Equal(JsonSerializer.Serialize(early), JsonSerializer.Serialize(other));
                now.Restore(room);
            }

            Assert.Null(BotService.Perform(room, turn.Seat, BotService.Pick(room, turn.Seat)!));
            last = turn.Seat;
        }

        output.WriteLine($"EARLY {name}: {told} of {taps} taps start early, {drops} show where to drop");
    }

    /// <summary>The first cards the tap really moves.</summary>
    private static List<CardWay> Really(Room room, int player, EarlyMove tap)
    {
        room.PendingMotions.Clear();
        var lay = room.Grid.SelectMany(c => c.Cards.Select((card, place) => (card.Id, c.Id, place))).ToDictionary(x => x.Item1, x => (Cell: x.Item2, Place: x.place));
        if (tap.Cell is not { } cell) room.RuleService.FireTriggerIfFound(tap.ActionId!.Value, $"u{player}");
        else
        {
            var done = PickEngine.Click(room, player, cell, tap.Index, null, tap.ActionId, tap.DoubleClick);
            Assert.Equal(PickOutcomeEnum.Done, done.Outcome);
            room.RuleService.FireAction(done.Action!, $"u{player}", done.Picks!);
        }

        var first = room.PendingMotions.Where(m => m.Step == room.PendingMotions[0].Step && m.Part == room.PendingMotions[0].Part);
        return first.SelectMany(m => m.CardIds.Select(id => new CardWay(lay[id].Cell, lay[id].Place, m.To!.Value))).ToList();
    }

    /// <summary>The cards this player can't see change places among themselves.</summary>
    private static void Mix(Room room, int player, Random random)
    {
        var unseen = room.Grid.SelectMany(cell => cell.Cards.Select((card, place) => (cell, place, card)))
            .Where(x => !room.CanSee(x.card, x.cell, player) || (x.place > 0 && !CellLayouts.ShowsSeveral(x.cell.Layout))).ToList();
        var cards = unseen.Select(x => x.card).ToArray();
        random.Shuffle(cards);
        for (var i = 0; i < unseen.Count; i++) unseen[i].cell.Cards[unseen[i].place] = cards[i];
    }
}

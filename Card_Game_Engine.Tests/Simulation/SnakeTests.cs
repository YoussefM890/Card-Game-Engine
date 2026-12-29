using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Xunit.Abstractions;

namespace Card_Game_Engine.Tests.Simulation;

/// <summary>
/// The Library's Snake to its end: bots at random never get far, so here somebody steers who sees the whole field and never
/// goes where the snake would lock itself in. 100 apples must win, with a snake 103 squares long and enough cards for it.
/// </summary>
public class SnakeTests(ITestOutputHelper output)
{
    private const int Rows = 22, Columns = 20, Seat = -1;

    [Theory]
    [InlineData("End the game")]
    [InlineData("Lead to the other side")]
    public void A_hundred_apples_win(string walls)
    {
        var json = File.ReadAllText(Path.Combine(LibraryGamesTests.Folder(), "snake.json"));
        var file = JsonNode.Parse(json)!;
        var always = file["tests"]!.AsArray().Where(t => $"{t!["name"]}" != "An apple is eaten").Select(t => $"{t!["formula"]}").ToList();
        var game = new TestGame(json);
        var room = game.Room;
        room.Random = new Random(7);
        room.Bots.Add(new BotSeat(Seat));
        var question = game.Var("Walls");
        room.Options[question.Id] = question.Options!.Single(o => o.Name == walls).Id.ToString();
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        Assert.Equal(walls, game.Shown("Walls"));

        int Number(string name) => int.Parse(game.Eval(name, Seat).ToString()!);
        var body = new LinkedList<int>(new[] { Number("game.Head"), Number("game.Head") - 1, Number("game.Tail") }); // head first
        var (way, steps) = (0, 0);
        for (var apple = Number("game.Apple_At"); !room.Ended; steps++)
        {
            Assert.True(steps < 20000, "It never comes to an end.");
            var next = Steer(body, apple, walls != "End the game");
            if (next != way) Press(room, way = next);
            Assert.True(room.RuleService.EndNextTimer(), "The snake stands still.");

            body.AddFirst(Ahead(body.First!.Value, way));
            var ate = body.First.Value == apple;
            if (!ate) body.RemoveLast();
            if (room.Ended || !ate) continue;
            Assert.Equal((body.First.Value, body.Last!.Value, body.Count), (Number("game.Head"), Number("game.Tail"), Number("game.Length")));
            apple = Number("game.Apple_At");
            Assert.DoesNotContain(apple, body);
            Assert.All(always, formula => Assert.True(game.Eval(formula).ToString() is "Yes" or "True" or "true", formula));
        }

        output.WriteLine($"{walls}: {steps} steps, \"{room.EndTitle}\" {room.EndText}");
        Assert.Equal(("100 apples!", 100, 103), (room.EndTitle, Number("me.Apples"), body.Count));
        Assert.Equal(new[] { Seat }, room.Won.PlayerIds);
    }

    private static void Press(Room room, int way)
    {
        var turn = room.ManualTriggers.Single();
        Assert.True(room.IsManualTriggerAvailable(turn, Seat));
        var arrow = new[] { "Arrow up", "Arrow right", "Arrow down", "Arrow left" }[way - 1];
        var (cell, card) = turn.Picks[0].From.Select(id => room.Grid[id]).Select(c => (c, c.Cards.Single())).Single(x => x.Item2.Name.StartsWith(arrow));
        var picks = PickSet.For(turn);
        picks.Groups[0].Cards.Add(new PickedCard(card.Id, cell.Id));
        Assert.True(PickEngine.Valid(room, Seat, turn, picks));
        room.RuleService.FireAction(turn, BotSeat.UserIdFor(Seat), picks);
    }

    /// <summary>1 up, 2 right, 3 down, 4 left; over an edge to the other side.</summary>
    private static int Ahead(int n, int way) =>
        (n / Columns + (way == 3 ? 1 : way == 1 ? -1 : 0) + Rows) % Rows * Columns + (n % Columns + (way == 2 ? 1 : way == 4 ? -1 : 0) + Columns) % Columns;

    private static bool OverTheEdge(int n, int way) =>
        way switch { 1 => n < Columns, 3 => n >= (Rows - 1) * Columns, 2 => n % Columns == Columns - 1, _ => n % Columns == 0 };

    private static IEnumerable<(int Way, int To)> From(int n, bool around) =>
        Enumerable.Range(1, 4).Where(way => around || !OverTheEdge(n, way)).Select(way => (way, Ahead(n, way)));

    /// <summary>The first way of the shortest path to the apple, as long as the snake can still follow its own tail afterwards; else the way that keeps it longest.</summary>
    private static int Steer(LinkedList<int> body, int apple, bool around)
    {
        if (Route(body.First!.Value, apple, body.SkipLast(1).ToHashSet(), around) is { } path)
        {
            var there = new LinkedList<int>(body);
            foreach (var way in path) there.AddFirst(Ahead(there.First!.Value, way));
            while (there.Count > body.Count + 1) there.RemoveLast();
            if (Route(there.First!.Value, there.Last!.Value, there.SkipLast(1).ToHashSet(), around) != null) return path[0];
        }

        var blocked = body.SkipLast(1).ToHashSet();
        return From(body.First.Value, around).Where(x => !blocked.Contains(x.To))
            .Select(x => (x.Way, Length: Route(x.To, body.Last!.Value, blocked, around)?.Count ?? (x.To == body.Last.Value ? 0 : -1)))
            .OrderByDescending(x => x.Length).First().Way;
    }

    private static List<int>? Route(int from, int to, HashSet<int> blocked, bool around)
    {
        var came = new Dictionary<int, (int From, int Way)> { [from] = (-1, 0) };
        var queue = new Queue<int>(new[] { from });
        while (queue.TryDequeue(out var at))
        {
            if (at == to && at != from)
            {
                var ways = new List<int>();
                for (var n = at; n != from; n = came[n].From) ways.Insert(0, came[n].Way);
                return ways;
            }

            foreach (var (way, next) in From(at, around))
                if (!blocked.Contains(next) && came.TryAdd(next, (at, way))) queue.Enqueue(next);
        }

        return null;
    }
}

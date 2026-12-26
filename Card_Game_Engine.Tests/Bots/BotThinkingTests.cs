using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Bots;

/// <summary>v0.58: who won, what each seat remembers of the cards, and bots that think ahead.</summary>
public class BotThinkingTests
{
    // Two seats, three buttons each that end the game at once, and "Wait" that passes. The 4 cards lie at cell 0.
    private static string Game(string winSettings = """{"id": 45, "value": "me"}""") => $$"""
        {
          "width": 4, "height": 1, "startingPosition": 0, "modules": ["variables", "permissions", "teams"],
          "permissions": {"denyByDefault": true, "entries": []},
          "players": [{"id": -1, "role": "Seat 1", "teamId": 1}, {"id": -2, "role": "Seat 2", "teamId": 2}],
          "teams": [{"id": 1, "name": "Gold"}, {"id": 2, "name": "Blue"}],
          "startingDeck": [{"value": 1, "suit": 1}, {"value": 2, "suit": 1}, {"value": 3, "suit": 1}, {"value": 4, "suit": 1}],
          "variables": [{"id": 1, "name": "Score", "type": 0, "scope": 1, "initialValue": "0"}],
          "manualTriggers": [{"id": -1, "name": "Good", "visibleTo": [-1, -2]}, {"id": -2, "name": "Bad", "visibleTo": [-1, -2]},
                             {"id": -3, "name": "Wait", "visibleTo": [-1, -2]}],
          "rules": [
            {"description": "Good", "triggers": [{"id": -1, "parameters": []}], "rules": [],
             "actions": [{"id": 12, "parameters": [{"id": 9, "value": "Over"}, {{winSettings}}]}]},
            {"description": "Bad", "triggers": [{"id": -2, "parameters": []}], "rules": [],
             "actions": [{"id": 12, "parameters": [{"id": 9, "value": "Over"}, {"id": 45, "value": "game.players.where(p => p <> me)"}]}]}
          ]
        }
        """;

    private static Room Started(string json)
    {
        var room = new TestGame(json).Room;
        foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id));
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        return room;
    }

    private static WhoWon After(string settings, int button = -1)
    {
        var room = Started(Game(settings));
        room.RuleService.FireTriggerIfFound(button, BotSeat.UserIdFor(-1));
        Assert.True(room.Ended);
        return room.Won;
    }

    [Fact]
    public void End_game_says_who_won()
    {
        Assert.Equal((WhoWonEnum.Players, 1.0, 0.0), Told(After("""{"id": 45, "value": "me"}""")));
        Assert.Equal((WhoWonEnum.Players, 1.0, 1.0), Told(After("""{"id": 45, "value": "-1,-2"}""")));
        Assert.Equal((WhoWonEnum.Teams, 0.0, 1.0), Told(After("""{"id": 46, "value": "2"}""")));
        Assert.Equal((WhoWonEnum.Draw, 0.5, 0.5), Told(After("""{"id": 47, "value": "draw"}""")));
        Assert.Equal((WhoWonEnum.Nobody, 0.0, 0.0), Told(After("""{"id": 47, "value": "nobody"}""")));
        Assert.Equal((WhoWonEnum.Players, 0.0, 1.0), Told(After("""{"id": 45, "value": "me"}""", button: -2)));
        // A game made before v0.58 says nothing, and ends as always
        Assert.Equal((WhoWonEnum.NotSaid, null, null), Told(After("""{"id": 10, "value": "text"}""")));

        static (WhoWonEnum, double?, double?) Told(WhoWon won) => (won.Kind, won.WorthTo(-1), won.WorthTo(-2));
    }

    [Fact]
    public void Undo_and_a_saved_state_keep_who_won_and_what_seats_remember()
    {
        var room = Started(Game());
        var before = GameState.Capture(room);
        room.RuleService.FireTriggerIfFound(-1, BotSeat.UserIdFor(-1));
        var after = GameState.Capture(room);
        before.Restore(room);
        Assert.Equal(WhoWonEnum.NotSaid, room.Won.Kind);
        after.Restore(room);
        Assert.Equal(1, room.Won.WorthTo(-1));
        Assert.NotNull(room.Memory);
    }

    [Fact]
    public void A_thinking_bot_takes_the_win_and_leaves_what_loses()
    {
        foreach (var level in BotLevels.All.Where(l => l.TakesTime))
        foreach (var seat in new[] { -1, -2 })
        {
            var room = Started(Game());
            var judge = Judge.Practise(room, room.Opening, null, TimeSpan.FromMinutes(1), new Random(1), default, games: 20);
            var thought = level.Turns.InSimulate.Choose(room, GameState.Capture(room), seat, judge, 1, new Random(1), default);
            Assert.Equal(3, thought.Options.Count);
            Assert.Equal(-1, thought.Choice!.Intention!.ButtonId);
        }
    }

    [Fact]
    public void Pretend_games_leave_the_real_one_alone()
    {
        var room = BotGames.Start("crazy-eights", 3);
        var seat = room.Players.First(p => SeatOptions.Quick(room, p.Id) != null).Id;
        string Table() => string.Join("|", room.Grid.Select(c => string.Join(",", c.Cards.Select(x => $"{x.Id}{x.Name}{x.Visibility}")))) +
                          string.Join(",", room.Variables.SelectMany(v => room.Players.Select(p => room.VariableValues.Get(v.Id, p.Id) + room.VariableValues.Get(v.Id, 0))));
        var (before, messages, step) = (Table(), room.PendingMessages.Count, room.Log.Step);
        BotLevels.Medium.Turns.InSimulate.Choose(room, GameState.Capture(room), seat, Judge.Practise(room, room.Opening, null, TimeSpan.FromMinutes(1), new Random(1), default, games: 10), 1, new Random(1), default);
        Assert.Equal((before, messages, step), (Table(), room.PendingMessages.Count, room.Log.Step));
        Assert.False(room.Ended);
    }

    [Fact]
    public void The_same_seed_thinks_the_same()
    {
        var room = BotGames.Start("hearts", 4);
        var seat = room.Players.First(p => SeatOptions.Quick(room, p.Id) != null).Id;
        var judge = Judge.Practise(room, null, new[] { "0 - me.Score" }, TimeSpan.Zero, new Random(1), default);
        var thoughts = Enumerable.Range(0, 2).Select(_ => BotLevels.Medium.Turns.InSimulate.Choose(room, GameState.Capture(room), seat, judge, 1, new Random(9), default))
            .Select(t => string.Join(",", t.Options.Select(o => $"{o.Option.Intention?.CardId}:{o.Worth}:{o.Games}"))).ToList();
        Assert.Equal(thoughts[0], thoughts[1]);
    }

    [Fact]
    public void Thinking_bots_beat_random_ones()
    {
        // Crazy Eights, four seats: by chance a seat wins one game in four. The full numbers are in the lab's results.
        double won = 0;
        var sync = new object();
        const int games = 12;
        Parallel.For(0, games, new ParallelOptions { MaxDegreeOfParallelism = 4 }, g =>
        {
            var room = BotGames.Start(BotGames.AnyDraw, 100 + g);
            var judge = Judge.Practise(room, null, new[] { "0 - cards(me.Hand)" }, TimeSpan.Zero, new Random(1), default);
            var (thinker, last, random) = (room.Players[g % room.Players.Count].Id, -1, new Random(g));
            for (var move = 0; move < 3000 && !room.Ended; move++)
                for (var k = 1; k <= room.Players.Count; k++)
                {
                    var seat = room.Players[(last + k) % room.Players.Count].Id;
                    var choice = SeatOptions.Quick(room, seat);
                    if (choice == null) continue;
                    if (seat == thinker)
                        choice = Thinker.Think(room, GameState.Capture(room), seat, judge, new ThinkingBudget(TimeSpan.FromMinutes(1), 30), random, default).Choice?.Intention;
                    Assert.Null(BotService.Perform(room, seat, choice!));
                    last = room.Players.FindIndex(p => p.Id == seat);
                    break;
                }

            lock (sync) won += room.Won.WorthTo(thinker) ?? 0;
        });
        Assert.True(won >= games / 2.0, $"The thinking bot won {won} of {games} games.");
    }

    [Fact]
    public void A_seat_knows_what_it_was_shown_until_it_can_no_longer_follow_it()
    {
        var room = Started(Game());
        // Cells: 0 a pile everyone sees, 1 seat 1's hand, 2 seat 2's hand, 3 a face-down deck
        void Sees(int cell, params int[] players) => (room.Grid[cell].Visibility, room.Grid[cell].VisibleTo) = (GridItemVisibility.Specific, players.ToList());
        room.Grid[0].Layout = Engine.Cells.CellLayoutEnum.Fan; // (a stack shows only its top card)
        Sees(1, -1);
        Sees(2, -2);
        Sees(3);
        room.Memory = new SeatMemory(room);
        void Move(int from, int to, int count = 1)
        {
            for (var i = 0; i < count; i++)
            {
                var card = room.Grid[from].Cards[0];
                room.Grid[from].Cards.RemoveAt(0);
                room.Grid[to].Cards.Insert(0, card);
            }

            room.Memory!.Follow(room);
        }

        bool Knows(int seat, int card) => room.Memory!.Knows(seat, card);

        // Taken from the open pile into seat 2's hand: seat 1 saw which card it was
        var taken = room.Grid[0].Cards[0].Id;
        Move(0, 2);
        Assert.True(Knows(-1, taken) && Knows(-2, taken));

        // Three cards seen on the pile are turned over into the deck: still known; one drawn from there by seat 2:
        // seat 1 can't tell which it was, and knows none of them any more
        var turned = room.Grid[0].Cards.Select(c => c.Id).ToList();
        Move(0, 3, 3);
        Assert.All(turned, id => Assert.True(Knows(-1, id)));
        var drawn = room.Grid[3].Cards[0].Id;
        Move(3, 2);
        Assert.All(turned, id => Assert.False(Knows(-1, id)));
        Assert.True(Knows(-2, drawn));
        Assert.True(Knows(-1, taken));

        // Seat 2 puts one of its two cards back face down: seat 1 no longer knows where the first one is
        Move(2, 3);
        Assert.False(Knows(-1, taken));
        Assert.True(Knows(-2, taken) && Knows(-2, drawn));
    }
}

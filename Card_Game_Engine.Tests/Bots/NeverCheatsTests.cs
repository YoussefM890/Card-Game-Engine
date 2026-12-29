using System.Text.Json;
using Card_Game_Engine.Engine.Bots;
using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Services;

namespace Card_Game_Engine.Tests.Bots;

/// <summary>
/// v0.58: a bot that thinks ahead never uses what its seat can't see. The same table is given to it twice, the second
/// time with every card it can't know somewhere else (other hands, another order of the deck): it must think exactly
/// the same, option by option and number by number.
/// </summary>
public class NeverCheatsTests
{
    [Theory]
    [InlineData("crazy-eights")]
    [InlineData("hearts")]
    [InlineData("spades")]
    [InlineData("go-fish")]
    [InlineData("chkobba")]
    [InlineData("mau-stack")]
    [InlineData("old-maid")]
    [InlineData("rummy-51")]
    [InlineData("blackjack")]
    public void It_thinks_the_same_whatever_the_cards_it_cannot_see_are(string id) =>
        // (every number counts 0: only endings do)
        Compare(id, "0", 4, (room, table, seat, judge) => Thinker.Think(room, table, seat, judge, new ThinkingBudget(TimeSpan.FromMinutes(5), 40), new Random(7), default));

    /// <summary>The same where all play at once and a bot takes what stands best right after it.</summary>
    [Fact]
    public void What_stands_best_is_judged_without_the_cards_it_cannot_see() =>
        Compare("in-sync", "game.Level * 10 + game.Lives", 1, (room, table, seat, judge) =>
        {
            var thought = Greedy.Choose(room, table, seat, judge, new ThinkingBudget(TimeSpan.FromMinutes(5), 40), new Random(7), default);
            _waits.Add(thought.Wait);
            return thought;
        });

    /// <summary>
    /// v0.59: another player chose one of their hidden cards. Kept in a variable this seat may not read, it guesses any of those
    /// offered; one everybody may read says which card it is, as if it was said aloud.
    /// </summary>
    [Theory]
    [InlineData("[]", 2)]
    [InlineData("[0]", 1)]
    public void Which_card_another_player_chose_is_guessed_unless_it_may_read_it(string seenBy, int places)
    {
        var game = new TestGame(Effects.EffectTests.Small.ReplaceLineEndings("\n").Replace("\"name\": \"Attacker\"", $"\"visibility\": {{\"audiences\": {seenBy}}}, \"name\": \"Attacker\""));
        var room = game.Room;
        room.Started = true;
        room.RuleService.ProcessActions(new() { Effects.EffectTests.Do(ActionEnum.MoveCard, (ActionParameterEnum.FromPosition, "3"), (ActionParameterEnum.ToPosition, "1"), (ActionParameterEnum.CardCount, "2")) });
        room.Memory = new SeatMemory(room);
        room.RuleService.ProcessActions(new() { Effects.EffectTests.Do(ActionEnum.Ask, (ActionParameterEnum.Variable, "4"), (ActionParameterEnum.Cards, "1"), (ActionParameterEnum.Player, "Seat 2")) });
        var chosen = room.Grid[1].Cards[1].Id;
        Assert.Null(room.RuleService.Answer(-2, $"{chosen}"));
        Assert.False(room.IsAsking);
        var guessed = Enumerable.Range(0, 40).Select(seed =>
        {
            var now = GameState.Capture(room);
            var other = room.Pretend(new Random(seed));
            now.Restore(other);
            Guess.Deal(other, -1, now.Memory, new Random(seed));
            var card = Card_Game_Engine.Engine.Variables.CardLists.Read(other.VariableValues.Get(4, 0)).Single();
            Assert.Equal(1, card.From);
            return other.Grid[1].Cards.FindIndex(c => c.Id == card.CardId);
        }).ToHashSet();
        Assert.Equal(places, guessed.Count);
        Assert.Contains(1, guessed);
        Assert.DoesNotContain(-1, guessed);
    }

    private readonly List<double> _waits = new();

    private void Compare(string id, string goal, int every, Func<Room, GameState, int, Judge, Thought> think)
    {
        var compared = 0;
        var moved = 0;
        for (var game = 0; game < 3; game++)
        {
            var room = BotGames.Start(id, 20 + game);
            var judge = Judge.Practise(room, null, goal == null ? null : new[] { goal }, TimeSpan.Zero, new Random(1), default);
            for (var move = 0; move < 26 && !room.Ended; move++)
            {
                var seat = room.Players.Select(p => p.Id).FirstOrDefault(p => SeatOptions.Quick(room, p) != null);
                if (seat == 0) break;
                if ((game + move) % every == 0)
                {
                    var now = GameState.Capture(room);
                    var twin = Twin(room, now, seat, new Random(game * 100 + move), out var elsewhere);
                    var (real, other) = (think(room, now, seat, judge), think(room, twin, seat, judge));
                    Assert.Equal(real.Wait, other.Wait);
                    Assert.Equal(real.Options.Count, other.Options.Count);
                    Assert.Equal(real.Options.Select(o => (o.Worth, o.Games)), other.Options.Select(o => (o.Worth, o.Games)));
                    Assert.Equal(real.Options.ToList().FindIndex(o => o.Option == real.Choice), other.Options.ToList().FindIndex(o => o.Option == other.Choice));
                    if (real.Options.Count > 1) compared++;
                    moved += elsewhere;
                }

                Assert.Null(BotService.Perform(room, seat, SeatOptions.Quick(room, seat)!));
            }
        }

        Assert.True(compared > 0, "No thought was compared.");
        Assert.True(moved > 0, "No hidden card lay elsewhere.");
        if (_waits.Count > 0) Assert.Contains(_waits, w => w is > 0 and < 1); // (it did weigh what it can't know)
    }

    /// <summary>The same table for this seat, with the cards it can't know dealt again.</summary>
    private static GameState Twin(Room room, GameState now, int seat, Random random, out int elsewhere)
    {
        var other = room.Pretend(random);
        now.Restore(other);
        Guess.Deal(other, seat, now.Memory, random);
        other.Memory = room.Memory!.Copy();
        elsewhere = 0;
        // Checked apart from the engine's own guess: what the seat is shown is the same, and nothing was added or lost
        foreach (var (cell, i) in room.Grid.Select((c, i) => (c, i)))
        {
            Assert.Equal(cell.Cards.Count, other.Grid[i].Cards.Count);
            for (var place = 0; place < cell.Cards.Count; place++)
            {
                var (mine, theirs) = (cell.Cards[place], other.Grid[i].Cards[place]);
                if (place < room.ShownPlaces(cell, seat) && room.CanSee(mine, cell, seat)) Assert.Equal((mine.Id, mine.Name), (theirs.Id, theirs.Name));
                else if (mine.Id != theirs.Id) elsewhere++;
            }
        }

        Assert.Equal(room.Grid.SelectMany(c => c.Cards).Select(c => c.Id).Order(), other.Grid.SelectMany(c => c.Cards).Select(c => c.Id).Order());
        return GameState.Capture(other);
    }
}

/// <summary>Library games as rooms where every seat is a bot, for the tests of bots.</summary>
public static class BotGames
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Crazy Eights as it was before the Library's told its bots to draw only when no card fits (v0.60): Easy bots draw at
    /// random there, so how well a bot thinks shows in a few games. In the Library's own, luck decides more.
    /// </summary>
    public const string AnyDraw = "crazy-eights-any-draw";

    /// <summary>v0.61: three in a row on 9 squares (ThreeInARowGame): nothing hidden and no luck, and who plays well never loses it.</summary>
    public const string ThreeInARow = "three-in-a-row";

    /// <summary>The Library's game of that name, or a game these tests keep themselves.</summary>
    public static string FileOf(string id) =>
        id is AnyDraw ? Path.Combine(Here(), id + ".json") : Path.Combine(Simulation.LibraryGamesTests.Folder(), id + ".json");

    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    public static Room Start(string id, int seed)
    {
        var game = id == ThreeInARow ? ThreeInARowGame.Json : File.ReadAllText(FileOf(id));
        var room = new Room("bots") { Observer = new Nobody(), KeepsMemory = true, Random = new Random(seed) };
        Assert.Empty(room.LoadGame(JsonSerializer.Deserialize<global::CreateGame>(game, Json)!));
        room.AllowUndo = false;
        foreach (var player in room.Players) room.Bots.Add(new BotSeat(player.Id));
        room.RuleService.FireTriggerIfFound((int)TriggerEnum.GameStart);
        return room;
    }

    private sealed class Nobody : IGameObserver
    {
    }
}

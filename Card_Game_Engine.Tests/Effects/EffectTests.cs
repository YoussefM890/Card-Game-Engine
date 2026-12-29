using Card_Game_Engine.Engine.Effects;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Tests.Effects;

/// <summary>
/// v0.59: a step that changes a value may have an effect, and Show Animation shows one while nothing changes. Looks only:
/// the values change as without it, and nobody learns more about a hidden card than their table shows.
/// </summary>
public class EffectTests
{
    // Seat 1's hand (0, a fan only they see), Seat 2's hand (1), the table everyone sees (2, a row), a pile (3, face down)
    internal const string Small = """
        {
          "width": 4, "height": 1, "startingPosition": 3, "modules": ["variables", "teams"],
          "teams": [{"id": 1, "name": "Red"}, {"id": 2, "name": "Blue"}],
          "players": [{"id": -1, "role": "Seat 1", "teamId": 1}, {"id": -2, "role": "Seat 2", "teamId": 2}],
          "variables": [{"id": 1, "name": "Health", "scope": 3, "type": 0, "initialValue": "3", "visibility": {"audiences": [0]}},
                        {"id": 2, "name": "Score", "scope": 1, "type": 0, "visibility": {"audiences": [0]}},
                        {"id": 3, "name": "Secret", "scope": 1, "type": 0, "visibility": {"audiences": [2]}},
                        {"id": 4, "name": "Attacker", "scope": 0, "type": 5},
                        {"id": 5, "name": "Armor", "scope": 3, "type": 0, "initialValue": "0", "visibility": {"audiences": [0]}},
                        {"id": 6, "name": "Side_Health", "scope": 2, "type": 0, "visibility": {"audiences": [0]}}],
          "cardShows": [{"id": 1, "value": "this.Health", "look": "heart"}],
          "effects": {"fireball": {"name": "Fire ball", "looks": "projectile", "color": "#ff6a00", "sound": "whoosh", "text": "{amount}!", "speed": "slow"}},
          "grid": {
            "0": {"id": 0, "visibility": 4, "visibleTo": [-1], "layout": "fan"},
            "1": {"id": 1, "visibility": 4, "visibleTo": [-2], "layout": "fan"},
            "2": {"id": 2, "visibility": 2, "layout": "row"},
            "3": {"id": 3, "visibility": 3}
          },
          "startingDeck": [{"value": 5, "suit": 1}, {"value": 6, "suit": 4}, {"value": 7, "suit": 1}, {"value": 8, "suit": 4}],
          "rules": []
        }
        """;

    internal static Action Do(ActionEnum action, params (P Id, string Value)[] parameters)
    {
        var made = new Action { Id = (int)action };
        made.Parameters.AddRange(parameters.Select(p => new Parameter { Id = (int)p.Id, Value = p.Value }));
        return made;
    }

    private static Action Move(int from, int to, int count) => Do(ActionEnum.MoveCard, (P.FromPosition, $"{from}"), (P.ToPosition, $"{to}"), (P.CardCount, $"{count}"));

    /// <summary>A card on the table, one in seat 2's hand, one in seat 1's: a watched game with nothing pending.</summary>
    internal static Room Table(string file = Small)
    {
        var game = new TestGame(file);
        game.Room.Started = true;
        game.Room.AddUser(new User("watcher", true, "Watcher"));
        game.Room.Bots.Add(new BotSeat(-1));
        game.Room.Bots.Add(new BotSeat(-2));
        game.Room.RuleService.ProcessActions(new() { Move(3, 2, 1), Move(3, 1, 2), Move(3, 0, 1),
            Do(ActionEnum.SetVariable, (P.Variable, "4"), (P.Value, "2")) });
        Sent(game.Room);
        return game.Room;
    }

    internal static void Sent(Room room)
    {
        room.PendingMotions.Clear();
        room.Table.Sent();
    }

    private static List<CardMotion> Seen(Room room, int? seat) => room.GetTransferMotions(seat is { } s ? BotSeat.UserIdFor(s) : "watcher");

    internal static EffectView Effect(Room room, int? seat) => Assert.Single(Seen(room, seat), m => m.Effect != null).Effect!;

    private static Action Hurt(int cell, string amount, params (P, string)[] looks) => Do(ActionEnum.ChangeVariable,
        new (P, string)[] { (P.Variable, "1"), (P.AtPositions, $"{cell}"), (P.Value, amount) }.Concat(looks).ToArray());

    [Fact]
    public void A_step_that_changes_a_card_value_plays_its_effect_from_the_attacker_to_the_card()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Hurt(1, "-2", (P.Effect, "attack"), (P.EffectFrom, "game.Attacker"), (P.Color, "#4aa3ff"), (P.Speed, "fast")) });
        Assert.All(room.Grid[1].Cards, card => Assert.Equal("1", room.CardValues.Get(card, room.GetVariable(1)!)));
        var effect = Effect(room, -2);
        Assert.Equal(("attack", "hits", "#4aa3ff", "hit", .6), (effect.Kind, effect.Ends, effect.Color, effect.Sound, effect.Slower));
        Assert.Equal((2, 0), (effect.From!.Cell, effect.From.Place));
        Assert.Equal(new int?[] { 0, 1 }, effect.Targets.Select(t => t.Place));
        // the card itself shows its health, so no words are put over it
        Assert.All(effect.Targets, t => Assert.Null(t.Text));
        // the number changes at the contact, in the same step
        Assert.Equal(room.GetTransferSteps(BotSeat.UserIdFor(-2)).Single().Step, Seen(room, -2).Single().Step);
        var steps = room.GetTransferSteps(BotSeat.UserIdFor(-2));
        Assert.Equal(Math.Max(340 * .6 + steps.Single().Values, 760 * .6), MotionTiming.EstimateMs(Seen(room, -2), steps, null), 3);
    }

    [Fact]
    public void Nothing_is_played_without_an_effect_and_none_is_none()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Hurt(2, "-1"), Hurt(2, "-1", (P.Effect, "none")), Hurt(2, "-1", (P.Effect, "if(1 = 2, attack, none)")) });
        Assert.DoesNotContain(room.PendingMotions, m => m.Effect != null);
        Assert.Empty(room.PendingProblems);
    }

    [Fact]
    public void A_hidden_card_is_told_by_its_place_only_when_no_condition_chose_it()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Hurt(1, "-1", (P.Effect, "hit")) });
        Assert.Equal(new int?[] { 0, 1 }, Effect(room, null).Targets.Select(t => t.Place));
        Sent(room);
        room.RuleService.ProcessActions(new() { Hurt(1, "-1", (P.Effect, "hit"), (P.Which, "this.Rank > 0")) });
        // "only cards of a rank": which ones they are would tell what they are, so the others see it on the cell
        Assert.Equal(new int?[] { null }, Effect(room, null).Targets.Select(t => t.Place));
        Assert.Equal(new int?[] { null }, Effect(room, -1).Targets.Select(t => t.Place));
        Assert.Equal(new int?[] { 0, 1 }, Effect(room, -2).Targets.Select(t => t.Place));
        Assert.Equal(1, Effect(room, null).Targets[0].Cell);
    }

    [Fact]
    public void A_card_under_the_top_of_a_pile_is_shown_on_the_pile()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Move(1, 3, 2) });
        Sent(room);
        room.RuleService.ProcessActions(new() { Hurt(3, "-1", (P.Effect, "hit")) });
        // the top card, and the pile for the one under it
        Assert.Equal(new int?[] { 0, null }, Effect(room, null).Targets.Select(t => t.Place));
    }

    [Fact]
    public void A_score_shows_how_much_it_changed_to_those_who_may_read_it()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Do(ActionEnum.ChangeVariable, (P.Variable, "2"), (P.Players, "-1"), (P.Value, "-3"), (P.Effect, "hit")),
            Do(ActionEnum.ChangeVariable, (P.Variable, "3"), (P.Players, "-2"), (P.Value, "5"), (P.Effect, "heal")) });
        var (score, secret) = (Seen(room, null)[0].Effect!, Seen(room, null)[1].Effect!);
        Assert.Equal((-1, 2, "-3"), (score.Targets.Single().Player, score.Targets.Single().Variable, score.Targets.Single().Text));
        Assert.Null(secret.Targets.Single().Text);
        Assert.Equal("+5", Seen(room, -2)[1].Effect!.Targets.Single().Text);
    }

    [Fact]
    public void A_card_that_is_not_picked_for_a_value_shows_how_much_it_changed()
    {
        // v0.61: only the 5 of Hearts (on the table) has its Health drawn on it, not the two in seat 2's hand
        var room = Table(Small.Replace("\"look\": \"heart\"}", "\"look\": \"heart\", \"cards\": [\"5 of Hearts\"]}"));
        room.RuleService.ProcessActions(new() { Hurt(2, "-1", (P.Effect, "hit")), Hurt(1, "-1", (P.Effect, "hit")) });
        Assert.Equal(new[] { null, "-1", "-1" }, Seen(room, -2).Where(m => m.Effect != null).SelectMany(m => m.Effect!.Targets).Select(t => t.Text));
    }

    [Fact]
    public void A_card_value_nobody_draws_on_the_cards_shows_its_amount_to_those_who_see_the_card()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Do(ActionEnum.ChangeVariable, (P.Variable, "5"), (P.AtPositions, "1"), (P.Value, "2"), (P.Effect, "heal")) });
        Assert.All(Effect(room, -2).Targets, t => Assert.Equal("+2", t.Text));
        Assert.All(Effect(room, -1).Targets, t => Assert.Null(t.Text));
    }

    [Fact]
    public void A_hit_on_a_side_is_seen_at_each_of_its_players()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Do(ActionEnum.ChangeVariable, (P.Variable, "6"), (P.Teams, "1"), (P.Value, "-1"), (P.Effect, "hit")) });
        Assert.Equal(new int?[] { -1 }, Effect(room, null).Targets.Select(t => t.Player));
    }

    [Fact]
    public void An_own_effect_brings_its_look_and_the_step_may_change_a_part_of_it()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Hurt(2, "-2", (P.Effect, "Fire ball"), (P.EffectFrom, "me")) });
        // Nobody acted, so nobody throws it: it is struck where it lies
        Assert.Equal("hit", Effect(room, null).Kind);
        Sent(room);
        room.RuleService.ProcessActions(new() { Hurt(2, "-2", (P.Effect, "fireball"), (P.EffectFrom, "-2"), (P.Sound, "none"), (P.Ends, "if(2 > 1, blocked, hits)")) });
        var effect = Effect(room, null);
        Assert.Equal(("projectile", "blocked", "#ff6a00", "none", 1.6), (effect.Kind, effect.Ends, effect.Color, effect.Sound, effect.Slower));
        Assert.Equal((-2, "-2!"), (effect.From!.Player, effect.Targets.Single().Text));
        Assert.Empty(room.PendingProblems);
    }

    [Fact]
    public void Words_with_the_amount_are_only_for_those_who_may_read_the_value()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Do(ActionEnum.ChangeVariable, (P.Variable, "3"), (P.Players, "-1"), (P.Value, "3"), (P.Effect, "heal"), (P.EffectText, "Bid {amount}")) });
        Assert.Equal("Bid +3", Effect(room, -1).Targets.Single().Text);
        Assert.Null(Effect(room, -2).Targets.Single().Text);
        Assert.Null(Effect(room, null).Targets.Single().Text);
        // words that tell nothing are for everybody
        room = Table();
        room.RuleService.ProcessActions(new() { Do(ActionEnum.ChangeVariable, (P.Variable, "3"), (P.Players, "-1"), (P.Value, "3"), (P.Effect, "heal"), (P.EffectText, "Bid")) });
        Assert.Equal("Bid", Effect(room, -2).Targets.Single().Text);
    }

    [Fact]
    public void An_own_effect_may_take_its_sound_and_color_from_a_formula()
    {
        var room = Table();
        room.Effects!["fireball"].Sound = "if(2 > 1, whoosh, none)";
        room.Effects!["fireball"].Color = "if(2 > 1, \"#112233\", \"#ffffff\")";
        room.RuleService.ProcessActions(new() { Hurt(2, "-2", (P.Effect, "fireball"), (P.EffectFrom, "-2")) });
        var effect = Effect(room, null);
        Assert.Equal(("#112233", "whoosh"), (effect.Color, effect.Sound));
        Assert.Empty(room.PendingProblems);
    }

    [Fact]
    public void Words_may_hold_formulas_about_the_card_they_stand_over()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Hurt(1, "-1", (P.Effect, "hit"), (P.EffectText, "{this.Health} left ({amount})")) });
        Assert.All(Effect(room, -2).Targets, t => Assert.Equal("2 left (-1)", t.Text));
    }

    [Theory]
    [InlineData("P.Effect", "atack", "there is no effect")]
    [InlineData("P.Ends", "sometimes", "hits, blocked or stopped")]
    [InlineData("P.Color", "red", "not a color")]
    [InlineData("P.EffectFrom", "game.Nobody", "Nobody")]
    public void What_is_wrong_with_an_effect_is_told_and_the_step_does_what_it_does(string setting, string value, string told)
    {
        var room = Table();
        var id = Enum.Parse<P>(setting[2..]);
        var looks = id == P.Effect ? new[] { (id, value) } : new[] { (P.Effect, "attack"), (id, value) };
        room.RuleService.ProcessActions(new() { Hurt(2, "-2", looks) });
        Assert.Equal("1", room.CardValues.Get(room.Grid[2].Cards.Single(), room.GetVariable(1)!));
        Assert.Contains(told, Assert.Single(room.PendingProblems));
    }

    [Fact]
    public void Show_Animation_points_from_a_card_to_cards_cells_and_players()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Do(ActionEnum.ShowAnimation, (P.Animation, "arrow"), (P.EffectFrom, "game.Attacker"), (P.Targets, "0, Seat 2, cards(1)"), (P.Color, "#ffd166")),
            Do(ActionEnum.ShowAnimation, (P.Animation, "screen_shake")), Do(ActionEnum.ShowAnimation, (P.Animation, "pulse")) });
        var seen = Seen(room, -2);
        Assert.Equal(new[] { "arrow", "screen_shake" }, seen.Select(m => m.Effect!.Kind)); // (a pulse on nothing is nothing)
        Assert.Equal(new (int?, int?, int?)[] { (0, null, null), (null, null, -2) }, seen[0].Effect!.Targets.Take(2).Select(t => (t.Cell, t.Place, t.Player)));
        Assert.Empty(room.GetTransferSteps("watcher"));
        Assert.Equal(1250 + 460, MotionTiming.EstimateMs(seen, new(), null), 3);
    }

    /// <summary>The board waits until the words over a target were read: the server counts as long.</summary>
    [Fact]
    public void Words_over_a_target_make_a_quick_effect_last_longer()
    {
        var room = Table();
        double Ms(params (P, string)[] looks)
        {
            Sent(room);
            room.RuleService.ProcessActions(new() { Do(ActionEnum.ShowAnimation, new (P, string)[] { (P.Targets, "2") }.Concat(looks).ToArray()) });
            return MotionTiming.EstimateMs(Seen(room, null), new(), null);
        }

        Assert.Equal(560, Ms((P.Animation, "hit")), 3);
        Assert.Equal(110 + EffectCatalog.WordsMs, Ms((P.Animation, "hit"), (P.EffectText, "Ouch")), 3);
        Assert.Equal((110 + EffectCatalog.WordsMs) * 1.6, Ms((P.Animation, "hit"), (P.EffectText, "Ouch"), (P.Speed, "slow")), 3);
        Assert.Equal(1250, Ms((P.Animation, "arrow"), (P.EffectFrom, "game.Attacker"), (P.EffectText, "There")), 3); // it lasts longer anyway
    }

    /// <summary>A card in front steps aside once before something else happens on the table, and goes home after the last step.</summary>
    [Fact]
    public void Cards_in_front_step_aside_and_go_home_in_their_own_time()
    {
        var room = Table();
        var front = Do(ActionEnum.ShowAnimation, (P.Animation, "in_front"), (P.Targets, "2"));
        var pulse = Do(ActionEnum.ShowAnimation, (P.Animation, "pulse"), (P.Targets, "0"));
        double Ms(params Action[] steps)
        {
            Sent(room);
            room.RuleService.ProcessActions(steps.ToList());
            return MotionTiming.EstimateMs(Seen(room, null), new(), null);
        }

        Assert.Equal(1450 + EffectCatalog.HomeMs, Ms(front), 3);
        Assert.Equal(1450 + EffectCatalog.AsideMs + 2 * 900 + EffectCatalog.HomeMs, Ms(front, pulse, pulse), 3);
        var moved = Ms(front, Move(2, 3, 1)); // the step takes the card itself from there
        Sent(room);
        room.RuleService.ProcessActions(new() { Move(3, 2, 1) });
        Assert.Equal(moved - 1450, MotionTiming.EstimateMs(Seen(room, null), new(), null), 3);
    }

    /// <summary>A choice called Hit gives the effect hit, whatever its capitals; a name of the game's own goes first.</summary>
    [Theory]
    [InlineData("if(1 = 1, Hit, None)", "hit")]
    [InlineData("if(1 = 2, Hit, None)", null)]
    [InlineData("if(1 = 1, FireBall, Hit)", "projectile")]
    public void A_formula_gives_an_effect_whatever_its_capitals(string formula, string? kind)
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Do(ActionEnum.ShowAnimation, (P.Animation, formula), (P.EffectFrom, "game.Attacker"), (P.Targets, "2")) });
        Assert.Empty(room.PendingProblems);
        Assert.Equal(kind, room.PendingMotions.SingleOrDefault(m => m.Effect != null)?.Effect!.Kind);
    }

    [Fact]
    public void What_plays_at_the_same_time_touches_in_the_same_moment()
    {
        var room = Table();
        var attack = Hurt(2, "-1", (P.Effect, "attack"), (P.EffectFrom, "game.Attacker"));
        var hit = Hurt(1, "-1", (P.Effect, "hit"));
        room.RuleService.ProcessActions(new() { attack, hit });
        var motions = Seen(room, null);
        double Ms(params CardMotion[] m) => MotionTiming.EstimateMs(m.ToList(), new(), null);
        Assert.Equal(760 + 560, Ms(motions.ToArray()), 3);
        // as one step: the quick one waits for the other
        Assert.Equal(340 - 110 + 560, Ms(motions[0], motions[1] with { Step = motions[0].Step }), 3);
    }
}

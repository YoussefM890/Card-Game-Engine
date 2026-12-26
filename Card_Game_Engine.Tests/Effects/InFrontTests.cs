using Card_Game_Engine.Engine.Effects;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using static Card_Game_Engine.Tests.Effects.EffectTests;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Tests.Effects;

/// <summary>v0.59: a card shown in front of everyone: who sees its face, and where it came from when it goes on afterwards.</summary>
public class InFrontTests
{
    private static Action Front(string targets, params (P, string)[] settings) =>
        Do(ActionEnum.ShowAnimation, new (P, string)[] { (P.Animation, "in_front"), (P.Targets, targets) }.Concat(settings).ToArray());

    [Fact]
    public void Its_face_goes_to_those_who_see_it_and_those_the_rule_names_and_nobody_else()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Front("1", (P.VisibleTo, "-1")) });
        var hidden = room.Grid[1].Cards.Select(c => (int?)c.Id).ToList();
        Assert.Equal(hidden, Effect(room, -1).Targets.Select(t => t.Card?.Id));
        Assert.Equal(hidden, Effect(room, -2).Targets.Select(t => t.Card?.Id));
        Assert.All(Effect(room, null).Targets, t => Assert.Null(t.Card));
    }

    [Fact]
    public void What_lies_under_the_top_card_of_an_open_pile_stays_unseen_and_shows_what_it_is_now()
    {
        var room = Table();
        var pile = room.Grid[1];
        (pile.Layout, pile.Visibility) = (Card_Game_Engine.Engine.Cells.CellLayoutEnum.Pile, GridItemVisibility.Visible);
        foreach (var card in pile.Cards) card.Visibility = CardVisibilityEnum.Cell;
        Sent(room);
        room.VariableValues.Set(1, pile.Cards[1].Id, "1");
        room.RuleService.ProcessActions(new() { Front("cell(1).cards", (P.VisibleTo, "-1")) });
        Assert.Equal(new[] { true, false }, Effect(room, -2).Targets.Select(t => t.Card != null));
        Assert.Equal(new[] { true, false }, Effect(room, null).Targets.Select(t => t.Card != null));
        Assert.Equal(new double?[] { 3, 1 }, Effect(room, -1).Targets.Select(t => t.Card!.Shows!.Single().Number));
    }

    [Fact]
    public void Without_a_word_about_it_a_hidden_card_stays_a_back()
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Front("1") });
        Assert.All(Effect(room, -1).Targets, t => Assert.Null(t.Card));
        Assert.All(Effect(room, null).Targets, t => Assert.Null(t.Card));
        Assert.All(Effect(room, -2).Targets, t => Assert.NotNull(t.Card));
    }

    /// <summary>Words with a {formula} may say which card it is: only those who get its face read them.</summary>
    [Theory]
    [InlineData("{this.Health} left", null)]
    [InlineData("Look!", "Look!")]
    public void Words_that_may_tell_the_card_go_only_to_who_gets_its_face(string words, string? others)
    {
        var room = Table();
        room.RuleService.ProcessActions(new() { Front("cell(1).cards", (P.VisibleTo, "-1"), (P.EffectText, words)) });
        Assert.All(Effect(room, -1).Targets, t => Assert.NotNull(t.Text));
        Assert.All(Effect(room, null).Targets, t => Assert.Equal(others, t.Text));
    }

    [Fact]
    public void Who_saw_it_in_front_knows_it_the_others_do_not()
    {
        var room = Table();
        room.Memory = new Card_Game_Engine.Engine.Bots.SeatMemory(room);
        room.RuleService.ProcessActions(new() { Front("1", (P.VisibleTo, "-1")) });
        Assert.All(room.Grid[1].Cards, card => Assert.True(room.Memory!.Knows(-1, card.Id)));
        room = Table();
        room.Memory = new Card_Game_Engine.Engine.Bots.SeatMemory(room);
        room.RuleService.ProcessActions(new() { Front("1") });
        Assert.All(room.Grid[1].Cards, card => Assert.False(room.Memory!.Knows(-1, card.Id)));
    }

    [Theory]
    [InlineData(1)] // an open hand's cards
    [InlineData(3)] // the pile's top card
    public void A_card_that_leaves_later_in_the_same_rule_is_still_shown_from_where_it_lay(int cell)
    {
        var room = Table();
        if (cell == 3) room.RuleService.ProcessActions(new() { Do(ActionEnum.MoveCard, (P.FromPosition, "1"), (P.ToPosition, "3"), (P.CardCount, "2")) });
        Sent(room);
        var count = room.Grid[cell].Cards.Count;
        room.RuleService.ProcessActions(new() { Front($"{cell}"), Do(ActionEnum.MoveCard, (P.FromPosition, $"{cell}"), (P.ToPosition, "2"), (P.CardCount, $"{count}")) });
        Assert.Empty(room.Grid[cell].Cards);
        Assert.Equal((cell, 0), (Effect(room, null).Targets[0].Cell, Effect(room, null).Targets[0].Place));
    }
}

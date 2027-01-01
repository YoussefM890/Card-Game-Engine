using Card_Game_Engine.Engine.Effects;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>
/// v0.59: shows something on the table that no change shows: an arrow from the drummer to the card it helps, a card that
/// pulses, the table shaking. Only something to see: no rule and no bot notices it.
/// </summary>
public class ShowAnimationAction : IActionHandler
{
    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.ShowAnimation, Key = "showAnimation", Display = "Show Animation", OnlyTells = true,
        Feature = BuilderFeatures.Effects,
        Sentence = "Show {animation}[ from {attacker}][ on {targets}][ to {visibleTo}]",
        Description = "Shows something on the table while nothing changes: an arrow, a pulse, a shaking table, a card in front. " +
                      "For a step that changes a value, use its own effect instead (its Looks), so that the number changes at the contact.",
        Required = new() { new[] { (int)P.Animation } },
        NeedsWith = new()
        {
            new((int)P.Animation, (int)P.Targets) { Unless = new() { EffectCatalog.ScreenShake } },
            new((int)P.Animation, (int)P.EffectFrom) { With = EffectCatalog.All.Where(kind => kind.From).Select(kind => kind.Id).ToList() },
        },
        Parameters = new List<ParameterDefinition>
        {
            new()
            {
                Id = (int)P.Animation, Key = "animation", Display = "Animation", Picker = ParameterPickers.Animation,
                Description = "arrow, pulse, screen_shake, in_front, any effect of the library or one made for this game, or a formula giving one.",
            },
            new()
            {
                Id = (int)P.Targets, Key = "targets", Display = "On", Type = ParameterTypeEnum.Positions, TakesPlayers = true,
                Description = "The cards, cells or players it is shown on: game.Helped, moved, a cell, me. An arrow goes to each of them at once.",
            },
            new()
            {
                Id = (int)P.VisibleTo, Key = "visibleTo", Display = "Who sees its face (default: who sees it now)",
                Description = "Only for in_front: the players who get to see the card's face while it is there: ids, names, me, or a Player variable. The others see its back, and no words with a {formula} in them: they could say which card it is.",
                Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Players,
            },
        }.Concat(EffectSettings.Shared(look: false).Select(setting => setting.Id == (int)P.EffectText
            ? setting with { WhenLeftOut = "No words", Description = "Words read over each of them, like Blocked. {formula} parts are worked out." } : setting)).ToList(),
    };

    public void Execute(Action action, ActionContext context) => EffectSettings.Show(action, context, "Show Animation");
}

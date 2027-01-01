using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Models.Global.Enums.ParameterOptions.ActionOptions;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>
/// v0.63: "Visible to", who sees the cards of a step afterwards (Change Visibility, Move Cards): all players, no players, as the
/// cell says, or some players and teams. To a person and to the code form it is one field (<see cref="OneField"/>); the game
/// file keeps its three settings, the choice (4), the players (11) and the teams (17).
/// </summary>
public static class VisibleTo
{
    public static readonly OneField Field = new("visibleTo", "Visible to", "visible to", (int)P.Visibility, (int)P.VisibleTo, (int)P.VisibleToTeams);

    /// <summary>The choices, with the words of the Board page's "Who sees it", said the same way in every step that has them (Swap Cards has only these four).</summary>
    public static readonly OptionDefinition
        AllPlayers = new("2", "All Players", "Face up for everybody") { Key = "everyone", Said = "visible to all players" },
        NoPlayers = new("3", "No Players", "Face down for everybody") { Key = "nobody", Said = "visible to no players" },
        AsTheCellSays = new("1", "As the cell says", "Whoever sees the cards of that cell, as the Board page has it") { Said = "visible as the cell says" },
        AsBefore = new("0", "As before", "Whoever saw a card before still sees it, and nobody else") { Said = "visible as before" };

    public static readonly OptionDefinition
        WhoDidIt = new("4", "The player who did it", "Only the player who pressed the button or moved the card") { Key = "who_did_it", Said = "visible to the player who did it" },
        TheirTeam = new("5", "Their team", "The player who did it and everybody in their team") { Said = "visible to their team", Module = Modules.Teams };

    /// <param name="byDefault">What counts when nothing is chosen.</param>
    /// <param name="keeps">"As before" is a choice: the cards come from another cell.</param>
    public static IEnumerable<ParameterDefinition> Parameters(OptionDefinition byDefault, bool keeps)
    {
        yield return Choice(byDefault, new[] { AllPlayers, NoPlayers, AsTheCellSays }.Concat(keeps ? new[] { AsBefore } : Array.Empty<OptionDefinition>())
            .Concat(new[] { WhoDidIt, TheirTeam })) with { CannotBeUsedWith = new() { (int)P.VisibleTo, (int)P.VisibleToTeams } };
        yield return new()
        {
            Id = (int)P.VisibleTo, Key = "visibleToPlayers", Display = "Visible to: players", TakesTeams = true,
            Description = "Only these players see the cards: ids, names, me, or a formula that gives players, such as game.Player. " +
                          "Adds up with the teams; used in place of the choice above.",
            Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Players,
            CannotBeUsedWith = new() { (int)P.Visibility },
        };
        yield return new()
        {
            Id = (int)P.VisibleToTeams, Key = "visibleToTeams", Display = "Visible to: teams",
            Description = "Only the players of these teams see the cards. Adds up with the players.",
            Type = ParameterTypeEnum.MultiSelect, OptionSource = OptionSources.Teams,
            CannotBeUsedWith = new() { (int)P.Visibility }, Module = Modules.Teams,
        };
    }

    /// <summary>The one choice, for a step that has no list of players beside it.</summary>
    public static ParameterDefinition Choice(OptionDefinition byDefault, IEnumerable<OptionDefinition> options) => new()
    {
        Id = (int)P.Visibility, Key = "visibility", Code = "visible_to", Type = ParameterTypeEnum.Select, Default = byDefault.Value.ToString(),
        Display = $"Visible to (default is {byDefault.Display})",
        Description = "Who sees the cards afterwards.",
        Options = options.ToList(),
    };

    /// <summary>
    /// Who is meant now. Players and teams win over the choice; null: none are named. A team among the players (its name, or a
    /// formula that gives one) is that team.
    /// </summary>
    public static (VisibilityOptionEnum Choice, List<int>? Players, List<int>? Teams) Of(Action action, ActionContext context, OptionDefinition byDefault)
    {
        string? Read(P id) => RetrievalUtils.GetStringParameterValue(action.Parameters, id);
        var choice = RetrievalUtils.GetIntParameterValue(action.Parameters, P.Visibility) ?? int.Parse(byDefault.Value.ToString()!);
        var named = new List<int>();
        var players = VariableActionParams.PlayerIds(Read(P.VisibleTo), context.Room, context, named);
        var teams = VariableActionParams.TeamIds(Read(P.VisibleToTeams), context);
        return ((VisibilityOptionEnum)choice, players, named.Count == 0 ? teams : named.Concat(teams ?? new()).Distinct().ToList());
    }
}

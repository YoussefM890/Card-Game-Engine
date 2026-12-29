using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine;

/// <summary>
/// A feature module: a named group of triggers and actions (and later variables, teams...) that a game
/// switches on only if it uses it. The builder hides what a game has switched off.
/// </summary>
public record ModuleDefinition
{
    public required string Key { get; init; }
    public required string Display { get; init; }
    public string? Description { get; init; }

    /// <summary>Switched on in a new game.</summary>
    public bool DefaultEnabled { get; init; }

    /// <summary>Always on and not shown as a choice (the core engine).</summary>
    public bool AlwaysOn { get; init; }

    /// <summary>Extra instructions for the AI only (how to express this module in game JSON).</summary>
    public string? AiNotes { get; init; }
}

/// <summary>The modules the engine knows. Every trigger and action names one of these keys.</summary>
public static class EngineModules
{
    public static List<ModuleDefinition> All { get; } = new()
    {
        new()
        {
            Key = Modules.Core, Display = "Core",
            Description = "Cards, the grid, moving and shuffling, formulas and buttons.",
            DefaultEnabled = true, AlwaysOn = true,
        },
        new()
        {
            Key = Modules.Teams, Display = "Teams",
            Description = "Group players into teams that play as one side (e.g. 2 vs 2). Players not put in a " +
                          "team play on their own.",
            AiNotes = "Game JSON: a top-level \"teams\": [{\"id\": 1, \"name\": \"Team A\"}] list (positive " +
                      "ids) and a \"teamId\" on each player in a team. Leave teamId out for players on their own.",
        },
        new()
        {
            Key = Modules.Variables, Display = "Variables", DefaultEnabled = true,
            Description = "Values the rules can change and react to: rounds, phases, whose turn it is, bids, " +
                          "flags. Each one belongs to the game, to each player or to each team.",
            AiNotes = "Game JSON: a top-level \"variables\" list. Each: {\"id\": 1 (positive, unique), " +
                      "\"name\": \"Round\", \"type\": 0 Number | 1 Boolean | 2 Enum (ordered choices) | " +
                      "3 Player | 4 PlayerList | 5 Cards | 6 Cell (5 and 6: scope 0, no initialValue; what a player " +
                      "action's pick fills, see player actions), \"scope\": 0 Game | 1 Player | 2 Team, \"initialValue\": " +
                      "\"1\" (text; Enum: a choice name, Player/PlayerList: player ids comma-separated; or a formula worked out once " +
                      "at Game Start, \"random(1, 6)\"), " +
                      "\"options\": [{\"id\": 1, \"name\": \"Bidding\"}] (Enum only, in order), " +
                      "\"visibility\": {\"audiences\": [0 All | 1 Owner | 2 OwnersTeam | 3 SpecificPlayers | " +
                      "4 SpecificTeams] (empty = hidden), \"playerIds\": [], \"teamIds\": []}}. Values reset " +
                      "to initialValue at Game Start. Rule values may use choice names and player roles. " +
                      "Scores are variables: a Number variable per player named \"Score\". Formulas: " +
                      "game.Variable, Alice.Score, me.Score, game.Current.Score (owner = player, team or Player " +
                      "variable), + - * /, = <> < > <= >=, and/or/not, max/min/sum/avg/count(game.players.Score), " +
                      "cards(position). Manual triggers may have \"availableWhen\": a formula such as " +
                      "\"game.Current = me\" (me = the pressing player); unavailable buttons are greyed out.",
        },
        new()
        {
            Key = Modules.Permissions, Display = "Move Permissions",
            Description = "Decide who may move cards by hand, from and to which cells, and when (e.g. only on " +
                          "your turn). Destinations a player can't use are greyed out. Rules are never limited.",
            AiNotes = "Game JSON: a top-level \"permissions\": {\"denyByDefault\": false, \"entries\": [{" +
                      "\"effect\": 0 Allow | 1 Deny, \"playerIds\": [] and \"teamIds\": [] (both empty = " +
                      "every player), \"cells\": [] (empty = every cell), \"direction\": 0 TakeFrom | 1 DropOnto | " +
                      "2 Both, \"when\": \"game.Current <> me\" (optional formula, me = the player moving), " +
                      "\"visibilities\": [1] (Allow entries that cover dropping: the visibility choices offered " +
                      "when putting a card there, 0 Keep | 1 Cell | 2 Visible | 3 Hidden | 4 Only the mover | " +
                      "5 Mover's team; empty = any), \"description\": \"...\"}]}. Only moves made by hand are " +
                      "checked; actions of rules and buttons always run. Every move is allowed (or, with " +
                      "denyByDefault, denied) unless an entry matches; when several entries match, the LOWEST " +
                      "one in the list wins. A hand move takes the top card of one cell and puts it on another. " +
                      "Turns: a player whose moves are all denied is waiting; e.g. deny taking from a player's " +
                      "hand when game.Current <> me. Spectators can't move cards when this feature is on.",
        },
    };

    public static bool Exists(string key) => All.Any(m => m.Key == key);

    /// <summary>
    /// The modules a game really has on: always-on modules, the ones it asked for, and any module whose
    /// triggers or actions its rules use (so a game never loses a feature it depends on).
    /// </summary>
    public static HashSet<string> Resolve(IEnumerable<string>? requested, IEnumerable<Rule> rules,
        IEnumerable<string>? usedByGame = null)
    {
        var enabled = All.Where(m => m.AlwaysOn).Select(m => m.Key).ToHashSet();
        foreach (var key in (requested ?? Enumerable.Empty<string>()).Concat(usedByGame ?? Enumerable.Empty<string>()))
        {
            if (Exists(key)) enabled.Add(key);
        }

        enabled.UnionWith(UsedBy(rules));
        return enabled;
    }

    /// <summary>Modules a game's setup uses outside its rules (e.g. players placed in teams).</summary>
    public static IEnumerable<string> UsedBySetup(CreateGame game)
    {
        var teamIds = (game.Teams ?? new()).Where(t => t.Id > 0).Select(t => t.Id).ToHashSet();
        if (game.Players.Any(p => p.TeamId is { } id && teamIds.Contains(id)))
            yield return Modules.Teams;
        if (game.Variables?.Count > 0)
            yield return Modules.Variables;
        if (game.Permissions is { IsEmpty: false })
            yield return Modules.Permissions;
        if (game.Variables?.Any(v => v.Scope == Variables.VariableScopeEnum.Team ||
                                     v.Visibility.Audiences.Any(a =>
                                         a is AudienceEnum.OwnersTeam or AudienceEnum.SpecificTeams)) == true)
            yield return Modules.Teams;
    }

    /// <summary>The modules of every trigger and action used in the rules, nested rules included.</summary>
    public static HashSet<string> UsedBy(IEnumerable<Rule> rules)
    {
        var used = new HashSet<string>();
        foreach (var rule in rules)
        {
            foreach (var trigger in rule.Triggers ?? new())
            {
                var module = EngineRegistry.GetTrigger(trigger.Id)?.Definition.Module;
                if (module != null) used.Add(module);
            }

            foreach (var action in rule.Steps)
            {
                var module = EngineRegistry.GetAction(action.Id)?.Definition.Module;
                if (module != null) used.Add(module);
            }

            used.UnionWith(UsedBy(rule.InnerRules.ToList()));
        }

        return used;
    }
}

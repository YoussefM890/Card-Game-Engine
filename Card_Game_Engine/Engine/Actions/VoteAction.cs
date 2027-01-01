using Card_Game_Engine.Engine.Running;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card_Game_Engine.Utils.Global;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Actions;

/// <summary>
/// v0.60: everybody votes, and a variable holds what came out: passed, declined or a tie, or the choice or player with the most
/// votes. As with an Ask the rules wait here and carry on with the next step (see <see cref="Vote"/>).
/// </summary>
public class VoteAction : IActionHandler
{
    public const string All = "all", Most = "most";
    public const string CountsNot = "nothing", CountsNo = "no", CountsYes = "yes";
    public const string NobodySees = "no", SeenAfter = "after", SeenLive = "live";
    public const string OnYesNo = "yesno", OnChoices = "choices", OnPlayer = "player";
    public const string TieDeclined = "declined", TiePassed = "passed", TieOwn = "tie";

    public ActionDefinition Definition { get; } = new()
    {
        Id = (int)ActionEnum.CallVote, Key = "vote", Display = "Call a Vote",
        Feature = BuilderFeatures.Questions,
        Sentence = "Vote “{question}”[ by {players}][ by {teams}][ by {player}], the result goes into {variable}",
        Required = new() { new[] { (int)P.Variable }, new[] { (int)P.Question } },
        Description = "Everybody answers yes or no, picks one of your own choices, or a player. The rules wait, then carry on with the next step, which reads the result from the variable. " +
                      "It is over as soon as no more vote can change it.",
        Module = Modules.Variables,
        Parameters = new List<ParameterDefinition>
        {
            new()
            {
                Id = (int)P.Question, Key = "question", Holds = ParameterHoldsEnum.Message, Display = "Question",
                Description = "What players read, e.g. \"Start a new round?\". {formulas} in braces are filled in.",
            },
            new()
            {
                Id = (int)P.Variable, Key = "variable", Code = "result", Display = "The result goes into", Type = ParameterTypeEnum.Select,
                OptionSource = OptionSources.Variables,
                VariableTypes = new() { Variables.VariableTypeEnum.Boolean, Variables.VariableTypeEnum.Enum, Variables.VariableTypeEnum.Player },
                VariableScopes = new() { Variables.VariableScopeEnum.Game },
                Description = "Yes or no: a Yes/No variable of the game (yes: it passed), or a Choice one with Passed, Declined and Tie. " +
                              "Own choices: a Choice variable with them and Tie. A player: a Player variable (nobody after a tie).",
            },
            new()
            {
                Id = (int)P.VoteOn, Key = "on", NamedOnly = true, Display = "They vote on", Type = ParameterTypeEnum.Select,
                Description = "Not set: what the variable can hold: a player for a Player variable, its own choices for a Choice one without Passed and Declined, else yes or no.",
                Options = new()
                {
                    new(OnYesNo, "yes or no", "It passes or it doesn't.") { Key = "yes_no" },
                    new(OnChoices, "own choices", "The choices of the variable (Attack, Hide, Trade), all but Tie. The one with the most votes wins, and the variable holds it.") { Key = OnChoices },
                    new(OnPlayer, "a player", "Who is the thief? The one with the most votes wins, and the variable holds that player.") { Key = OnPlayer },
                },
            },
            new()
            {
                Id = (int)P.LeaveOut, Key = "leaveOut", NamedOnly = true, Display = "Nobody can vote for", Type = ParameterTypeEnum.VariableValue,
                DependsOn = (int)P.Variable, SeveralValues = true,
                Description = "Own choices: those left out (Open), with commas between. A player: players left out; me is the one who votes (nobody votes for themselves), " +
                              "game.players.where(p => p.Out) those who are out. Empty: every choice but Tie, or every player.",
            },
        }.Concat(ShowMessageAction.ToWhom("Asked:")).Concat(new ParameterDefinition[]
        {
            new()
            {
                Id = (int)P.Passes, Key = "passes", Display = "It passes with", Type = ParameterTypeEnum.Select, Default = Most,
                Description = "Own choices or a player: it is won with the most votes, or only with every vote.",
                Options = new()
                {
                    new(Most, "more yes than no", "As many yes as no is a tie (see that setting). Own choices or a player: the most votes win, as many for another one is a tie."),
                    new(All, "every vote", "One no is enough to decline it. Own choices or a player: everybody has to vote for the same one."),
                },
            },
            new()
            {
                Id = (int)P.Tie, Key = "tie", Display = "As many yes as no", Type = ParameterTypeEnum.Select,
                Description = "Only for yes or no: a tie, when it passes with more yes than no. Not set: a result of its own if the variable has the choice Tie, else declined.",
                Options = new()
                {
                    new(TieDeclined, "is declined") { Key = TieDeclined },
                    new(TiePassed, "is passed") { Key = TiePassed },
                    new(TieOwn, "is a result of its own: Tie", "A Choice variable with Passed, Declined and Tie holds it, and a tie can have its own steps.") { Key = TieOwn },
                },
            },
            new()
            {
                Id = (int)P.ShowVotes, Key = "showVotes", Display = "Who sees the votes", Type = ParameterTypeEnum.Select, Default = NobodySees,
                Description = "Whether players read who voted what.",
                Options = new()
                {
                    new(NobodySees, "nobody", "Players read only how many said yes and no.") { Key = NobodySees },
                    new(SeenAfter, "everybody, once it is over") { Key = SeenAfter },
                    new(SeenLive, "everybody, at once", "Each vote as it is given: who votes later knows what the others said.") { Key = SeenLive },
                },
            },
            new()
            {
                Id = (int)P.CallerSaysYes, Key = "callerSaysYes", Display = "Who called it", Type = ParameterTypeEnum.Select, Default = "yes",
                Description = "Only for yes or no: with own choices or a player everybody votes.",
                Options = new()
                {
                    new("yes", "counts as a yes", "The player who pressed the button for it isn't asked. (A card moved or a time that ended calls no vote: then everybody is asked.)") { Key = "yes" },
                    new("no", "votes like the others") { Key = "no" },
                },
            },
            new()
            {
                Id = (int)P.NoAnswer, Key = "noAnswer", Display = "Who doesn't answer", Type = ParameterTypeEnum.Select, Default = CountsNot,
                Description = "A seat nobody plays (its player left), or who hasn't voted when the time limit ends. With own choices or a player it never counts.",
                Options = new()
                {
                    new(CountsNot, "doesn't count"),
                    new(CountsNo, "counts as a no"),
                    new(CountsYes, "counts as a yes"),
                },
            },
            TimerActionParams.Limit with { Description = "A timer: when it ends, the votes given so far decide. One that already runs goes on; else the vote starts it. Empty: the game waits for every vote." },
            new()
            {
                Id = (int)P.SayResult, Key = "sayResult", Display = "The result", Type = ParameterTypeEnum.Select, Default = "yes",
                Options = new()
                {
                    new("yes", "is told to everyone", "A message: \"New round? Passed (3 yes, 1 no)\".") { Key = "yes" },
                    new("no", "is told by my own rules") { Key = "no" },
                },
            },
        }).ToList(),
    };

    public void Execute(Action action, ActionContext context)
    {
        var room = context.Room;
        var result = VariableActionParams.GetVariable(action, room, "Call a Vote");
        string? Of(P setting) => RetrievalUtils.GetStringParameterValue(action.Parameters, setting)?.Trim().ToLowerInvariant();
        var on = OnOf(Of(P.VoteOn)) ?? Vote.OnOf(result);
        if (Vote.Problem(result, on) is { } problem) throw new ArgumentException($"Call a Vote: {problem}");
        var yesOrNo = on == VoteOnEnum.YesOrNo;

        var formulas = VariableActionParams.Formulas(context);
        var voters = ShowMessageAction.Recipients(action, room, context, formulas) ?? room.Players.Select(p => p.Id).ToList();
        int? caller = yesOrNo && Of(P.CallerSaysYes) != "no" && room.RuleService.Current?.Pressed == true && formulas.Me is { } me && voters.Contains(me) ? me : null;
        voters = room.Players.Select(p => p.Id).Where(voters.Contains).ToList();
        var asked = voters.Where(p => p != caller).ToList();
        var choices = yesOrNo ? new() : Choices(action, room, result, on, asked, formulas);
        // (who has nobody to vote for, all others being left out, isn't asked)
        var here = asked.Where(p => !room.NobodyPlays(p) && (yesOrNo || choices[p].Count > 0)).ToList();
        room.RuleService.Ask(new Question
        {
            VariableId = Vote.YesOrNo.Id,
            Text = ShowMessageAction.Fill(RetrievalUtils.GetStringParameterValue(action.Parameters, P.Question) ?? "", formulas, "Call a Vote"),
            Waiting = here,
            // (what an Easy bot says: whoever plays with bots gets on with the game. Among choices or players nothing is proposed)
            Defaults = here.ToDictionary(p => p, _ => yesOrNo ? "true" : ""),
            TimerId = TimerActionParams.LimitOf(action, room, "Call a Vote"),
            Vote = new Vote
            {
                ResultId = result.Id, On = on, Choices = choices, All = Of(P.Passes) == All, Caller = caller, Voters = voters, Missing = asked.Except(here).ToList(),
                NoAnswer = Of(P.NoAnswer) switch { CountsNo => NoAnswerEnum.No, CountsYes => NoAnswerEnum.Yes, _ => NoAnswerEnum.Nothing },
                Tie = Of(P.Tie) switch
                {
                    TieDeclined => VoteResultEnum.Declined,
                    TiePassed => VoteResultEnum.Passed,
                    TieOwn when Vote.HoldsTie(result) => VoteResultEnum.Tie,
                    TieOwn => VoteResultEnum.Declined, // (the checker says that this variable can't hold it)
                    _ => null,
                },
                Seen = Of(P.ShowVotes) switch { SeenAfter => VotesSeenEnum.AtTheEnd, SeenLive => VotesSeenEnum.AtOnce, _ => VotesSeenEnum.Never },
                SayResult = Of(P.SayResult) != "no",
            },
        });
    }

    /// <summary>What a step says the vote is on (null: it doesn't, and the variable does).</summary>
    public static VoteOnEnum? OnOf(string? said) => said?.Trim().ToLowerInvariant() switch
    {
        OnYesNo => VoteOnEnum.YesOrNo,
        OnChoices => VoteOnEnum.Choices,
        OnPlayer => VoteOnEnum.Player,
        _ => null,
    };

    /// <summary>
    /// What each player may vote for, in the game's order. What is left out is worked out for each of them: "me" is the one who
    /// votes.
    /// </summary>
    private static Dictionary<int, List<string>> Choices(Action action, Room room, Variables.VariableDefinition result, VoteOnEnum on, List<int> voters,
        Expressions.ExpressionContext formulas)
    {
        var all = (on == VoteOnEnum.Player ? room.Players.Select(p => p.Id) : Vote.ToVoteOn(result).Select(o => o.Id)).Select(id => id.ToString()).ToList();
        var parts = Picks.PickCells.Parts(RetrievalUtils.GetStringParameterValue(action.Parameters, P.LeaveOut) ?? "");
        IEnumerable<string> Named(string part, Expressions.ExpressionContext theirs)
        {
            if (on == VoteOnEnum.Player) return int.TryParse(part, out _) ? new[] { part } : Tables.RefLists.PlayersOf(part, theirs).Select(id => id.ToString());
            if (Variables.VariableLookup.Of(result).IdOf(part) is { } known) return new[] { known }; // (a name first: a choice may be called 10)
            if (!Expressions.Expression.LooksLikeFormula(part)) return new[] { Variables.VariableValues.Parse(result, part, room.Players) };
            return Expressions.Expression.EvaluateMany(part, theirs).Select(value => value.ForVariable(result)).Where(text => text.Trim().Length > 0)
                .Select(text => Variables.VariableValues.Parse(result, text, room.Players));
        }

        return voters.ToDictionary(voter => voter, voter =>
        {
            if (parts.Count == 0) return all;
            var theirs = new Expressions.ExpressionContext(room, formulas.State, voter, picks: formulas.Picks).Drawing();
            var left = parts.SelectMany(part => Named(part, theirs)).ToHashSet();
            return all.Where(value => !left.Contains(value)).ToList();
        });
    }
}

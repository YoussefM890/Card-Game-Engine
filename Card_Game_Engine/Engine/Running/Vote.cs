using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Running;

public enum VoteResultEnum
{
    Passed,
    Declined,
    Tie,
}

/// <summary>What a vote is on: what everybody answers with.</summary>
public enum VoteOnEnum
{
    /// <summary>Yes or no: it passes or it doesn't.</summary>
    YesOrNo,

    /// <summary>The choices of the variable the result goes into: the one with the most votes wins.</summary>
    Choices,

    /// <summary>The players of the game: the one with the most votes wins.</summary>
    Player,
}

/// <summary>Whether players read who voted what.</summary>
public enum VotesSeenEnum
{
    /// <summary>Nobody does: only how many said yes and no.</summary>
    Never,

    /// <summary>Everybody, once the vote is over.</summary>
    AtTheEnd,

    /// <summary>Everybody, each vote as it is given.</summary>
    AtOnce,
}

/// <summary>What a player who left, or doesn't answer in time, counts as.</summary>
public enum NoAnswerEnum
{
    Nothing,
    No,
    Yes,
}

/// <summary>
/// v0.60: a question everybody answers (Call a Vote) with yes or no, one of the variable's own choices or a player, and how
/// the answers are counted. A thin layer over an Ask's <see cref="Question"/>, which waits, is limited by a timer, is undone
/// and shown as any other. The votes need no variable: they are kept here until the last one, then the result goes into the
/// variable the step names. What won is kept as the variable holds it (a choice's id), so a renamed choice breaks nothing.
/// </summary>
public sealed class Vote
{
    /// <summary>What each voter of a yes or no is asked for.</summary>
    public static readonly VariableDefinition YesOrNo = new() { Id = int.MinValue, Name = "Vote", Type = VariableTypeEnum.Boolean };

    public VoteOnEnum On { get; init; }

    /// <summary>What each player may choose, as the variable holds it, in its order (a yes or no: empty). Never changed.</summary>
    public IReadOnlyDictionary<int, List<string>> Choices { get; init; } = new Dictionary<int, List<string>>();

    /// <summary>The variable the result goes into.</summary>
    public required int ResultId { get; init; }

    /// <summary>It takes every vote (else: more yes than no, or the most votes).</summary>
    public bool All { get; init; }

    public NoAnswerEnum NoAnswer { get; init; }

    /// <summary>
    /// What as many yes as no is: declined, passed, or a result of its own (then a Choice variable with Tie holds it). Null: the
    /// step doesn't say, and the variable does: a tie where it has that choice, else declined.
    /// </summary>
    public VoteResultEnum? Tie { get; init; }

    /// <summary>Who reads who voted what.</summary>
    public VotesSeenEnum Seen { get; init; }

    /// <summary>Everybody reads the result.</summary>
    public bool SayResult { get; init; } = true;

    /// <summary>The player who called it and counts as a yes (null: nobody).</summary>
    public int? Caller { get; init; }

    /// <summary>Everybody whose vote this is, in seat order, who called it too.</summary>
    public List<int> Voters { get; init; } = new();

    /// <summary>Who should vote but gives no answer: they left, or their time was over.</summary>
    public List<int> Missing { get; init; } = new();

    /// <summary>The votes given so far, by player: "true" or "false", or what they chose as the variable holds it.</summary>
    public Dictionary<int, string> Given { get; init; } = new();

    public Vote Copy() => new()
    {
        ResultId = ResultId, On = On, Choices = Choices, All = All, NoAnswer = NoAnswer, Tie = Tie, Seen = Seen, SayResult = SayResult, Caller = Caller, Voters = Voters, Missing = new List<int>(Missing),
        Given = new Dictionary<int, string>(Given),
    };

    /// <summary>
    /// What a player is asked for: a yes or no, or a list of what they may choose. Null: the game has the variable no more.
    /// </summary>
    public VariableDefinition? Asks(Room room, int player)
    {
        if (On == VoteOnEnum.YesOrNo) return YesOrNo;
        var theirs = Choices.GetValueOrDefault(player) ?? new();
        List<VariableOption>? options = On == VoteOnEnum.Player
            ? room.Players.Where(p => theirs.Contains(p.Id.ToString())).Select(p => new VariableOption { Id = p.Id, Name = p.Role }).ToList()
            : room.GetVariable(ResultId)?.Options.Where(o => theirs.Contains(o.Id.ToString())).ToList();
        return options == null ? null : new VariableDefinition { Id = int.MinValue, Name = "Vote", Type = VariableTypeEnum.Enum, Options = options };
    }

    public int Yes => Given.Count(v => v.Value == "true") + (Caller == null ? 0 : 1) + (NoAnswer == NoAnswerEnum.Yes ? Missing.Count : 0);
    public int No => Given.Count(v => v.Value == "false") + (NoAnswer == NoAnswerEnum.No ? Missing.Count : 0);

    /// <summary>How many votes each choice or player got, the most first (a yes or no: none).</summary>
    public List<(string Value, int Votes)> Counts => On == VoteOnEnum.YesOrNo ? new()
        : Given.GroupBy(v => v.Value).Select(g => (Value: g.Key, Votes: g.Count())).OrderByDescending(c => c.Votes)
            .ThenBy(c => Choices.Values.Select(theirs => theirs.IndexOf(c.Value)).FirstOrDefault(place => place >= 0)).ToList();

    /// <summary>
    /// The choice or player that won. Null: nobody did: as many votes for another one, no vote at all, or not every vote where
    /// it takes them all.
    /// </summary>
    public string? Winner => Counts is { Count: > 0 } counts && (counts.Count == 1 || !All && counts[0].Votes > counts[1].Votes) ? counts[0].Value : null;

    public VoteResultEnum Result => ResultOf(Yes, No);

    private VoteResultEnum ResultOf(int yes, int no) =>
        All ? (no == 0 && yes > 0 ? VoteResultEnum.Passed : VoteResultEnum.Declined)
        : yes > no ? VoteResultEnum.Passed
        : yes == no && yes > 0 ? Tie ?? VoteResultEnum.Tie
        : VoteResultEnum.Declined;

    /// <summary>Whether the answers of those still asked could change the result (nobody waits for the rest then).</summary>
    public bool Open(IReadOnlyCollection<int> asked)
    {
        var waiting = asked.Count;
        if (waiting == 0) return false;
        if (On != VoteOnEnum.YesOrNo)
        {
            var counts = Counts;
            if (All) return counts.Count == 0 || counts.Count == 1 && asked.Any(p => Choices[p].Any(c => c != counts[0].Value));
            // One that leads: could another one still get as many? Nobody leads: any vote may decide
            return Winner is not { } first || Choices.Values.SelectMany(c => c).Distinct().Where(c => c != first)
                .Any(c => counts.FirstOrDefault(x => x.Value == c).Votes + asked.Count(p => Choices[p].Contains(c)) >= counts[0].Votes);
        }

        // Each of them says yes, no, or (where that counts as neither) nothing
        var results = new HashSet<VoteResultEnum>();
        for (var yes = 0; yes <= waiting; yes++)
        for (var no = NoAnswer == NoAnswerEnum.Nothing ? 0 : waiting - yes; no <= waiting - yes; no++)
            results.Add(ResultOf(Yes + yes, No + no));
        return results.Count > 1;
    }

    /// <summary>
    /// Who voted what (null: no vote, it wasn't needed any more, or not given yet), as players may read it now: each vote as it
    /// is given, or all of them once it is over. Null: they may not.
    /// </summary>
    public List<VoteGiven>? Shown(Room room, bool over) =>
        Seen == VotesSeenEnum.Never || Seen == VotesSeenEnum.AtTheEnd && !over ? null
        : Voters.Select(p => On == VoteOnEnum.YesOrNo
            ? new VoteGiven(p, p == Caller ? true : Given.TryGetValue(p, out var yes) ? yes == "true" : null)
            : !Given.TryGetValue(p, out var chosen) ? new VoteGiven(p, null)
            : new VoteGiven(p, null) { Choice = NameOf(room, chosen), Chosen = On == VoteOnEnum.Player ? int.Parse(chosen) : null, Won = over && SayResult && chosen == Winner }).ToList();

    /// <summary>
    /// What was voted for, as everybody reads it. A player is called what the table calls them: who sits there, else the seat.
    /// </summary>
    public string NameOf(Room room, string value) => On == VoteOnEnum.Player
        ? int.TryParse(value, out var id) && room.GetPlayer(id) is { } player ? (room.GetUserIdForPlayer(id) is { } user ? room.GetUser(user)?.Name : null) ?? player.Role : value
        : room.GetVariable(ResultId) is { } variable ? VariableValues.Display(variable, value, room.Players) : value;

    /// <summary>What came out, in a word or two: "Passed", "Hide", "A tie".</summary>
    public string Outcome(Room room) =>
        On == VoteOnEnum.YesOrNo ? Result switch { VoteResultEnum.Passed => "Passed", VoteResultEnum.Tie => "A tie", _ => "Declined" }
        : Winner is { } won ? NameOf(room, won)
        : Given.Count == 0 ? "Nobody voted"
        : All ? "Not everybody agrees"
        : "A tie";

    /// <summary>"New round? Passed (3 yes, 1 no)", "What do we do? Hide (3 of 4)", "Who is it? A tie (Red 2, Blue 2)", as everybody reads it.</summary>
    public string Said(Room room, string question)
    {
        var numbers = On == VoteOnEnum.YesOrNo ? $" ({Yes} yes, {No} no)"
            : Winner != null ? $" ({Counts[0].Votes} of {Voters.Count})"
            : Given.Count == 0 ? ""
            : $" ({string.Join(", ", Counts.Select(c => $"{NameOf(room, c.Value)} {c.Votes}"))})";
        return $"{question.Trim().TrimEnd('.', ':')}{(question.TrimEnd().EndsWith('?') ? "" : ":")} {Outcome(room)}{numbers}";
    }

    /// <summary>
    /// The result as the variable holds it: yes for passed, or the choice named like the result (no Tie: Declined); the choice or
    /// the player that won, and when nobody did the choice Tie or no player.
    /// </summary>
    public string StoredIn(VariableDefinition variable)
    {
        if (On != VoteOnEnum.YesOrNo)
            return Winner ?? (On == VoteOnEnum.Player ? "" : ChoiceOf(variable, VoteResultEnum.Tie)!.Id.ToString());
        if (variable.Type == VariableTypeEnum.Boolean) return Result == VoteResultEnum.Passed ? "true" : "false";
        return (ChoiceOf(variable, Result) ?? ChoiceOf(variable, VoteResultEnum.Declined))?.Id.ToString()
               ?? throw new ArgumentException($"Call a Vote: {variable.Name} has no choice named {Result}.");
    }

    public static VariableOption? ChoiceOf(VariableDefinition variable, VoteResultEnum result) =>
        variable.Options.FirstOrDefault(o => string.Equals(o.Name?.Trim(), result.ToString(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// What a vote with this variable is on when the step doesn't say: a player where it holds one, its own choices where it has
    /// neither Passed nor Declined, else yes or no.
    /// </summary>
    public static VoteOnEnum OnOf(VariableDefinition variable) =>
        variable.Type == VariableTypeEnum.Player ? VoteOnEnum.Player
        : variable.Type == VariableTypeEnum.Enum && ChoiceOf(variable, VoteResultEnum.Passed) == null && ChoiceOf(variable, VoteResultEnum.Declined) == null ? VoteOnEnum.Choices
        : VoteOnEnum.YesOrNo;

    /// <summary>The choices everybody votes on: all of the variable's but Tie, which says that none of them won.</summary>
    public static IEnumerable<VariableOption> ToVoteOn(VariableDefinition variable) =>
        variable.Options.Where(o => !string.Equals(o.Name?.Trim(), nameof(VoteResultEnum.Tie), StringComparison.OrdinalIgnoreCase));

    /// <summary>Why a vote's result can't go into a variable, or null when it can.</summary>
    public static string? Problem(VariableDefinition variable, VoteOnEnum on) =>
        variable.Scope != VariableScopeEnum.Game ? $"{variable.Name.Trim()} is not a variable of the game (one value for everybody)."
        : on == VoteOnEnum.Player ? variable.Type == VariableTypeEnum.Player ? null : $"{variable.Name.Trim()} can't hold a player: take a Player variable (it holds nobody after a tie)."
        : on == VoteOnEnum.Choices
            ? variable.Type != VariableTypeEnum.Enum ? $"{variable.Name.Trim()} has no choices to vote on: take a Choice variable with them and Tie (Attack, Hide, Tie)."
            : ChoiceOf(variable, VoteResultEnum.Tie) == null ? $"{variable.Name.Trim()} needs the choice Tie as well: nobody can vote for it, and the variable holds it when none of the others won."
            : ToVoteOn(variable).Count() < 2 ? $"{variable.Name.Trim()} needs two choices or more to vote on, besides Tie."
            : null
        : variable.Type == VariableTypeEnum.Boolean ? null
        : variable.Type != VariableTypeEnum.Enum ? $"{variable.Name.Trim()} can't hold it: take a Yes/No variable (yes: passed) or a Choice one with Passed, Declined and Tie."
        : new[] { VoteResultEnum.Passed, VoteResultEnum.Declined }.Where(r => ChoiceOf(variable, r) == null).Select(r => r.ToString()).ToList() is { Count: > 0 } missing
            ? $"{variable.Name.Trim()} needs the choice{(missing.Count > 1 ? "s" : "")} {string.Join(" and ", missing)} (and Tie, unless a tie counts as declined)."
            : null;

    /// <summary>Whether a tie can be a result of its own in this variable.</summary>
    public static bool HoldsTie(VariableDefinition variable) => variable.Type == VariableTypeEnum.Enum && ChoiceOf(variable, VoteResultEnum.Tie) != null;
}

/// <summary>What a player voted: yes or no, or what they chose (all null: nothing).</summary>
public sealed record VoteGiven(int Player, bool? Yes)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Choice { get; init; }

    /// <summary>The player they chose.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Chosen { get; init; }

    /// <summary>What they chose won.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Won { get; init; }
}

/// <summary>A vote that is over, as a message shows it: the result (null: the game's own rules say it) and who voted what.</summary>
public sealed record VoteShown(string Question, VoteResultEnum? Result, int Yes, int No, List<VoteGiven> Votes)
{
    /// <summary>A vote on choices or players: what came out ("Hide", "A tie"); null: a yes or no, or the game's own rules say it.</summary>
    public string? Outcome { get; init; }
}

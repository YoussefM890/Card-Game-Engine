using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using CreateNamespace = Card_Game_Engine.Models.CreateGame.Classes;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>How serious a finding is: it won't work, it is probably wrong, or it could be tidier.</summary>
public enum CheckSeverityEnum
{
    Error = 0,
    Warning = 1,
    Tip = 2,
}

/// <summary>One finding about a game setup, written for creators (and fed back to the AI on request).</summary>
/// <param name="At">
/// v0.49: where it is, as a JSON pointer into the game file: the thing ("/variables/3") or the field
/// ("/rules/2/actions/0/parameters/1/value"), so the builder can offer "Go to". Null: no one place (as before).
/// </param>
/// <param name="Fix">
/// v0.49: what the person can do from the finding itself: "approve" on a made-for-you warning (GameChecker.MadeForYou.cs).
/// Null: nothing (as before). An "approve" is the person's to settle, so it is never sent to the AI. v0.63: "shuffle" on a deck
/// nobody shuffles (GameChecker.Shuffle.cs): the Deck page makes the rule. The AI may write it as well, so it is told.
/// </param>
public record GameCheck(CheckSeverityEnum Severity, string Message, string? At = null, string? Fix = null)
{
    /// <summary>The <see cref="Fix"/> of a made-for-you warning: the person says it is what they meant.</summary>
    public const string Approve = "approve";

    /// <summary>v0.63: the <see cref="Fix"/> of a deck nobody shuffles: a button of the Deck page adds the rule.</summary>
    public const string Shuffle = "shuffle";

    /// <summary>
    /// v0.53 (n-mark-warning-safe): one of the checker's suspicions (a loop that may not end...), not a certain
    /// mistake, so the person may mark it as safe. Certain findings never are.
    /// </summary>
    public bool Markable { get; init; }

    /// <summary>v0.53: a finding that guesses what the maker meant (it may be meant): a warning of it can be marked safe.</summary>
    public static GameCheck Guess(CheckSeverityEnum severity, string message, string? at = null) =>
        new(severity, message, at) { Markable = severity == CheckSeverityEnum.Warning };

    /// <summary>v0.53: marked as safe in the game (its words are in the game's safeChecks): shown apart, not counted.</summary>
    public bool Safe { get; init; }
}

/// <summary>
/// Checks a game setup against fixed rules without running it (and without any AI): limits, unknown or
/// removed ids, positions, players, formulas, private cells, board symmetry and tidiness. New checks are
/// added as methods called from <see cref="Check"/>.
/// </summary>
public static partial class GameChecker
{
    private const int MaxPlayers = 6;
    private const int MaxButtons = 20;

    /// <summary>More buttons than this in front of one player at once is hard to read on the play screen.</summary>
    private const int MaxButtonsSeenAtOnce = 8;

    public static List<GameCheck> Check(CreateGame game)
    {
        // Things made for the person are in the game file once, whatever way to play: warned about once, here
        var checks = CheckOne(game).Concat(MadeForYouChecks(game)).OrderBy(c => c.Severity).ToList();
        if (game.Variants is not { Count: > 0 } variants) return MarkSafe(game, checks);

        // Every variant is a game of its own to check (v0.43); what the game itself already says isn't repeated
        // (rule and cell numbers differ from variant to variant, so lines are compared without their numbers)
        static string Plain(string message) =>
            System.Text.RegularExpressions.Regex.Replace(message, @"\d+(\.\d+)*(, \d+(\.\d+)*)*", "#");
        var said = checks.Select(c => Plain(c.Message)).ToHashSet();
        foreach (var twice in variants.GroupBy(v => v.Id).Where(g => g.Count() > 1 || string.IsNullOrWhiteSpace(g.Key)))
            checks.Add(new(CheckSeverityEnum.Error, string.IsNullOrWhiteSpace(twice.Key)
                ? "A variant has no id. Give each variant a short id of its own (\"3p\", \"teams\")."
                : $"Two variants share the id \"{twice.Key}\". Give each variant an id of its own."));
        var ways = new List<CreateGame>();
        foreach (var variant in variants.Where(v => !string.IsNullOrWhiteSpace(v.Id)).DistinctBy(v => v.Id))
        {
            var name = $"Variant \"{(string.IsNullOrWhiteSpace(variant.Name) ? variant.Id : variant.Name)}\"";
            var (variantGame, problems, warnings) = Variants.VariantGames.Of(game, variant.Id);
            checks.AddRange(problems.Select(p => new GameCheck(CheckSeverityEnum.Error, $"{name}: {p}")));
            checks.AddRange(warnings.Select(w => new GameCheck(CheckSeverityEnum.Warning, $"{name}: {w}")));
            if (variantGame == null) continue;
            ways.Add(variantGame);
            // No At: it would point into the variant's whole game, which is not the file the builder holds
            checks.AddRange(CheckOne(variantGame).Where(c => !said.Contains(Plain(c.Message)))
                .Select(c => c with { Message = $"{name}: {c.Message}", At = null, Fix = null }));
        }

        if (checks.Any(c => c.Message.Contains(NotShuffled)) && SomeWayShuffles(game, ways))
            checks.RemoveAll(c => c.Message.Contains(NotShuffled)); // v0.63

        return MarkSafe(game, checks);
    }

    /// <summary>v0.53: a suspicion the person marked as safe stays so while it reads the same (a renumbered rule brings it back).</summary>
    private static List<GameCheck> MarkSafe(CreateGame game, List<GameCheck> checks) => game.SafeChecks is { Count: > 0 } safe
        ? checks.Select(c => c.Markable && safe.Contains(c.Message) ? c with { Safe = true } : c).ToList()
        : checks;

    private static List<GameCheck> CheckOne(CreateGame game)
    {
        var checks = new List<GameCheck>();
        var file = game;
        // Parts written for each row of a table (v0.45) are checked as the rules they become, row by row
        var (opened, notOpened, notes, notColumns, clashes) = Tables.TableOpening.OpenForCheck(game);
        checks.AddRange(notOpened.Select(p => new GameCheck(CheckSeverityEnum.Error, p)));
        checks.AddRange(clashes.Select(c => new GameCheck(CheckSeverityEnum.Warning, c))); // v0.52
        checks.AddRange(notes.Select(n => new GameCheck(CheckSeverityEnum.Tip, n)));
        game = opened;
        checks.AddRange(OptionNumbers.WorkOut(game).Select(p => new GameCheck(CheckSeverityEnum.Error, p)));
        Models.CreateGame.Classes.ManualTrigger.TypePicks(game.ManualTriggers, game.Variables);
        var context = new Context(game, file) { NotColumns = notColumns };

        CheckLimits(context, checks);
        CheckTables(context, checks);
        CheckFunctions(context, checks);
        CheckFixedLists(context, checks);
        CheckCardVariables(context, checks);
        CheckOneName(context, checks);
        CheckNothingChosen(context, checks);
        CheckRowsFiringTogether(context, checks); // v0.51
        CheckLists(context, checks); // v0.52
        CheckChoiceNames(context, checks); // v0.53
        CheckPerRowSteps(context, checks); // v0.53
        CheckFinds(context, checks); // v0.52
        CheckMeWhereNobodyActs(context, checks); // v0.54
        CheckAndOr(context, checks); // v0.54
        CheckTogether(context, checks); // v0.56
        CheckWhoWon(context, checks); // v0.58
        CheckBotGoal(context, checks); // v0.58
        CheckTimers(context, checks); // v0.60
        CheckShuffle(context, checks); // v0.63
        CheckSeenByNobody(context, checks); // v0.63
        var words = context.AllRuleWords();
        var around = context.AllRuleWords(around: true);
        foreach (var (rule, path, picks) in context.AllRulesWithPicks())
        {
            // The picks a rule can read (v0.38): those of the player action that starts it
            context.Picks = picks;
            context.InRule = true;
            // v0.51: the words its triggers (and those of the rules it is inside) give: moved, changed
            context.Words = words.GetValueOrDefault(rule) ?? Card_Game_Engine.Engine.Running.RuleWords.None;
            CheckRule(context, rule, path, around.GetValueOrDefault(rule) ?? Card_Game_Engine.Engine.Running.RuleWords.None, checks);
        }

        context.Picks = new();
        context.InRule = false;
        context.Words = Card_Game_Engine.Engine.Running.RuleWords.None;
        CheckAsking(context, checks);
        CheckStartValues(context, checks);
        CheckWayBack(context, checks);
        CheckInnerEvents(context, checks);
        CheckContinuousLoops(context, checks);
        CheckRuleLoops(context, checks); // v0.52
        CheckStepsBetween(context, checks);
        CheckSameMoment(context, checks);
        CheckButtons(context, checks);
        CheckKeys(context, checks); // v0.62
        CheckPrivateCells(context, checks);
        CheckPermissions(context, checks);
        CheckUnusedCells(context, checks);
        CheckCellLayouts(context, checks);
        CheckSymmetry(context, checks);
        CheckBoardSize(context, checks);
        CheckPlainCells(context, checks);
        StressTestChecks.Run(game, checks);
        RunningChecks.Run(game, checks);
        foreach (var problem in Card_Game_Engine.Engine.Appearance.AppearanceCatalog.Problems(game.Appearance, game.Files)
                     .Concat(Card_Game_Engine.Engine.Appearance.BoardSettings.Problems(game.Board)))
            checks.Add(new(CheckSeverityEnum.Warning, problem));
        CheckLookAndSound(context, checks); // v0.57
        CheckOwnEffects(context, checks); // v0.59
        if (context.RepeatedVisibility.Count > 0)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{context.RepeatedVisibility.Count} Move Cards steps say \"Visible to\" what their target cells say already " +
                $"({string.Join(", ", context.RepeatedVisibility.Distinct().Take(6))}" +
                $"{(context.RepeatedVisibility.Distinct().Count() > 6 ? ", …" : "")}); leave it out."));
        if (context.BracketFormulas > 0)
            checks.Insert(0, new(CheckSeverityEnum.Error,
                $"This game is written in the formula language from before v0.50: {context.BracketFormulas} " +
                $"{(context.BracketFormulas == 1 ? "formula has" : "formulas have")} [ ], which formulas no longer have " +
                "(nothing reads them). Write each name with a dot instead: [Round] is game.Round, [Score:me] is me.Score, " +
                "[Points:17] is cell(17).top.Points, [Hand] in a part for each row is row.Hand." +
                (context.BracketFormulas > 5 ? " The first 5 are listed below." : "")));
        if (context.DefaultValues.Count > 0)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{context.DefaultValues.Count} parameters are set to their default value " +
                $"({string.Join(", ", context.DefaultValues.Distinct().Take(6))}" +
                $"{(context.DefaultValues.Distinct().Count() > 6 ? ", …" : "")}); they can be left out."));

        return WithPlaces(SameInEveryRow(checks, file), file) // v0.51: each finding knows its place (the Checks page groups by it)
            .GroupBy(c => c)               // the same finding once
            .Select(g => g.Key)
            .OrderBy(c => c.Severity)
            .ToList();
    }

    /// <summary>
    /// v0.50 (PO finding 18b): a part written for each row is checked as the parts it becomes ("Rule 4 (South)",
    /// "Rule 4 (row 2)"), so one mistake gave one line per row. Lines that differ only by the row are one line,
    /// naming the rows only when not every row has it.
    /// </summary>
    private static List<GameCheck> SameInEveryRow(List<GameCheck> checks, CreateGame file)
    {
        var players = file.Players ?? new();
        var teams = file.Teams ?? new();
        var labels = (file.Tables ?? new()).SelectMany(t => Enumerable.Range(0, t.Rows.Count)
                .Select(r => (Table: t.Name.Trim(), Label: Tables.TableCells.RowLabel(t, r, players, teams), Rows: t.Rows.Count)))
            .ToList();
        if (labels.Count == 0) return checks;
        // (two tables may share labels such as "row 1": the table is found from all the rows a line has, below)
        var byLabel = labels.GroupBy(l => l.Label).ToDictionary(g => g.Key, g => g.ToList());
        var result = new List<GameCheck?>();
        var folded = new Dictionary<(CheckSeverityEnum, string, string), (int At, List<(GameCheck Check, string Label)> Same)>();
        foreach (var check in checks)
        {
            // The part's name ends with its row: "Rule 4 (row 2)", "Rule 2 (Pay (South))"
            var end = check.Message.IndexOf("): ", StringComparison.Ordinal);
            var head = end < 0 ? "" : check.Message[..(end + 1)];
            var label = byLabel.Keys.FirstOrDefault(l => head.EndsWith($" ({l})") || head.EndsWith($" ({l}))") || head.EndsWith($"({l}))"));
            if (label == null)
            {
                result.Add(check);
                continue;
            }
            var cut = head.LastIndexOf($"({label})", StringComparison.Ordinal);
            var part = head[..cut].TrimEnd();
            var after = head[(cut + label.Length + 2)..];
            var key = (check.Severity, part, after + check.Message[(end + 1)..]);
            if (!folded.TryGetValue(key, out var fold))
            {
                folded[key] = fold = (result.Count, new());
                result.Add(check); // its place in the list; replaced below
            }
            else result.Add(null); // folded into the first
            fold.Same.Add((check, label));
        }
        foreach (var ((_, part, rest), (at, same)) in folded)
        {
            if (same.Count < 2)
                continue;
            var rows = same.Select(s => s.Label).Distinct().ToList();
            // The table every one of these rows belongs to, all its rows had: "every row of" it
            var whole = byLabel[rows[0]].Select(l => l.Table)
                .FirstOrDefault(t => labels.Count(l => l.Table == t) == rows.Count &&
                                     rows.All(r => byLabel[r].Any(l => l.Table == t)));
            var which = whole != null ? $"every row of {whole}" : string.Join(", ", rows);
            // (rest starts with what followed the row's name: ")" of a description, then ": ...")
            result[at] = same[0].Check with { Message = $"{part} ({which}){rest}" };
        }
        return result.OfType<GameCheck>().ToList();
    }

    /// <summary>The game plus things several checks need.</summary>
    private class Context
    {
        /// <summary>v0.50: formulas whose row.X names no column of their part's table (said once already, not per row).</summary>
        public HashSet<string> NotColumns { get; init; } = new();

        /// <summary>v0.53: what the loop trials of this check have used (GameChecker.Loops.cs).</summary>
        public TrialCount? Trials { get; set; }

        /// <param name="file">The game as written, before its tables were opened: where <see cref="PlaceOf"/> looks.</param>
        public Context(CreateGame game, CreateGame file)
        {
            Game = game;
            File = file;
            _places = new Lazy<Names.FormulaPlaces>(() => Names.FormulaPlaces.Of(file));
            CellCount = Math.Max(0, game.Width * game.Height);
            Columns = new CardColumns(game.CardColumns);
            // The default card variables answer to the game's name for them and to their standard name
            var columnNames = Columns.All.SelectMany(d => new[] { d.Name, CardBuiltIns.All.First(b => b.Id == d.Id).Name })
                .Select(n => n.Trim().ToLowerInvariant()).ToList();
            VariableNames = (game.Variables ?? new()).Select(v => v.Name.Trim().ToLowerInvariant())
                .Concat(columnNames)
                .ToHashSet();
            GameVariableNames = (game.Variables ?? new()).Where(v => v.Scope == VariableScopeEnum.Game)
                .Select(v => v.Name.Trim().ToLowerInvariant()).ToHashSet();
            OwnerVariableNames = (game.Variables ?? new()).Where(v => v.Scope is VariableScopeEnum.Player or VariableScopeEnum.Team)
                .GroupBy(v => v.Name.Trim().ToLowerInvariant()).ToDictionary(g => g.Key, g => g.First().Scope, StringComparer.Ordinal);
            CardVariables = (game.Variables ?? new()).Where(v => v.Scope == VariableScopeEnum.Card)
                .Select(v => v.Name.Trim().ToLowerInvariant())
                .Concat(columnNames)
                .ToHashSet();
            FormulaNames = Expression.MultiWordNames(game.Players ?? new(), game.Teams ?? new(),
                (game.Variables ?? new()).Concat(Columns.All));
            Schema = FormulaSchema.Of(game);
            Schema.KnownNames = FormulaNames;
            ColumnNames = (game.Tables ?? new())
                .SelectMany(t => t.Columns.SelectMany(col => new[] { col.Name.Trim(), $"{t.Name.Trim()}.{col.Name.Trim()}" }))
                .Select(n => n.ToLowerInvariant()).ToHashSet();
        }

        private readonly Lazy<Names.FormulaPlaces> _places;

        /// <summary>The game as written, before its tables were opened: its places are the builder's (At).</summary>
        public CreateGame File { get; }

        /// <summary>
        /// v0.49: where a formula is written in the game file (a JSON pointer), for the "Go to" of a finding about it.
        /// Read only when a finding needs it. Null: not written as such (a part made for each row of a table).
        /// </summary>
        public string? PlaceOf(string formula) => _places.Value.Of(formula);

        /// <summary>v0.52: every formula written in the game, with its place.</summary>
        public IEnumerable<(string Text, string Pointer)> Formulas => _places.Value.All;

        /// <summary>
        /// v0.49: the names a [reference] could have meant, for "Did you mean": variables, the cards' own (by the
        /// game's name and the standard one) and the tables' columns.
        /// </summary>
        public IEnumerable<string> ReferenceNames() =>
            (Game.Variables ?? new()).Select(v => v.Name)
            .Concat(Columns.All.SelectMany(d => new[] { d.Name, CardBuiltIns.All.First(b => b.Id == d.Id).Name }))
            .Concat((Game.Tables ?? new()).SelectMany(t => t.Columns.SelectMany(col => new[] { col.Name, $"{t.Name.Trim()}.{col.Name.Trim()}" })));

        /// <summary>What the game declares, for telling a formula's types (v0.47): variables, tables, its own functions.</summary>
        public FormulaSchema Schema { get; }

        /// <summary>The names formulas read the game's tables by (v0.45): "hand" and "seats.hand", lower case.</summary>
        public HashSet<string> ColumnNames { get; }

        /// <summary>
        /// The table column a name means: "Seats.Hand", or "Hand" when one table has it (the table whose cell
        /// is being checked first). Null: no table has it, or two do.
        /// </summary>
        public (Tables.GameTable Table, Tables.TableColumn Column)? Column(string name, Tables.GameTable? first = null)
        {
            var tables = Game.Tables ?? new();
            name = name.Trim();
            var dot = name.IndexOf('.');
            if (dot > 0 && tables.FirstOrDefault(t => string.Equals(t.Name.Trim(), name[..dot].Trim(), StringComparison.OrdinalIgnoreCase)) is { } named)
                return named.Column(name[(dot + 1)..]) is { } column ? (named, column) : null;
            if (first?.Column(name) is { } own) return (first, own);
            var found = tables.Where(t => t.Column(name) != null).ToList();
            return found.Count == 1 ? (found[0], found[0].Column(name)!) : null;
        }

        /// <summary>The game's default card variables (Rank, Suit, Color) with its changes.</summary>
        public CardColumns Columns { get; }

        /// <summary>
        /// v0.53: the variables a step's Variable box names: the one picked, or every one its formula may give (each
        /// variable a Variable column it reads can hold).
        /// </summary>
        public List<VariableDefinition> StepVariables(string? value) =>
            Tables.VariableColumns.OfStep(value, Game.Tables, Game.Variables, FormulaNames);

        /// <summary>v0.53: the Variable box of a step's parameters (null: none).</summary>
        public string? VariableBox(List<Parameter>? parameters) =>
            parameters?.FirstOrDefault(p => p.Id == (int)ActionParameterEnum.Variable)?.Value?.Trim();

        /// <summary>Multi-word names formulas may use without quotes (players, teams, choice options).</summary>
        public List<string> FormulaNames { get; }

        /// <summary>Names of card variables (the creator's and the built-ins), lower case.</summary>
        public HashSet<string> CardVariables { get; }

        /// <summary>Rules whose Move Cards repeats the target cells' visibility (reported once, together).</summary>
        public List<string> RepeatedVisibility { get; } = new();

        /// <summary>Places that spell out a parameter's default value (reported once, together).</summary>
        public List<string> DefaultValues { get; } = new();

        public CreateGame Game { get; }
        public int CellCount { get; }
        public HashSet<string> VariableNames { get; }

        /// <summary>v0.49: the game's own variables (written game.Phase).</summary>
        public HashSet<string> GameVariableNames { get; }

        /// <summary>v0.49: player and side variables (read me.Score, North.Score), by name, with their scope.</summary>
        public Dictionary<string, VariableScopeEnum> OwnerVariableNames { get; }

        /// <summary>Cells any rule refers to (deal targets, piles...).</summary>
        public HashSet<int> ReferencedCells { get; } = new();

        /// <summary>Cells whose top card a formula reads (cell(17).top.Points).</summary>
        public HashSet<int> SingleCardReads { get; } = new();

        /// <summary>v0.50: how many formulas are written with [ ] (a game from before v0.50): said once, with the first few.</summary>
        public int BracketFormulas { get; set; }

        public IEnumerable<(Rule Rule, string Path)> AllRules()
        {
            // The copies of one rule or block written for each row count as the one part it is in the game file
            return RuleItems.Numbered(Game.Rules).Select(r => (r.Rule,
                string.IsNullOrWhiteSpace(r.Rule.Description) ? $"Rule {r.Number}" : $"Rule {r.Number} ({r.Rule.Description})"));
        }

        /// <summary>
        /// Every rule with the pick variables it can read: the picks of the player action that starts its outermost
        /// rule (started by several actions: the picks they all have).
        /// </summary>
        public IEnumerable<(Rule Rule, string Path, HashSet<int> Picks)> AllRulesWithPicks()
        {
            var picks = new Dictionary<Rule, HashSet<int>>();

            void Mark(Rule rule, HashSet<int> readable)
            {
                picks[rule] = readable;
                foreach (var inner in rule.InnerRules) Mark(inner, readable);
            }

            foreach (var rule in Game.Rules ?? new())
            {
                var starters = (rule.Triggers ?? new())
                    .Select(t => t.Id < 0 ? Game.ManualTriggers.FirstOrDefault(b => b.Id == t.Id) : null).ToList();
                var readable = new HashSet<int>();
                if (starters.Count > 0 && starters.All(b => b != null))
                {
                    readable = PickVariablesOf(starters[0]!);
                    foreach (var other in starters.Skip(1)) readable.IntersectWith(PickVariablesOf(other!));
                }

                Mark(rule, readable);
            }

            return AllRules().Select(r => (r.Rule, r.Path, picks.GetValueOrDefault(r.Rule) ?? new()));
        }

        public static HashSet<int> PickVariablesOf(Models.CreateGame.Classes.ManualTrigger action) =>
            action.Picks.Where(p => p.Variable != null).Select(p => p.Variable!.Value).ToHashSet();

        /// <summary>The pick variables the formulas being checked can read: ids of variables (empty: none).</summary>
        public HashSet<int> Picks { get; set; } = new();

        /// <summary>v0.51: the words the formulas being checked may read (moved, changed): none outside a rule.</summary>
        public Card_Game_Engine.Engine.Running.RuleWords Words { get; set; } = Card_Game_Engine.Engine.Running.RuleWords.None;

        /// <summary>
        /// v0.51: every rule with the words it gives: its own triggers' and those of the rules it is inside.
        /// With <paramref name="around"/> only the latter: what the rule's own triggers may read (they decide whether it
        /// starts, so what it gives isn't there yet).
        /// </summary>
        public Dictionary<Rule, Card_Game_Engine.Engine.Running.RuleWords> AllRuleWords(bool around = false)
        {
            var words = new Dictionary<Rule, Card_Game_Engine.Engine.Running.RuleWords>(ReferenceEqualityComparer.Instance);

            void Mark(Rule rule, Card_Game_Engine.Engine.Running.RuleWords? outer)
            {
                var own = Card_Game_Engine.Engine.Running.RuleWords.Of(rule.Triggers, Game.Variables, outer);
                words[rule] = around ? outer ?? Card_Game_Engine.Engine.Running.RuleWords.None : own;
                foreach (var inner in rule.InnerRules) Mark(inner, own);
            }

            foreach (var rule in Game.Rules ?? new()) Mark(rule, null);
            return words;
        }

        /// <summary>
        /// A rule is being checked. A pick read where it is empty is a warning there (a rule set off by an action's
        /// rules still reads its picks), and an error in a button's conditions.
        /// </summary>
        public bool InRule { get; set; }

        public bool AnyPicks => Game.ManualTriggers.Any(b => b.Picks.Count > 0);

        /// <summary>A Cards or Cell variable by name (null: no such variable).</summary>
        public VariableDefinition? CardsOrCell(string name) =>
            (Game.Variables ?? new()).FirstOrDefault(v => v.Type is VariableTypeEnum.Cards or VariableTypeEnum.Cell &&
                                                          string.Equals(v.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>The player actions that fill a variable with a pick.</summary>
        public List<Models.CreateGame.Classes.ManualTrigger> FilledBy(int variable) =>
            Game.ManualTriggers.Where(a => a.Picks.Any(p => p.Variable == variable)).ToList();

        /// <summary>Whether some rule stores into a variable (Set Variable): then it has a value outside any action too.</summary>
        public bool SetByARule(int variable) =>
            AllRules().Any(r => (r.Rule.Actions ?? new()).Any(a =>
                a.Id == (int)Models.Global.Enums.ActionEnum.SetVariable &&
                StepVariables(VariableBox(a.Parameters)).Any(v => v.Id == variable)));

        public string PlayerName(int id) => Game.Players.FirstOrDefault(p => p.Id == id)?.Role ?? id.ToString();
    }

    private static void CheckLimits(Context c, List<GameCheck> checks)
    {
        if (c.Game.Players.Count > MaxPlayers)
            checks.Add(new(CheckSeverityEnum.Error, $"{c.Game.Players.Count} players: the builder allows at most {MaxPlayers}."));
        if (c.Game.ManualTriggers.Count > MaxButtons)
            checks.Add(new(CheckSeverityEnum.Error, $"{c.Game.ManualTriggers.Count} buttons: the builder allows at most {MaxButtons}."));
        if (c.CellCount == 0)
            checks.Add(new(CheckSeverityEnum.Error, "The board has no cells (width or height is 0)."));
        else if (c.Game.StartingPosition < 0 || c.Game.StartingPosition >= c.CellCount)
            checks.Add(new(CheckSeverityEnum.Error,
                $"The starting deck is placed in cell {c.Game.StartingPosition}, outside the board."));
        // One line however many: a board written too small names many cells outside it
        var outside = c.Game.Grid.Keys.Where(k => k < 0 || k >= c.CellCount).OrderBy(k => k).ToList();
        if (outside.Count > 0 && c.CellCount > 0)
            checks.Add(new(CheckSeverityEnum.Error,
                $"The grid sets up {(outside.Count == 1 ? "cell" : "cells")} {string.Join(", ", outside.Take(20))}{(outside.Count > 20 ? ", ..." : "")}, " +
                $"outside the {c.Game.Width}×{c.Game.Height} board (its cells are 0 to {c.CellCount - 1}). " +
                "Make the board bigger, or use only cells it has."));
    }

    /// <param name="around">The words the rule's own triggers may read: those of the rules it is inside.</param>
    private static void CheckRule(Context c, Rule rule, string name, Card_Game_Engine.Engine.Running.RuleWords around, List<GameCheck> checks)
    {
        var own = c.Words;
        c.Words = around;
        foreach (var trigger in rule.Triggers ?? new())
        {
            if (trigger.Id == NothingChosen.Id) continue; // said once, where it is in the file (CheckNothingChosen)
            if (trigger.Id < 0)
            {
                if (c.Game.ManualTriggers.All(t => t.Id != trigger.Id))
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: button (player action) {trigger.Id} does not exist."));
                continue;
            }

            var definition = EngineRegistry.GetTrigger(trigger.Id)?.Definition;
            if (definition == null)
            {
                checks.Add(new(CheckSeverityEnum.Error, trigger.Id is 3 or 5 or 6
                    ? $"{name}: trigger {trigger.Id} (old score trigger) was removed; use Variable or Condition."
                    : $"{name}: unknown trigger {trigger.Id}."));
                continue;
            }

            CheckParameters(c, name, definition, trigger.Parameters, checks);
        }

        c.Words = own;
        foreach (var action in rule.Steps)
        {
            if (action.Id == NothingChosen.Id) continue; // said once, where it is in the file (CheckNothingChosen)
            var definition = EngineRegistry.GetAction(action.Id)?.Definition;
            if (definition == null)
            {
                checks.Add(new(CheckSeverityEnum.Error, action.Id is 4 or 5
                    ? $"{name}: action {action.Id} (old score action) was removed; use Add To / Set Variable."
                    : $"{name}: unknown action {action.Id}."));
                continue;
            }

            CheckParameters(c, name, definition, action.Parameters, checks);
            CheckEffect(c, name, definition, action.Parameters, checks); // v0.59
            if (definition.Key == "moveCard") CheckMoveVisibility(c, name, action, checks);
            CheckChangesCardVariable(c, name, definition, action.Parameters, checks);
        }

        foreach (var trigger in (rule.Triggers ?? new()).Where(t => t.Id >= 0))
            if (EngineRegistry.GetTrigger(trigger.Id)?.Definition is { } triggerDefinition)
                CheckChangesCardVariable(c, name, triggerDefinition, trigger.Parameters, checks);

        // A condition that becomes true but does nothing (e.g. a win check without actions).
        var triggers = rule.Triggers ?? new();
        var conditionOnly = triggers.Count > 0 && triggers.All(t =>
            t.Id >= 0 && EngineRegistry.GetTrigger(t.Id)?.Definition.Kind == TriggerKindEnum.Condition);
        if (conditionOnly && (rule.Actions ?? new()).Count == 0)
            checks.Add(new(CheckSeverityEnum.Warning,
                $"{name}: when it becomes true nothing happens (no actions). For a win check, add Show Message " +
                "(big title) and set a Phase variable to Over."));
    }

    /// <summary>
    /// v0.41: options asked at the start and the Ask action. An option must be a game variable players can choose;
    /// its starting value must be one they could choose; a rule changing it is fine but worth a look.
    /// </summary>
    private static void CheckAsking(Context c, List<GameCheck> checks)
    {
        var variables = c.Game.Variables ?? new();
        foreach (var v in variables)
        {
            if (v.Min is { } min && v.Max is { } max && min > max)
                checks.Add(new(CheckSeverityEnum.Error, $"Variable \"{v.Name}\": its lowest value ({min}) is more than its highest ({max})."));
            if (!v.AskAtStart) continue;
            if (!Asking.IsOption(v))
            {
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"Variable \"{v.Name}\" is marked \"Ask when the game starts\", but only game variables of type Number, " +
                    "Yes/No, Choice or Player can be asked; it isn't asked."));
                continue;
            }

            var players = c.Game.Players ?? new();
            if (StartValues.IsFormula(v, players))
            {
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"Option \"{v.Name}\" starts with a formula ({v.InitialValue!.Trim()}), but an option starts with what the host chooses, so the formula " +
                    "is never worked out. Write the value that is chosen first, or don't ask for it at the start.", StartAt(c, v)));
                continue;
            }

            string start;
            try
            {
                start = VariableValues.Start(v, players);
            }
            catch (ArgumentException)
            {
                continue; // reported where starting values are checked
            }

            if (!(v.Type == VariableTypeEnum.Player && start == "") && !Asking.Allowed(v, start, players))
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"Option \"{v.Name}\" starts at {VariableValues.Display(v, start, players)}, which players can't " +
                    "choose (it isn't in its list or range): make the starting value one of its choices."));
            if (v.Type == VariableTypeEnum.Number && v.Choices is not { Count: > 0 } && (v.Min == null || v.Max == null))
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"Option \"{v.Name}\" takes any number: give it a list (8, 10, 15) or a lowest and highest value, so " +
                    "the host can't start a game with a number the rules don't expect."));
        }

        var options = variables.Where(Asking.IsOption).Select(v => v.Id.ToString()).ToHashSet();
        var changers = new[] { (int)ActionEnum.SetVariable, (int)ActionEnum.ChangeVariable, (int)ActionEnum.AdvanceVariable };
        foreach (var (rule, path, picks) in c.AllRulesWithPicks())
        foreach (var action in rule.Steps)
        {
            // (v0.53: a formula in the Variable box: the first variable it may give stands for them)
            var variable = c.StepVariables(c.VariableBox(action.Parameters)).FirstOrDefault();
            if (variable == null) continue;
            if (changers.Contains(action.Id) && options.Contains(variable.Id.ToString()))
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"{path}: changes option \"{variable.Name}\" during play, so it no longer is what the host chose. " +
                    "Fine for a value that only starts there (lives); otherwise keep the choice and count in another variable."));
            if (action.Id != (int)ActionEnum.Ask) continue;
            if (variable.Scope is not (VariableScopeEnum.Game or VariableScopeEnum.Player))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{path}: Ask can't ask \"{variable.Name}\" (a team variable); ask a game or per-player variable."));
            // v0.59: choose one of these cards
            var fromCards = action.Parameters?.Any(p => p.Id == (int)ActionParameterEnum.Cards && !string.IsNullOrWhiteSpace(p.Value)) == true;
            if (variable.Type == VariableTypeEnum.Cards && !fromCards)
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{path}: \"{variable.Name}\" is a Cards variable, so Ask needs Cards to choose from (cells, a Cards variable or a formula giving cards)."));
            if (variable.Type != VariableTypeEnum.Cards && fromCards)
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{path}: Cards to choose from needs a Cards variable to put the chosen card in; \"{variable.Name}\" is a {TypeName(variable.Type)} variable."));
            if (picks.Contains(variable.Id))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{path}: Ask puts the answer in {variable.Name}, which is a pick of the action that starts this rule. While that action's " +
                    "rules run it reads as the pick, so the answer is never read. Use another Cards variable for the answer."));
            var every = action.Parameters?.Any(p => p.Id == (int)ActionParameterEnum.AnsweredBy &&
                                                    p.Value == Card_Game_Engine.Engine.Actions.AskAction.EveryPlayer) == true;
            if (every && variable.Scope != VariableScopeEnum.Player)
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{path}: every player can answer only a per-player variable; \"{variable.Name}\" has one value for the game."));
        }
    }

    private static string TypeName(VariableTypeEnum type) => type switch
    {
        VariableTypeEnum.Number => "Number",
        VariableTypeEnum.Boolean => "Yes/No",
        VariableTypeEnum.Enum => "Choice",
        VariableTypeEnum.Player => "Player",
        VariableTypeEnum.PlayerList => "Player list",
        VariableTypeEnum.Cards => "Cards",
        VariableTypeEnum.Cell => "Cell",
        _ => type.ToString(),
    };

    /// <summary>
    /// Card variables are changed only by Set Variable and Add To Variable, on the cards they name (v0.51), and
    /// watched by the Variable trigger; every other step that picks a variable can't use them (a picker that lists
    /// card variables says so itself).
    /// </summary>
    private static void CheckChangesCardVariable(Context c, string name, ElementDefinition definition,
        List<Parameter>? parameters, List<GameCheck> checks)
    {
        foreach (var parameter in parameters ?? new())
        {
            var def = definition.Parameters.FirstOrDefault(p => p.Id == parameter.Id);
            if (def?.OptionSource != OptionSources.Variables || def.Key == "order") continue;
            // v0.53: a formula giving a variable (lane.Damage): what its column holds (one kind, the column says)
            if (!int.TryParse(parameter.Value, out var id) && !(def.TakesFormula && Tables.VariableColumns.IsFormula(parameter.Value))) continue;
            var variable = c.StepVariables(parameter.Value).FirstOrDefault();
            var takesCardVariables = def.VariableScopes?.Contains(VariableScopeEnum.Card) == true;
            string? Given(string key) => definition.Parameters.FirstOrDefault(p => p.Key == key) is { } d
                ? parameters!.FirstOrDefault(p => p.Id == d.Id)?.Value is { } v && !string.IsNullOrWhiteSpace(v) ? v : null
                : null;
            if (variable != null && takesCardVariables && definition.Key != "resetCardVariables")
            {
                // What only one kind of variable reads is left unused by the other: said, not silently skipped
                var unused = variable.Scope == VariableScopeEnum.Card
                    ? new[] { "players", "teams" }.Where(k => Given(k) != null)
                    : new[] { "atPositions", "which" }.Where(k => Given(k) != null);
                foreach (var key in unused)
                    checks.Add(new(CheckSeverityEnum.Warning,
                        $"{name}: {definition.Display} has \"{definition.Parameters.First(p => p.Key == key).Display}\", " +
                        (variable.Scope == VariableScopeEnum.Card
                            ? $"which is not used: {variable.Name} is a card variable (say its cards in On Cards)."
                            : $"which is used only for card variables, and {variable.Name} is not one.")));
            }

            if (variable?.Scope == VariableScopeEnum.Card && takesCardVariables)
            {
                var onCards = definition.Parameters.FirstOrDefault(p => p.Key == "atPositions");
                // (Reset Card Variables needs its cells whatever it resets: said with its other needed settings)
                if (onCards != null && definition.Key != "resetCardVariables" && string.IsNullOrWhiteSpace(parameters!.FirstOrDefault(p => p.Id == onCards.Id)?.Value))
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: {definition.Display} changes card variable \"{variable.Name}\": say on which cards in " +
                        $"\"{onCards.Display}\", e.g. moved (in a Card Moved rule), a cell or a Cards variable."));
            }
            else if (variable?.Scope == VariableScopeEnum.Card)
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: {definition.Display} uses card variable \"{variable.Name}\". Only Set Variable and Add To " +
                    $"Variable change card variables (on the cards they name); read them in formulas, e.g. " +
                    $"cell(17).top.{variable.Name.Trim()} or total(c => c.{variable.Name.Trim()}, 17)."));
            else if (variable != null && def.VariableTypes is { Count: > 0 } types && !types.Contains(variable.Type))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: {definition.Display} can't use \"{variable.Name}\" (a {TypeName(variable.Type)} " +
                    $"variable); it works on {string.Join(" or ", types.Select(TypeName))} variables."));
        }
    }

    /// <summary>
    /// A Continuous trigger fires after every action while it is true. When the rule's own actions can't make it
    /// false (they don't move cards for a card count, don't change the variables a condition reads), it fires
    /// again after each of them until the engine stops the chain (the Hearts "who holds the 2 of Clubs" loop).
    /// Only top-level rules are checked after every action, so only they can loop like this.
    /// </summary>
    /// <summary>
    /// v0.46 (Opus, Old Maid "Offer"): conditions are checked after every action, so a rule that changes a variable
    /// twice (Set Target to game.Turn, then Advance Target) shows the value in between to every rule waiting on it:
    /// "Target = Turn: skip the turn" fired on every turn. finishFirst runs the rule as one step.
    /// </summary>
    private static void CheckStepsBetween(Context c, List<GameCheck> checks)
    {
        var variables = c.Game.Variables ?? new();
        string? NameOf(string? key) => variables.FirstOrDefault(v => v.Id.ToString() == key?.Trim()
            || string.Equals(v.Name.Trim(), key?.Trim(), StringComparison.OrdinalIgnoreCase))?.Name.Trim();
        static string Squeeze(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"\s+", "").ToLowerInvariant();
        var waits = c.AllRules().SelectMany(r => (r.Rule.Triggers ?? new())
                .Where(t => t.Id == (int)TriggerEnum.Condition)
                .SelectMany(t => t.Parameters ?? new()).Select(p => Squeeze(p.Value ?? "")))
            .ToList();
        var said = new HashSet<string>();
        foreach (var (rule, name) in c.AllRules())
        {
            if (rule.FinishFirst) continue;
            var actions = rule.Steps.ToList();
            for (var i = 0; i < actions.Count; i++)
            {
                // A copy: Set V to exactly game.W ...
                if (actions[i].Id != 6) continue;
                var parameters = actions[i].Parameters ?? new();
                var target = NameOf(parameters.FirstOrDefault(p => p.Id == 12)?.Value);
                var copied = System.Text.RegularExpressions.Regex.Match(parameters.FirstOrDefault(p => p.Id == 9)?.Value ?? "", @"^\s*game\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)\s*$");
                if (target == null || !copied.Success) continue;
                var source = copied.Groups[1].Value.Trim();
                // ... then V changed again in the same rule, while a condition waits for V = W
                var again = actions.Skip(i + 1).Any(a => a.Id is 6 or 7 or 8 or 9
                    && NameOf((a.Parameters ?? new()).FirstOrDefault(p => p.Id == 12)?.Value) == target);
                var pair = new[] { $"game.{target}=game.{source}", $"game.{source}=game.{target}" }.Select(Squeeze).ToArray();
                if (!again || !waits.Any(w => pair.Any(w.Contains))) continue;
                var message = $"{name} sets {target} to game.{source} and then changes it again, and rules check after every " +
                              $"action: for a moment game.{target} = game.{source}, and the rule waiting for that fires. Give the " +
                              "rule \"finishFirst\": true to make its actions one step.";
                if (said.Add(message)) checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning, message));
            }
        }
    }

    /// <summary>
    /// v0.46 (Opus, Old Maid "Offer", round 2): rules that start at the same moment are all decided then. Two rules
    /// on the same phase: the lower one reads the old value of what the upper one changes ("Target looped back to
    /// the turn: skip" fired on every turn, because the old Target was the new Turn). Each step needs its own phase.
    /// </summary>
    private static void CheckSameMoment(Context c, List<GameCheck> checks)
    {
        var variables = c.Game.Variables ?? new();
        var choices = variables.Where(v => v.Type == VariableTypeEnum.Enum).Select(v => v.Name.Trim()).ToList();
        string? NameOf(string? key) => variables.FirstOrDefault(v => v.Id.ToString() == key?.Trim()
            || string.Equals(v.Name.Trim(), key?.Trim(), StringComparison.OrdinalIgnoreCase))?.Name.Trim();
        // AllRules names a rule "Rule 6" or "Rule 6 (what it does)": top-level rules have no dot in the number
        var top = c.AllRules().Where(r => !r.Path.Split(' ', 3)[1].Contains('.')).ToList();
        string Condition(Rule rule) => string.Join(" and ", (rule.Triggers ?? new())
            .Where(t => t.Id == (int)TriggerEnum.Condition)
            .SelectMany(t => t.Parameters ?? new()).Select(p => p.Value ?? ""));
        HashSet<string> Gates(string condition) => System.Text.RegularExpressions.Regex.Matches(condition,
                @"\bgame\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)\s*=\s*([A-Za-z][\w ]*?)(?=\s+(?:and|or)\b|\s*\)|\s*$)")
            .Where(m => choices.Contains(m.Groups[1].Value.Trim(), StringComparer.OrdinalIgnoreCase))
            .Select(m => $"game.{m.Groups[1].Value.Trim()} = {m.Groups[2].Value.Trim()}").ToHashSet(StringComparer.OrdinalIgnoreCase);
        var said = new HashSet<string>();
        for (var i = 0; i < top.Count; i++)
        {
            var upper = top[i];
            var upperGates = Gates(Condition(upper.Rule));
            if (upperGates.Count == 0) continue;
            var changed = (upper.Rule.Actions ?? new()).Where(a => a.Id is 6 or 7 or 8 or 9)
                .Select(a => NameOf((a.Parameters ?? new()).FirstOrDefault(p => p.Id == 12)?.Value))
                .Where(n => n != null && !choices.Contains(n!, StringComparer.OrdinalIgnoreCase)).Distinct().ToList();
            for (var j = i + 1; j < top.Count; j++)
            {
                var lower = top[j];
                if (lower.Rule.Family != null && lower.Rule.Family == upper.Rule.Family) continue;
                var condition = Condition(lower.Rule);
                var gate = Gates(condition).FirstOrDefault(upperGates.Contains);
                if (gate == null) continue;
                foreach (var name in changed)
                {
                    if (!Expression.NamesRead(condition, c.FormulaNames).Contains(name)) continue;
                    string Number(string path) => path.Split(' ', 3)[1];
                    var message = $"Rule {Number(lower.Path)} reads {name} when {gate} starts, at the same moment as rule " +
                                  $"{Number(upper.Path)}, which changes {name}: both are decided then, so rule " +
                                  $"{Number(lower.Path)} sees the old {name}. If it should see the new one, give that step its " +
                                  "own phase (the upper rule sets the next phase as its last action).";
                    if (said.Add(message)) checks.Add(new(CheckSeverityEnum.Tip, message));
                }
            }
        }
    }

    private static void CheckContinuousLoops(Context c, List<GameCheck> checks)
    {
        var rules = c.Game.Rules ?? new();
        for (var i = 0; i < rules.Count; i++)
        {
            var rule = rules[i];
            var actions = new List<Action>();
            // v0.53: an inner rule waiting for an event the rule's own steps can't cause (a card move when no step
            // moves or shuffles cards; a button, a player action, the game start) never runs from this rule's own
            // chain, so the steps behind it can't keep the trigger true (Frontline: Card Moved inner rule + Add To)
            var anyMove = RuleItems.AllSteps(rule).Any(a => a.Id is (int)ActionEnum.MoveCard or (int)ActionEnum.ShuffleDeck);
            bool CantRun(Rule inner) => inner.Triggers is { Count: > 0 } triggers && triggers.All(t =>
                t.Id < 0 || t.Id == (int)TriggerEnum.GameStart || (t.Id == (int)TriggerEnum.CardMoved && !anyMove));
            void Collect(Rule r)
            {
                actions.AddRange(r.Steps);
                foreach (var inner in r.InnerRules.Where(i => !CantRun(i))) Collect(inner);
            }

            Collect(rule);
            if (actions.Count == 0) continue;

            var movesCards = actions.Any(a => a.Id is (int)ActionEnum.MoveCard or (int)ActionEnum.ShuffleDeck or (int)ActionEnum.SwapCards);
            var changedVariables = actions.SelectMany(a => VariablesIn(EngineRegistry.GetAction(a.Id)?.Definition, a.Parameters, c))
                .ToHashSet();

            foreach (var trigger in rule.Triggers ?? new())
            {
                if (trigger.Id < 0 || EngineRegistry.GetTrigger(trigger.Id)?.Definition is not { } definition) continue;
                var behavior = definition.Parameters.FirstOrDefault(p => p.Key == "triggerBehavior");
                if (behavior == null) continue;
                var value = trigger.Parameters?.FirstOrDefault(p => p.Id == behavior.Id)?.Value ?? behavior.Default;
                if (value != "1") continue; // On Change can't loop by itself
                // (v0.63: nor one that isn't filled in yet: it never fires, and what it misses is told)
                if (definition.Required.Concat(definition.ComesWith).Concat(NeededNow(definition, trigger.Parameters).Select(n => n.OneOf))
                    .Any(group => !IsGiven(group, trigger.Parameters))) continue;

                bool canChange;
                if (trigger.Id == (int)TriggerEnum.DeckCardCount)
                    canChange = movesCards;
                else if (trigger.Id == (int)TriggerEnum.Variable)
                    canChange = VariablesIn(definition, trigger.Parameters).Any(changedVariables.Contains);
                else
                {
                    var condition = trigger.Parameters?.FirstOrDefault(p =>
                        definition.Parameters.Any(d => d.Id == p.Id && d.Key == "condition"))?.Value ?? "";
                    var read = Expression.NamesRead(condition, c.FormulaNames);
                    var readsCards = System.Text.RegularExpressions.Regex.IsMatch(condition,
                                         @"\b(cards|rank|suit|total|adds)\s*\(|\.\s*(top|cards)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase) ||
                                     c.CardVariables.Any(read.Contains);
                    // A variable is read by its name after a dot (game.Turn, game.Turn.Hand): changing Turn changes both
                    var readVariables = (c.Game.Variables ?? new()).Where(v => read.Contains(v.Name.Trim())).Select(v => v.Id);
                    canChange = (readsCards && movesCards) || readVariables.Any(changedVariables.Contains);
                }

                if (canChange) continue;
                var name = string.IsNullOrWhiteSpace(rule.Description) ? $"Rule {i + 1}" : $"Rule {i + 1} ({rule.Description})";
                checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                    $"{name}: {definition.Display} is Continuous (it fires after every action while true) and the rule's " +
                    "actions can't make it false, so it keeps firing itself until the engine stops the chain. " +
                    "Set its Trigger Behavior to On Change."));
            }
        }
    }

    /// <summary>
    /// The variable ids an action or trigger names in its variable parameters. v0.53: with the game, a formula in a
    /// Variable box (lane.Damage) names every variable its column can hold.
    /// </summary>
    private static IEnumerable<int> VariablesIn(ElementDefinition? definition, List<Parameter>? parameters, Context? c = null)
    {
        if (definition == null) yield break;
        foreach (var parameter in parameters ?? new())
        {
            var def = definition.Parameters.FirstOrDefault(p => p.Id == parameter.Id);
            if (def?.OptionSource != OptionSources.Variables || def.Key == "order") continue;
            if (int.TryParse(parameter.Value, out var id))
                yield return id;
            else if (c != null && def.TakesFormula)
                foreach (var variable in c.StepVariables(parameter.Value))
                    yield return variable.Id;
        }
    }

    /// <summary>Event triggers (Game Start, buttons) only start top-level rules; in an inner rule they never match.</summary>
    private static void CheckInnerEvents(Context c, List<GameCheck> checks)
    {
        // v0.46: a rule started only by a press (a button, a player action) or an event has no card move for an
        // inner Card Moved to see: such an inner rule waits for a move that comes later, and never runs
        static bool StartedByPress(Rule rule) => rule.Triggers is { Count: > 0 } triggers && triggers.All(t =>
            t.Id < 0 || EngineRegistry.GetTrigger(t.Id)?.Definition is TriggerDefinition { Kind: TriggerKindEnum.Event });

        string? pressed = null;
        var said = new HashSet<string>();
        foreach (var (rule, path) in RuleItems.Numbered(c.Game.Rules))
        {
            var inner = path.Contains('.');
            if (!inner) pressed = StartedByPress(rule) ? path : null;
            // The copies of one inner rule in a "for each row" block are said once
            if (inner && !said.Add(path)) continue;
            if (inner && pressed != null && (rule.Triggers ?? new()).Any(t => t.Id == (int)TriggerEnum.CardMoved))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"Rule {path} waits for a card move, but it is inside rule {pressed}, which a button, a player " +
                    "action or the game start begins: inner rules see only what started their rule, and a press " +
                    "moves no card, so this rule never runs. A move made later needs a rule of its own (not inside another)."));
            if (!inner) continue;
            foreach (var trigger in rule.Triggers ?? new())
            {
                var definition = trigger.Id >= 0 ? EngineRegistry.GetTrigger(trigger.Id)?.Definition : null;
                if (trigger.Id >= 0 && definition?.Kind != TriggerKindEnum.Event) continue;
                checks.Add(new(CheckSeverityEnum.Error,
                    $"Rule {path}: {(trigger.Id < 0 ? "a button" : definition!.Display)} can't start an inner " +
                    "rule (inner rules only check conditions), so this rule never runs. Move its actions to " +
                    "the outer rule, or make it a rule of its own."));
            }
        }
    }

    /// <summary>Whether one of these settings has a value.</summary>
    private static bool IsGiven(int[] group, List<Parameter>? parameters) =>
        group.Any(id => !string.IsNullOrWhiteSpace(parameters?.FirstOrDefault(p => p.Id == id)?.Value));

    /// <summary>What the choices made in it need besides (Change List on Remove: its Items).</summary>
    private static IEnumerable<NeededWith> NeededNow(ElementDefinition definition, List<Parameter>? parameters) =>
        definition.NeedsWith.Where(n => n.Needs(parameters?.FirstOrDefault(p => p.Id == n.Choice)?.Value));

    private static void CheckParameters(Context c, string name, ElementDefinition definition, List<Parameter> parameters,
        List<GameCheck> checks)
    {
        // What the action or trigger can't work without (e.g. Move Cards with no target cell).
        foreach (var group in definition.Required)
        {
            if (IsGiven(group, parameters)) continue;
            var names = group.Select(id => definition.Parameters.FirstOrDefault(p => p.Id == id)?.Display ?? $"{id}")
                .Select(n => $"\"{n}\"");
            checks.Add(new(CheckSeverityEnum.Error,
                $"{name}: {definition.Display} needs {string.Join(" or ", names)}, so it can't run."));
        }

        // v0.63: the same for what only one of its choices needs
        foreach (var needed in NeededNow(definition, parameters).Where(n => n.Without != null && !IsGiven(n.OneOf, parameters)))
        {
            var chosen = parameters.First(p => p.Id == needed.Choice).Value?.Trim();
            var choice = definition.Parameters.First(p => p.Id == needed.Choice).Options.FirstOrDefault(o => $"{o.Value}" == chosen)?.Display ?? chosen;
            var names = needed.OneOf.Select(id => $"\"{definition.Parameters.First(p => p.Id == id).Display}\"");
            checks.Add(new(CheckSeverityEnum.Error,
                $"{name}: {definition.Display} with \"{choice}\" needs {string.Join(" or ", names)}, so {needed.Without}."));
        }

        foreach (var parameter in parameters ?? new())
        {
            var def = definition.Parameters.FirstOrDefault(p => p.Id == parameter.Id);
            if (def == null)
            {
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: {definition.Display} has no parameter {parameter.Id}."));
                continue;
            }

            var value = parameter.Value?.Trim() ?? "";
            var chance = definition is ActionDefinition; // v0.61: a step's box is worked out once; what starts a rule, again and again
            // (v0.63: a setting that comes with the step is there to be filled in, so saying its default is no extra)
            if (def.Default != null && value == def.Default && !definition.ComesWith.Any(g => g.Contains(def.Id)) && (definition.Key, def.Key) != ("timeLeft", "unit")) // (v0.60: "10 seconds": a unit is said)
                c.DefaultValues.Add(string.Join(" ", name.Split(' ').Take(2))); // "Rule 3.1"

            // v0.56: a choice there isn't (the engine then does what it does without the setting). End Game's "no one won" says
            // it in its own words (CheckWhoWonBoxes)
            if (def.Id != (int)ActionParameterEnum.NoWinner && def is { Type: ParameterTypeEnum.Select, OptionSource: null, Options.Count: > 0 } && value.Length > 0 &&
                def.Options.All(o => Convert.ToString(o.Value, System.Globalization.CultureInfo.InvariantCulture) != value))
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{name}: {definition.Display}'s \"{definition.NameOf(def)}\" is \"{value}\", which is none of its choices, so it counts as not set. " +
                    $"Pick one: {string.Join(", ", def.Options.Select(o => $"{o.Value} ({o.Display})"))}."));

            // v0.53: a variable picker holding text: a formula giving a variable, where the picker takes one
            if (def.OptionSource == OptionSources.Variables && Tables.VariableColumns.IsFormula(value))
            {
                CheckVariableBox(c, name, definition, def, value, checks);
                continue;
            }
            // v0.53: an id naming no variable (also what a formula reading a number column, lane.Points, becomes once the
            // rows are filled in)
            if (def.OptionSource == OptionSources.Variables && int.TryParse(value, out var variableId) &&
                !(c.Game.Variables ?? new()).Any(v => v.Id == variableId) && !c.Columns.All.Any(v => v.Id == variableId))
            {
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name}: {definition.Display}'s \"{def.Display}\" is {value}, which is no variable of the game. Pick one" +
                    (def.TakesFormula ? ", or write a formula reading a table's Variable column (lane.Damage; a number column gives a number, not a variable)." : ".")));
                continue;
            }

            // Set Variable on a Cards or Cell variable: its value is a cells setting (cells, game.Taken, from(game.Played))
            // (v0.53: or a formula giving one: what its column holds)
            var cellsValue = definition.Key == "setVariable" && def.Key == "value"
                ? c.StepVariables(c.VariableBox(parameters)).FirstOrDefault(v => v.Type is VariableTypeEnum.Cards or VariableTypeEnum.Cell)
                : null;
            if (cellsValue != null)
            {
                CheckPositions(c, name, $"Value of {cellsValue.Name}", value, checks, worksOut: true,
                    takesCards: cellsValue.Type == VariableTypeEnum.Cards, chance: chance);
                if (cellsValue.Type == VariableTypeEnum.Cell && PickCells.Parts(value).Count > 1)
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: {cellsValue.Name} holds one cell but is set to \"{value}\"."));
                if (c.Picks.Contains(cellsValue.Id))
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: Set Variable changes {cellsValue.Name}, which is a pick of the action that starts this rule. " +
                        "While that action's rules run it reads as the pick. Use another variable to keep cards for later."));
                continue;
            }

            // v0.59: choose one: the cards there are, and the one that is proposed
            if (definition.Id == (int)ActionEnum.Ask && (def.Id == (int)ActionParameterEnum.Cards || def.Id == (int)ActionParameterEnum.Default &&
                    c.StepVariables(c.VariableBox(parameters)).FirstOrDefault()?.Type == VariableTypeEnum.Cards))
            {
                CheckPositions(c, name, def.Display, value, checks, worksOut: true, takesCards: true, chance: chance);
                continue;
            }

            if (def.SeveralValues) continue; // v0.60: what nobody can vote for (GameChecker.Timers.cs, CheckVotes)

            var swaps = definition.Id == (int)ActionEnum.SwapCards && def.NamesCells;
            if (swaps || def.Key.Contains("position", StringComparison.OrdinalIgnoreCase))
            {
                // A rule action's cells can be worked out (v0.38): a Cell variable, from(game.Played), any formula giving
                // a cell. Move Cards' From and Change Visibility's At also take Cards variables (game.Taken).
                var worksOut = definition is ActionDefinition || def.TakesSeveral;
                // (v0.51: the cards of Set / Add To on a card variable and of Reset Card Variables too)
                var takesCards = (definition.Key == "moveCard" && def.Key.StartsWith("from")) || def.Key == "atPositions" || swaps;
                CheckPositions(c, name, def.Display, value, checks, worksOut, takesCards, chance);
                // "To Position" takes one cell; several go in "To Positions".
                if (def.Type != ParameterTypeEnum.Positions && !def.TakesSeveral && PickCells.Parts(value).Count > 1)
                {
                    var several = definition.Parameters.FirstOrDefault(p =>
                        p.Type == ParameterTypeEnum.Positions && def.CannotBeUsedWith.Contains(p.Id));
                    checks.Add(new(CheckSeverityEnum.Error,
                        $"{name}: \"{def.Display}\" takes one cell but has \"{value}\"" +
                        (several != null ? $"; put several cells in \"{several.Display}\" (parameter {several.Id})." : ".")));
                }
            }

            if (def.OptionSource is OptionSources.Players or OptionSources.PlayersOrMe)
                CheckPlayers(c, name, definition.NameOf(def), value, checks, chance, teamsToo: def.TakesTeams);
            if (def.TakesPlayers) CheckSpots(c, name, def.Display, value, checks);
            if (def.Id == (int)ActionParameterEnum.EffectText && definition is ActionDefinition) CheckEffectText(c, name, value, checks);

            // v0.46: Set Variable on a Player list takes a list ("-1,-2", "Seat 1, Seat 2", "game.Dealer, Seat 3"), each
            // part worked out on its own, as in play (the checker read "-1,-2,-3,-4" as one formula and refused it)
            var playerListValue = definition.Key == "setVariable" && def.Key == "value" &&
                                  c.StepVariables(c.VariableBox(parameters)).Any(v => v.Type == VariableTypeEnum.PlayerList);
            var isFormula = def.Key is "condition" ||
                            (def.Type == ParameterTypeEnum.VariableValue || def.Key is "value" or "steps" or "player" or "cardCount" || (def.Key == "seconds" && definition.Key is "startTimer" or "changeTimer") || (def.Key == "left" && definition.Key == "timeLeft"))
                            && Expression.LooksLikeFormula(value);
            if (playerListValue)
                foreach (var part in PickCells.Parts(value).Where(Expression.LooksLikeFormula))
                    CheckFormula(c, name, part, checks, listPlace: true, chance: chance);
            else if (isFormula) CheckFormula(c, name, value, checks, chance: chance);
            // Move Cards' Which Cards is decided card by card: "here" is the card (and its cell).
            // (Sort Cards' Sort By and Then By too.)
            if (def.Key is "which" or "by" or "thenBy") CheckFormula(c, name, value, checks, hereAllowed: true, chance: chance && def.Key != "which");

            // Show Message: the {formula} parts of the text and title.
            // (v0.57: a color, an icon or a sound: Checks/GameChecker.Look.cs)
            if (def.Picker != null) CheckPicked(c, name, definition, def, value, checks);
            if (def.Key is "text" or "title" || (def.Key == "question" && definition.Key == "vote") || def.Picker != null && Appearance.PickedValue.WithoutBraces(value) == value)
                foreach (System.Text.RegularExpressions.Match m in
                         System.Text.RegularExpressions.Regex.Matches(value, @"\{([^{}]*)\}"))
                    if (m.Groups[1].Value.Trim().Length > 0)
                        CheckFormula(c, name, m.Groups[1].Value.Trim(), checks, chance: chance);
        }
    }

    /// <param name="worksOut">A rule action's cells: a part that isn't a number is a formula giving a cell.</param>
    /// <param name="takesCards">The setting also takes Cards variables (game.Taken).</param>
    private static void CheckPositions(Context c, string name, string label, string value, List<GameCheck> checks,
        bool worksOut = false, bool takesCards = false, bool chance = false)
    {
        foreach (var part in PickCells.Parts(value))
        {
            if (!int.TryParse(part, out var cell))
            {
                if (!worksOut)
                {
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{label}\" has \"{part}\", which is not a cell number."));
                    continue;
                }

                // A formula of only written numbers is as fixed as a number (v0.45)
                if (Expression.FixedNumber(part) is { } worked)
                {
                    if (worked < 0 || worked >= c.CellCount)
                        checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{label}\" uses cell {worked} ({part}), outside the board."));
                    else
                        c.ReferencedCells.Add((int)worked);
                    continue;
                }

                CheckFormula(c, name, part, checks, listPlace: true, chance: chance);
                // Cards where only a cell fits (Move Cards' To, Shuffle Deck, Sort Cards, a Cell variable's value)
                if (Expression.IsCardsVariable(part, c.Schema))
                {
                    if (!takesCards)
                        checks.Add(new(CheckSeverityEnum.Error,
                            $"{name}: \"{label}\" takes a cell, and {part} names cards. For the cell a card was " +
                            $"picked from write from({part.Trim()})."));
                    continue;
                }

                // v0.50: what the part gives must be a cell (or a number, or a list of them); where cards fit, cards
                // too (v0.51: moved, changed, cell(3).cards.where(...), as Change Visibility and the card variable steps read them)
                var gives = Expression.TypeOf(part, c.Schema, c.FormulaNames, words: c.Words);
                var one = gives.Kind == FormulaKind.List ? gives.Item ?? FormulaType.Unknown : gives;
                if (takesCards && one.Kind == FormulaKind.Card) continue;
                if (one.Kind is not (FormulaKind.Unknown or FormulaKind.Cell or FormulaKind.Number))
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{label}\" takes cells, and {part} gives {gives.Words}.", c.PlaceOf(part)));
            }
            else if (cell < 0 || cell >= c.CellCount)
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{label}\" uses cell {cell}, outside the board."));
            else
                c.ReferencedCells.Add(cell);
        }
    }

    private static void CheckPlayers(Context c, string name, string label, string value, List<GameCheck> checks, bool chance = false, bool teamsToo = false)
    {
        foreach (var part in PickCells.Parts(value))
        {
            var known = teamsToo && (c.Game.Teams ?? new()).Any(t => Names.OneName.SameWords(t.Name, part)) ||
                        string.Equals(part, "me", StringComparison.OrdinalIgnoreCase) ||
                        (int.TryParse(part, out var id) && c.Game.Players.Any(p => p.Id == id)) ||
                        c.Game.Players.Any(p => Names.OneName.SameWords(p.Role, part));
            if (known) continue;
            // Worked out (v0.45): a Player or Player list variable, a table's column of players, a formula
            if (!Expression.LooksLikeFormula(part))
            {
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{label}\" has \"{part}\", which is not a player." +
                                                        ((c.Game.Teams ?? new()).Any(t => Names.OneName.SameWords(t.Name, part)) && label.StartsWith("Who won")
                                                            ? $" \"{part}\" is a team: it goes in \"Who won: teams\"."
                                                            : Names.CloseNames.DidYouMean(part, c.Game.Players.Select(p => p.Role)))));
                continue;
            }

            CheckFormula(c, name, part, checks, listPlace: true, chance: chance);
            // v0.50: what the part gives must be a player (or a list of them)
            var gives = Expression.TypeOf(part, c.Schema, c.FormulaNames, words: c.Words);
            var one = gives.Kind == FormulaKind.List ? gives.Item ?? FormulaType.Unknown : gives;
            if (one.Kind is not (FormulaKind.Unknown or FormulaKind.Player or FormulaKind.Text) && !(teamsToo && one.Kind == FormulaKind.Team))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: \"{label}\" takes players{(teamsToo ? " or teams" : "")}, and {part} gives {gives.Words}.", c.PlaceOf(part)));
        }
    }

    /// <param name="hereAllowed">Move permission conditions and Which Cards only: "here" is the cell (and card) being checked.</param>
    /// <param name="listPlace">The formula stands where a list goes (a part of a cells setting): a table's column is every row's.</param>
    /// <param name="row">The table whose cell the formula is (v0.45): its own columns mean the row being worked out.</param>
    /// <param name="variableBox">v0.53: a step's Variable box: the formula may give a variable itself (lane.Damage).</param>
    /// <param name="chance">v0.61: the formula is worked out once, when it is needed (a step's box, a starting value), so it may ask chance.</param>
    private static void CheckFormula(Context c, string name, string formula, List<GameCheck> checks,
        bool hereAllowed = false, bool listPlace = false, Tables.GameTable? row = null, bool variableBox = false, bool chance = false)
    {
        if (string.IsNullOrWhiteSpace(formula)) return; // (v0.63: not written yet; what can't do without it says so)
        if (!chance && Expression.ChanceIn(formula, c.Schema, c.FormulaNames, row) is { } asks)
            checks.Add(new(CheckSeverityEnum.Error, $"{name}: formula \"{formula}\": {Expression.NoChance(asks)}", c.PlaceOf(formula)));
        if (!hereAllowed && Expression.UsesHere(formula))
            checks.Add(new(CheckSeverityEnum.Error, $"{name}: formula \"{formula}\" uses \"here\", which only has a " +
                                                    "meaning in a move permission's condition, Move Cards' Which Cards or Sort Cards (the card being checked)."));
        try
        {
            foreach (var variable in Expression.Check(formula, c.FormulaNames, c.Schema.FunctionNames))
            {
                if (!c.VariableNames.Contains(variable.ToLowerInvariant()) && !c.ColumnNames.Contains(variable.ToLowerInvariant()) && !IsTimer(c.Game, variable))
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: formula \"{formula}\" uses game.{variable}, which is not a variable of the game." +
                                                            Names.CloseNames.DidYouMean(variable, (c.Game.Variables ?? new()).Where(v => v.Scope == VariableScopeEnum.Game).Select(v => v.Name.Trim())),
                        c.PlaceOf(formula)));
                CheckPickRead(c, name, formula, variable, checks);
            }

            CheckColumnReads(c, name, formula, checks, listPlace, row);

            // cell(17).top.Points: a card variable of the top card at a cell. (A Cards variable read as
            // game.Played.first is a game variable above; a table's cell, row.Spot.top, is told by its type.)
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(formula,
                         @"\bcell\s*\(\s*(-?\d+)\s*\)\s*\.\s*top\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)"))
            {
                if (!c.CardVariables.Contains(m.Groups[2].Value.ToLowerInvariant())) continue;
                var cell = int.Parse(m.Groups[1].Value);
                if (cell < 0 || cell >= c.CellCount)
                    checks.Add(new(CheckSeverityEnum.Error, $"{name}: {m.Value} uses cell {cell}, outside the board.", c.PlaceOf(formula)));
                else
                {
                    c.ReferencedCells.Add(cell);
                    c.SingleCardReads.Add(cell);
                }
            }
        }
        catch (ExpressionException e)
        {
            // v0.50: a game written before v0.50 has [ ] in many formulas: the first few are named, then one summary
            if (e.Message == Expression.Brackets && ++c.BracketFormulas > 5) return;
            // A function that is not there is a missing name too (v0.49): it gets the field to go to
            checks.Add(new(CheckSeverityEnum.Error, $"{name}: formula \"{formula}\": {e.Message}{FormulaHint(c, formula)}",
                e.Message.StartsWith("Unknown function ") ? c.PlaceOf(formula) : null));
            return;
        }

        // v0.47: what can't work because of its types (a name a card doesn't have after its dot, a card where a
        // number goes, a wrong value for one of the game's own functions)
        // (v0.49: with the field to go to, as a missing name has)
        foreach (var problem in Expression.TypeProblems(formula, c.Schema, c.FormulaNames, row, c.Words, variableBox))
            checks.Add(new(CheckSeverityEnum.Error, $"{name}: formula \"{formula}\": {problem}", c.PlaceOf(formula)));

        // A formula that reads fine can still compare a choice variable with a choice it doesn't have
        if (UnknownChoice(c, formula) is { } unknown)
            checks.Add(new(CheckSeverityEnum.Error, $"{name}: formula \"{formula}\": {unknown}", c.PlaceOf(formula)));

        // v0.46: rank()/suit() give a count; comparing one with a card's rank or suit is true only by luck (Opus,
        // (v0.50: the other side is one chain of names, game.Meld.first.Rank, never words joined by and/or)
        // Old Maid "Offer" round 4: a pair could be discarded only when it was a pair of 2s)
        if (System.Text.RegularExpressions.Regex.IsMatch(formula,
                @"\.\s*(?:Rank|Suit|Number|Colour|Color)\s*(?:=|<>)\s*(?:rank|suit)\s*\(|\b(?:rank|suit)\s*\([^()]*\)\s*(?:=|<>)\s*[\p{L}_][\p{L}\p{N}_]*(?:\([^()]*\))?(?:\s*\.\s*[\p{L}_][\p{L}\p{N}_]*(?:\([^()]*\))?)*?\s*\.\s*(?:Rank|Suit|Number|Colour|Color)\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            checks.Add(new(CheckSeverityEnum.Warning, $"{name}: formula \"{formula}\" compares a card's rank or suit with " +
                                                      "rank(...) or suit(...), which give how many cards match (a number): " +
                                                      "write rank(cells, cell(7).top.Rank) = 2 to ask for two of that rank."));
    }

    /// <summary>
    /// v0.46: what an AI most often got wrong in a formula that can't be read: a choice the variable doesn't have
    /// (the reader stops at its second word).
    /// </summary>
    private static string FormulaHint(Context c, string formula) =>
        UnknownChoice(c, formula) is { } unknown ? " " + unknown : "";

    /// <summary>
    /// v0.46: "game.Phase = Playing" where Playing is not one of Phase's choices. A one-word name still reads as a
    /// formula, so it only failed while playing (Opus, Old Maid "Offer" round 3: every move permission).
    /// </summary>
    private static string? UnknownChoice(Context c, string formula)
    {
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(formula,
                     @"\.\s*([\p{L}_][\p{L}\p{N}_]*)\s*(?:=|<>)\s*([A-Za-z][\w ]*?)(?=\s+(?:and|or)\b|\s*\)|\s*$)"))
        {
            var variable = (c.Game.Variables ?? new()).FirstOrDefault(v =>
                v.Type == VariableTypeEnum.Enum && string.Equals(v.Name.Trim(), m.Groups[1].Value.Trim(), StringComparison.OrdinalIgnoreCase));
            var options = variable?.Options?.Select(o => o.Name.Trim()).ToList();
            var text = m.Groups[2].Value.Trim();
            // v0.47: the named item of a list (suits.any(s => game.Lead = s)) is a value, not a choice written out
            if (System.Text.RegularExpressions.Regex.IsMatch(formula, $@"\b{System.Text.RegularExpressions.Regex.Escape(text)}\s*=>")) continue;
            if (options is { Count: > 0 } && !options.Contains(text, StringComparer.OrdinalIgnoreCase))
                return $"\"{text}\" is not one of {variable!.Name.Trim()}'s choices ({string.Join(", ", options)}): use one of them, or add it to them if the game needs it." +
                       Names.CloseNames.DidYouMean(text, options);
        }
        return null;
    }

    /// <summary>
    /// A formula reads a variable that only a pick fills, in a place where that pick isn't in play: it is empty
    /// there. Fine when some rule also stores into it (Set Variable).
    /// </summary>
    private static void CheckPickRead(Context c, string name, string formula, string variable, List<GameCheck> checks)
    {
        if (c.CardsOrCell(variable) is not { } def || c.Picks.Contains(def.Id)) return;
        var actions = c.FilledBy(def.Id);
        if (actions.Count == 0 || c.SetByARule(def.Id)) return;
        var by = string.Join(" and ", actions.Select(a => $"\"{a.Name}\"").Distinct().Take(3));
        checks.Add(c.InRule
            ? new GameCheck(CheckSeverityEnum.Warning,
                $"{name}: formula \"{formula}\" reads game.{def.Name.Trim()}, a pick of {by}, but this rule isn't started by " +
                "that action. A pick can be read only while its action's rules run (and the rules they set off); " +
                "anywhere else it is empty. To keep cards for later, a rule of the action copies them into another variable.")
            : new GameCheck(CheckSeverityEnum.Error,
                $"{name}: formula \"{formula}\" reads game.{def.Name.Trim()}, a pick of {by}. A pick has a value only while " +
                "the player is picking and while the action's rules run, so here it is always empty."));
    }

    /// <summary>A Move Cards visibility that only repeats the target cells' own visibility.</summary>
    private static void CheckMoveVisibility(Context c, string name, Action action, List<GameCheck> checks)
    {
        var visibility = action.Parameters.FirstOrDefault(p => p.Id == (int)ActionParameterEnum.Visibility)?.Value?.Trim();
        if (visibility is not ("2" or "3")) return;

        var targets = (action.Parameters.FirstOrDefault(p => p.Id == (int)ActionParameterEnum.ToPosition)?.Value ??
                       action.Parameters.FirstOrDefault(p => p.Id == (int)ActionParameterEnum.ToPositions)?.Value ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => int.TryParse(t, out var n) ? n : -1).ToList();
        if (targets.Count == 0 || targets.Contains(-1)) return; // a cell that is worked out: not known here

        if (targets.All(t => CellVisibility(c, t).ToString() == visibility))
            c.RepeatedVisibility.Add(string.Join(" ", name.Split(' ').Take(2))); // "Rule 2.1"
    }

    private static void CheckButtons(Context c, List<GameCheck> checks)
    {
        // How many buttons one player has in front of them all the time.
        foreach (var player in c.Game.Players)
        {
            var alwaysThere = c.Game.ManualTriggers.Count(b => b.IsButton && b.VisibleTo.Contains(player.Id) &&
                                                               string.IsNullOrWhiteSpace(b.AvailableWhen));
            if (alwaysThere > MaxButtonsSeenAtOnce)
                checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                    $"{player.Role} always sees {alwaysThere} buttons. Give some an \"available when\" condition and " +
                    "hide them while unavailable, so only the buttons that matter right now show."));
        }

        foreach (var button in c.Game.ManualTriggers)
        {
            // A reset / deal / "X wins" button anyone can press at any time breaks the game when pressed by mistake.
            if (string.IsNullOrWhiteSpace(button.AvailableWhen) && button.VisibleTo.Count > 1 && IsResetLike(c, button))
                checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                    $"Button \"{button.Name}\" resets, deals or decides the game, and every player can press it at any " +
                    "time. Give it an \"available when\" condition (e.g. the dealer only, or game.Phase = Over)."));

            if (!string.IsNullOrWhiteSpace(button.AvailableWhen))
                CheckFormula(c, $"Button \"{button.Name}\" (available when)", button.AvailableWhen, checks);
            if (!string.IsNullOrWhiteSpace(button.ShownWhen))
                CheckFormula(c, $"Button \"{button.Name}\" (shown when)", button.ShownWhen, checks);

            if (c.AllRules().All(r => r.Rule.Triggers?.All(t => t.Id != button.Id) ?? true))
                checks.Add(new(CheckSeverityEnum.Warning, $"Button \"{button.Name}\" has no rule, so it does nothing."));

            CheckPicks(c, button, checks);
        }
    }

    /// <summary>A player action's picks (v0.38): its cells, its formulas, and that it can be started at all.</summary>
    private static void CheckPicks(Context c, Models.CreateGame.Classes.ManualTrigger action, List<GameCheck> checks)
    {
        var name = $"Action \"{action.Name}\"";
        if (!action.IsButton)
        {
            var click = action.StartsWith == Models.CreateGame.Classes.ActionStartEnum.DoubleClick ? "double click" : "click";
            if (action.Picks.Count == 0)
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name} starts with a {click} on a card but asks for no cards. Give it a pick: the card (or, for a click, the cell) that is clicked."));
            else if (action.Picks[0].IsCell && action.StartsWith == Models.CreateGame.Classes.ActionStartEnum.DoubleClick)
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{name} starts with a double click on a card, so its first pick must be cards, not a cell. A click can start with a cell."));
        }

        if (action.Picks.Count == 0)
        {
            if (!string.IsNullOrWhiteSpace(action.ReadyWhen) || action.AlwaysConfirm)
                checks.Add(new(CheckSeverityEnum.Warning,
                    $"{name} has \"ready when\" or \"always confirm\" but asks for no cards, so they do nothing."));
            return;
        }

        c.Picks = Context.PickVariablesOf(action);
        for (var i = 0; i < action.Picks.Count; i++)
        {
            var pick = action.Picks[i];
            var variable = (c.Game.Variables ?? new()).FirstOrDefault(v => v.Id == pick.Variable);
            var pickName = $"{name}, pick {i + 1}" + (variable != null ? $" ({variable.Name})" : "");
            if (variable is not { Type: VariableTypeEnum.Cards or VariableTypeEnum.Cell })
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{pickName}: " + (variable == null ? "it has no variable" : $"its variable is a {TypeName(variable.Type)} variable") +
                    ". A pick fills a Cards variable (the player picks cards) or a Cell variable (the player picks a " +
                    "cell); the action's rules read the pick by that name."));
            else if (action.Picks.Take(i).Any(p => p.Variable == pick.Variable))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{pickName}: two picks of this action fill {variable.Name}. Give each pick its own variable."));

            foreach (var cell in pick.From)
            {
                if (cell < 0 || cell >= c.CellCount)
                    checks.Add(new(CheckSeverityEnum.Error, $"{pickName}: \"from\" uses cell {cell}, outside the board."));
                else
                    c.ReferencedCells.Add(cell);
            }

            if (!pick.IsCell && (pick.Min < 0 || pick.Max < 0 || (pick.Max > 0 && pick.Min > pick.Max)))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"{pickName}: asks for at least {pick.Min} and at most {pick.Max} cards, which can't be done " +
                    "(at most 0 means any number)."));
            if (!string.IsNullOrWhiteSpace(pick.Which))
                CheckFormula(c, $"{pickName} (which)", pick.Which, checks, hereAllowed: true);
            foreach (System.Text.RegularExpressions.Match m in
                     System.Text.RegularExpressions.Regex.Matches(pick.Prompt ?? "", @"\{([^{}]*)\}"))
                if (m.Groups[1].Value.Trim().Length > 0)
                    CheckFormula(c, $"{pickName} (prompt)", m.Groups[1].Value.Trim(), checks);
            CheckReason(c, pickName, pick.Reason, checks, pick.IsCell ? "this pick takes a cell, not a card."
                : string.IsNullOrWhiteSpace(pick.Which) ? "without \"Which\" the pick takes every card." : null);
        }

        // The finish rule: without Ready when or Always confirm, an action ends by itself only when its last pick is full
        if (!action.AlwaysConfirm && string.IsNullOrWhiteSpace(action.ReadyWhen) && action.Picks[^1] is { IsCell: false, Max: <= 0 })
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{name}: its last pick takes any number of cards, so the player ends it with a confirm button. " +
                "Fill in \"ready when\" if it should end by itself."));

        CheckClickAgainstHandMoves(c, action, name, checks);

        if (!string.IsNullOrWhiteSpace(action.ReadyWhen))
            CheckFormula(c, $"{name} (ready when)", action.ReadyWhen, checks);
        c.Picks = new();
    }

    /// <summary>
    /// A click on a card that also means "move this card by hand": the player gets a small menu every time. Reported
    /// when an action that starts with a click takes its first card from a cell the same player may take cards
    /// from by hand, unless both are limited by a condition (then they are most likely never open together).
    /// </summary>
    private static void CheckClickAgainstHandMoves(Context c, Models.CreateGame.Classes.ManualTrigger action, string name,
        List<GameCheck> checks)
    {
        if (action.IsButton || action.Picks.Count == 0 || action.Picks[0].IsCell) return;
        var settings = c.Game.Permissions;
        var permissionsOn = settings is { IsEmpty: false }; // (written lines count, whatever the list of modules says)
        var cells = action.Picks[0].From.Count > 0
            ? action.Picks[0].From.Where(cell => cell >= 0 && cell < c.CellCount).ToList()
            : Enumerable.Range(0, c.CellCount).Where(cell => !(c.Game.Grid.GetValueOrDefault(cell)?.Unused ?? false)).ToList();
        var conditional = !string.IsNullOrWhiteSpace(action.AvailableWhen);

        bool MayTake(Player player, int cell)
        {
            if (!permissionsOn) return true;
            // The lowest entry about this player, taking and this cell decides; a conditional one may or may not count
            foreach (var entry in Enumerable.Reverse(settings!.Entries))
            {
                if (!entry.Covers(PermissionDirectionEnum.TakeFrom) || !entry.IsAbout(player.Id, player.TeamId)) continue;
                if (Tables.RefLists.Names(entry.Cells) && !entry.Cells.Contains(cell)) continue;
                var always = string.IsNullOrWhiteSpace(entry.When);
                if (entry.Effect == PermissionEffectEnum.Allow && (always || !conditional)) return true;
                if (always) return false;
            }

            return !settings.DenyByDefault;
        }

        var clash = c.Game.Players.Where(p => action.VisibleTo.Contains(p.Id))
            .Select(p => (Player: p, Cells: cells.Where(cell => MayTake(p, cell)).ToList()))
            .FirstOrDefault(x => x.Cells.Count > 0);
        if (clash.Player == null) return;
        var click = action.StartsWith == Models.CreateGame.Classes.ActionStartEnum.DoubleClick ? "double click" : "click";
        var where = clash.Cells.Count > 6 ? $"{clash.Cells.Count} cells" : $"cell{(clash.Cells.Count == 1 ? "" : "s")} {string.Join(", ", clash.Cells)}";
        checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
            $"{name} starts with a {click} on a card in {where}, and {clash.Player.Role} may also move those cards by hand. " +
            "A click then means two things, and the player is asked which with a small menu each time. In Move " +
            "Permissions, deny taking from those cells by hand; leave it only if both are wanted."));
    }

    /// <summary>
    /// Whether a button restarts or decides the game: its name says so (win, reset, new round, deal...), it sets a
    /// variable for everyone (reset scores), or it gathers cards from many cells and shuffles (a redeal).
    /// </summary>
    private static bool IsResetLike(Context c, Models.CreateGame.Classes.ManualTrigger button)
    {
        var name = button.Name.ToLowerInvariant();
        if (new[] { "win", "won", "reset", "restart", "new game", "new round", "new hand", "deal" }.Any(name.Contains))
            return true;
        foreach (var (rule, _) in c.AllRules().Where(r => r.Rule.Triggers?.Any(t => t.Id == button.Id) == true))
        {
            var actions = rule.Steps.ToList();
            var setsForEveryone = actions.Any(a => a.Id == (int)ActionEnum.SetVariable &&
                                                   a.Parameters.All(p => p.Id != (int)ActionParameterEnum.Players &&
                                                                         p.Id != (int)ActionParameterEnum.Teams));
            var gathers = actions.Any(a => a.Id == (int)ActionEnum.MoveCard && a.Parameters.Any(p =>
                p.Id == (int)ActionParameterEnum.FromPositions && (p.Value ?? "").Split(',').Length >= 4));
            if (setsForEveryone || (gathers && actions.Any(a => a.Id == (int)ActionEnum.ShuffleDeck)))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Card variables: allowed types, no clash with the built-ins, and values that work for every card
    /// (worked out by the engine on the starting deck).
    /// </summary>
    private static void CheckCardVariables(Context c, List<GameCheck> checks)
    {
        var all = c.Game.Variables ?? new();
        foreach (var variable in all)
        {
            if (c.Columns.All.Any(d => string.Equals(d.Name, variable.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"Variable \"{variable.Name}\": the name is taken by the card variable " +
                    $"{variable.Name.Trim()} every game starts with; rename one of them (or switch that one off " +
                    "on the Deck page)."));
            if (variable.Scope != VariableScopeEnum.Card && variable.Exceptions.Count > 0)
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"Variable \"{variable.Name}\" has card exceptions but isn't a card variable; they are ignored."));
        }

        CheckCardColumns(c, checks);
        CheckCardShows(c, checks);

        foreach (var variable in all.Where(v => v.Type is VariableTypeEnum.Cards or VariableTypeEnum.Cell &&
                                                v.Scope != VariableScopeEnum.Game))
            checks.Add(new(CheckSeverityEnum.Error,
                $"Variable \"{variable.Name}\": a {TypeName(variable.Type)} variable is one for the whole game " +
                "(scope Game), not one per player, team or card."));

        var cardVariables = all.Where(v => v.Scope == VariableScopeEnum.Card).ToList();
        foreach (var variable in cardVariables.Where(v => v.Type is VariableTypeEnum.Player or VariableTypeEnum.PlayerList))
            checks.Add(new(CheckSeverityEnum.Error,
                $"Card variable \"{variable.Name}\": a card can hold a Number, Yes/No or Choice, not a {variable.Type}."));

        var cardIds = cardVariables.Select(v => v.Id).ToHashSet();
        var strayPins = c.Game.StartingDeck.Sum(card => (card.Values ?? new()).Keys.Count(id => !cardIds.Contains(id)));
        if (strayPins > 0)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{strayPins} card values typed by hand belong to variables that aren't card variables (any more); " +
                "they are ignored."));

        if ((cardVariables.Count == 0 && !c.Columns.OwnColor) || c.Game.StartingDeck.Count == 0) return;
        foreach (var problem in CardValueReport.For(c.Game).Problems)
            checks.Add(new(CheckSeverityEnum.Error, problem));
    }

    /// <summary>
    /// The default card variables as the game changed them: sound lists of choices, every deck card uses choices
    /// that exist, and no choice the game added is left without a card.
    /// </summary>
    private static void CheckCardColumns(Context c, List<GameCheck> checks)
    {
        if (!c.Columns.Changed) return;
        foreach (var problem in c.Columns.Problems())
            checks.Add(new(CheckSeverityEnum.Error, problem));

        foreach (var (def, pick, what) in new (VariableDefinition?, Func<Models.CreateGame.Classes.Card, int>, string)[]
                 {
                     (c.Columns.Rank, card => card.Value, "value"),
                     (c.Columns.Suit, card => card.Suit, "suit"),
                 })
        {
            if (def == null) continue;
            var known = def.Options.Select(o => o.Id).ToHashSet();
            var strangers = c.Game.StartingDeck.Select(pick).Where(id => !known.Contains(id)).Distinct().OrderBy(id => id).ToList();
            if (strangers.Count > 0)
                checks.Add(new(CheckSeverityEnum.Error,
                    $"The deck has cards with the {what} {string.Join(", ", strangers)}, which {def.Name} doesn't list " +
                    $"(its choices: {string.Join(", ", def.Options.Select(o => $"{o.Id} = {o.Name}"))}). Add the choice or " +
                    "change those cards."));

            var used = c.Game.StartingDeck.Select(pick).ToHashSet();
            var unused = def.Options.Where(o => o.Id > 100 && !used.Contains(o.Id)).Select(o => o.Name).ToList();
            if (unused.Count > 0 && c.Game.StartingDeck.Count > 0)
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"{def.Name}: no card in the deck is {string.Join(", ", unused)}. Add those cards or remove " +
                    (unused.Count == 1 ? "the choice." : "the choices.")));
        }
    }

    /// <summary>Every player should have a cell only they (or their team) can see: their hand.</summary>
    private static void CheckPrivateCells(Context c, List<GameCheck> checks)
    {
        foreach (var player in c.Game.Players)
        {
            var hasPrivate = c.Game.Grid.Values.Any(cell =>
                (int)cell.Visibility == 4 &&
                (cell.VisibleTo.Contains(player.Id) || (player.TeamId is { } t && cell.VisibleToTeams.Contains(t))));
            if (!hasPrivate)
                checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                    $"{player.Role} has no cell only they can see. If they hold a hand, make those cells visible to " +
                    $"{player.Role} (Specific). Ignore this for games where players don't see their own cards."));

            foreach (var (id, cell) in c.Game.Grid)
            {
                var label = cell.Label ?? "";
                if ((int)cell.Visibility == 3 &&
                    label.Contains(player.Role, StringComparison.OrdinalIgnoreCase) &&
                    label.Contains("hand", StringComparison.OrdinalIgnoreCase))
                    checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                        $"Cell {id} (\"{label}\") is hidden from everyone, {player.Role} included."));
            }
        }
    }

    /// <summary>
    /// Board symmetry: every used cell (labelled or used by a rule) should have a used partner on the
    /// opposite side (the board turned 180°), so every player sees the same layout from their seat.
    /// </summary>
    private static void CheckSymmetry(Context c, List<GameCheck> checks)
    {
        if (c.Game.Players.Count < 2 || c.CellCount == 0) return;

        var used = c.ReferencedCells
            .Concat(c.Game.Grid.Where(kv => !string.IsNullOrWhiteSpace(kv.Value.Label)).Select(kv => kv.Key))
            .Where(i => i >= 0 && i < c.CellCount)
            .ToHashSet();

        // A merged cell takes up every square of its area (v0.35): a hand along the bottom faces one along the top
        // even though their corner cells aren't opposite each other. A covered square counts as its area's cell.
        var areas = Cells.CellAreas.Resolve(c.Game.Width, c.Game.Height, c.Game.Grid);
        var owner = new Dictionary<int, int>();
        foreach (var area in areas.Areas.Where(a => used.Contains(a.Cell)))
        foreach (var square in area.Covered)
        {
            owner[square] = area.Cell;
            used.Add(square);
        }

        // A player's own cell must face another player's own cell; a shared cell must face a shared cell.
        bool IsPrivate(int cell) => c.Game.Grid.TryGetValue(owner.GetValueOrDefault(cell, cell), out var item) &&
                                    (int)item.Visibility == 4;
        // Where the starting deck lands (often the one draw pile) needs no partner, but it is one for the cell across
        bool IsStart(int cell) => owner.GetValueOrDefault(cell, cell) == c.Game.StartingPosition;
        var lonely = used.Where(i => !used.Contains(c.CellCount - 1 - i) && !IsStart(i))
            .Select(i => owner.GetValueOrDefault(i, i)).Distinct().OrderBy(i => i).ToList();
        var mismatched = used
            .Where(i => used.Contains(c.CellCount - 1 - i) && i < c.CellCount - 1 - i)
            .Where(i => IsPrivate(i) != IsPrivate(c.CellCount - 1 - i) && !IsStart(i) && !IsStart(c.CellCount - 1 - i))
            .Select(i => owner.GetValueOrDefault(i, i)).Distinct()
            .OrderBy(i => i)
            .ToList();

        // A tip, never a warning: many games are lopsided on purpose (a dealer side, team piles, one burn pile).
        if (lonely.Count > 0)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"The board isn't symmetric: cells {string.Join(", ", lonely.Take(8))}" +
                $"{(lonely.Count > 8 ? ", …" : "")} have no matching cell on the opposite side. A player's area usually matches " +
                "the opponent's turned half round about the board's centre (what is bottom-left for one is top-right for the " +
                "other); shared cells sit in the middle. Ignore this if the layout is on purpose."));
        if (mismatched.Count > 0)
            checks.Add(new(CheckSeverityEnum.Tip,
                "The board isn't symmetric: " + string.Join(", ", mismatched.Take(6).Select(i =>
                    $"cell {i} ({(IsPrivate(i) ? "a player's own" : "shared")}) faces cell {c.CellCount - 1 - i} " +
                    $"({(IsPrivate(c.CellCount - 1 - i) ? "a player's own" : "shared")})")) +
                ". Each player's area usually faces the opponent's area; ignore this if the layout is on purpose."));
    }

    /// <summary>Above this many rows (as one seat sees the board) the cards get small on a laptop.</summary>
    private const int MaxRowsSeen = 7;

    /// <summary>
    /// Board size (v0.35): every row makes all the cards smaller, so two tips. Empty edges: rows or columns at a side
    /// of the board that nothing uses (counted from each side on its own), and (v0.54) empty ones in between. Rows seen: players on the left and right
    /// see the board turned a quarter, so its width is their height. Tips only: shrinking a board renumbers its
    /// cells, which a quick fix shouldn't attempt.
    /// </summary>
    private static void CheckBoardSize(Context c, List<GameCheck> checks)
    {
        int width = c.Game.Width, height = c.Game.Height;
        if (width <= 0 || height <= 0) return;

        var used = c.ReferencedCells
            .Concat(c.Game.Grid.Where(kv => !kv.Value.Unused && !string.IsNullOrWhiteSpace(kv.Value.Label)).Select(kv => kv.Key))
            .Append(c.Game.StartingPosition)
            .Where(i => i >= 0 && i < c.CellCount)
            .ToHashSet();
        var areas = Cells.CellAreas.Resolve(width, height, c.Game.Grid);
        foreach (var area in areas.Areas.Where(a => used.Contains(a.Cell)))
            used.UnionWith(area.Covered);
        if (used.Count > 0)
        {
            int top = used.Min(i => i / width), bottom = height - 1 - used.Max(i => i / width);
            int left = used.Min(i => i % width), right = width - 1 - used.Max(i => i % width);
            string Side(int n, string side, string line) =>
                n == 0 ? "" : n == 1 ? $"the {side} {line}" : $"the {side} {n} {line}s";
            // v0.54 (PO's testing round 1): empty rows and columns between used ones too, counted as the builder
            // counts them (from 1, rows from the top, columns from the left)
            string Inner(IEnumerable<int> lines, string line)
            {
                var list = lines.Select(n => (n + 1).ToString()).ToList();
                return list.Count switch
                {
                    0 => "",
                    1 => $"{line} {list[0]}",
                    _ => $"{line}s {string.Join(", ", list.Take(list.Count - 1))} and {list[^1]}",
                };
            }

            var rowsUsed = used.Select(i => i / width).ToHashSet();
            var columnsUsed = used.Select(i => i % width).ToHashSet();
            var empty = new[] { Side(top, "top", "row"), Side(bottom, "bottom", "row"),
                                Side(left, "left", "column"), Side(right, "right", "column"),
                                Inner(Enumerable.Range(top, height - top - bottom).Where(r => !rowsUsed.Contains(r)), "row"),
                                Inner(Enumerable.Range(left, width - left - right).Where(col => !columnsUsed.Contains(col)), "column") }
                .Where(s => s != "").ToList();
            if (empty.Count > 0)
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"Nothing uses {string.Join(", ", empty)} of the board. A smaller board shows bigger cards; resizing " +
                    "keeps every rule that names a cell in step."));
        }

        var sideways = c.Game.Players.Any(p => (int)p.Perspective is 3 or 4);
        var rowsSeen = sideways ? Math.Max(width, height) : height;
        if (rowsSeen > MaxRowsSeen)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"The board is {rowsSeen} rows tall as {(sideways && width > height ? "the players on the left and right see it (they see it turned)" : "the players see it")}; " +
                $"above {MaxRowsSeen} rows the cards get small. A hand needs no square per card (a 5-square fan holds 13 " +
                "cards): 4 players fit in 7 × 7, 3 players in 7 × 6."));
    }

    /// <summary>
    /// Two things a board should say about every cell (v0.44). A cell the game does not use is marked as not
    /// used: a plain one (no label, named nowhere) shows players an empty square, and is what a bigger board or
    /// a moved cell leaves behind. And a cell the game does use says who sees its cards: without it everyone
    /// does, which should be a choice. A table played by hand (nothing names a cell) is left alone.
    /// </summary>
    private static void CheckPlainCells(Context c, List<GameCheck> checks)
    {
        var (plain, open) = PlainCells(c.Game, c.ReferencedCells);
        static string Listed(List<int> cells) =>
            (cells.Count == 1 ? "Cell " : "Cells ") + string.Join(", ", cells.Take(12)) + (cells.Count > 12 ? ", …" : "");

        if (plain.Count > 0)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{Listed(plain)} {(plain.Count == 1 ? "is a plain cell" : "are plain cells")}: no label, and no rule, button, " +
                "permission or test names " + (plain.Count == 1 ? "it" : "them") + ". Players see an empty square there. " +
                "Mark " + (plain.Count == 1 ? "it" : "them") + " as not used (\"unused\": true), or give " +
                (plain.Count == 1 ? "it" : "them") + " a label if cards are meant to go there."));

        if (open.Count > 0)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{Listed(open)} {(open.Count == 1 ? "does" : "do")} not say who sees the cards there, so everyone does (face up). " +
                "If that is meant, set it (\"visibility\": 2, Everyone) so it is clear; otherwise choose who sees them " +
                "(3: nobody, 4: the players in \"visibleTo\")."));
    }

    /// <summary>
    /// The cells of a board that say too little (see <see cref="CheckPlainCells"/>): the plain ones (not marked
    /// as not used, no label, named nowhere) and the ones the game uses that do not say who sees them. Both
    /// empty for a table nothing names a cell of. Also told to the AI after it changes a board's size.
    /// </summary>
    public static (List<int> Plain, List<int> Open) PlainCells(CreateGame game, IEnumerable<int>? alsoNamed = null)
    {
        var count = Math.Max(0, game.Width * game.Height);
        HashSet<int> named;
        try
        {
            // Everywhere a cell is named by number, as the code that moves cells finds them
            var json = (System.Text.Json.Nodes.JsonObject)System.Text.Json.JsonSerializer.SerializeToNode(game,
                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
            named = Cells.CellMoves.Uses(json).Keys.ToHashSet();
        }
        catch (Exception)
        {
            return (new(), new()); // a formula that can't be read: other checks say so
        }

        named.UnionWith(alsoNamed ?? Array.Empty<int>());
        named.Add(game.StartingPosition);
        if (count == 0 || named.Count <= 1) return (new(), new());

        var covered = Cells.CellAreas.Resolve(game.Width, game.Height, game.Grid).Areas
            .SelectMany(a => a.Covered).ToHashSet();
        bool Labelled(int id) => game.Grid.TryGetValue(id, out var cell) && !string.IsNullOrWhiteSpace(cell.Label);
        bool NotUsed(int id) => game.Grid.TryGetValue(id, out var cell) && cell.Unused;
        var squares = Enumerable.Range(0, count).Where(id => !covered.Contains(id) && !NotUsed(id)).ToList();
        return (squares.Where(id => !named.Contains(id) && !Labelled(id)).ToList(),
            squares.Where(id => (named.Contains(id) || Labelled(id)) &&
                                !(game.Grid.TryGetValue(id, out var cell) && cell.VisibilitySet)).ToList());
    }

    /// <summary>Move permissions: real cells, players and teams, working formulas, and a game people can play.</summary>
    private static void CheckPermissions(Context c, List<GameCheck> checks)
    {
        var settings = c.Game.Permissions;
        if (settings == null || settings.IsEmpty)
        {
            // A turn variable without permissions: buttons follow the turn, but anyone can move cards anytime.
            var turnVariable = (c.Game.Variables ?? new()).FirstOrDefault(v =>
                v.Type == Variables.VariableTypeEnum.Player && v.Scope == Variables.VariableScopeEnum.Game);
            if (turnVariable != null && c.Game.Players.Count > 1)
                checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                    $"The game tracks game.{turnVariable.Name.Trim()} but has no move permissions, so anyone can move any " +
                    "card at any time. Turn on Move Permissions and allow each player's moves only when " +
                    $"game.{turnVariable.Name.Trim()} = me (if it is a turn), so hand moves follow the turn too."));
            else if (c.Game.Players.Count > 0)
                checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                    "The game has no move permissions, so every player can move any card anywhere: take cards from " +
                    "another player's hand or deck, or uncover hidden ones. Turn on Move Permissions and allow each " +
                    "player only their own cells and the shared ones (or deny all hand moves if the game is played " +
                    "with buttons only)."));
            return;
        }

        var teamIds = (c.Game.Teams ?? new()).Select(t => t.Id).ToHashSet();
        var line = 0;
        for (var i = 0; i < settings.Entries.Count; i++)
        {
            var entry = settings.Entries[i];
            // (the copies of one line written for each row count as the one line it is in the game file)
            var first = i == 0 || string.IsNullOrEmpty(entry.Family) || entry.Family != settings.Entries[i - 1].Family;
            if (first) line++;
            var name = string.IsNullOrWhiteSpace(entry.Description)
                ? $"Move permission {line}"
                : $"Move permission {line} ({entry.Description})";
            var at = $"/permissions/entries/{line - 1}"; // v0.51: Go to opens the line

            foreach (var cell in entry.Cells.Where(cell => cell < 0 || cell >= c.CellCount))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: cell {cell} is outside the board.", at));
            foreach (var id in entry.PlayerIds.Where(id => c.Game.Players.All(p => p.Id != id)))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: player {id} does not exist.", at));
            foreach (var id in entry.TeamIds.Where(id => !teamIds.Contains(id)))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: team {id} does not exist.", at));
            if (!string.IsNullOrWhiteSpace(entry.When))
                CheckFormula(c, $"{name} (when)", entry.When, checks, hereAllowed: true);
            CheckReason(c, name, entry.Reason, checks, first ? NeverRefuses(entry) : null, at);

            if (entry.Visibilities.Count > 0 &&
                (entry.Effect == PermissionEffectEnum.Deny || entry.Direction == PermissionDirectionEnum.TakeFrom))
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"{name}: visibility choices only matter on Allow entries that cover dropping; they are ignored here.", at));
            // v0.54: in a game that says which moves are allowed, "any choice" is rarely meant: a card could be played face down
            else if (entry.Visibilities.Count == 0 && settings.DenyByDefault && first &&
                     entry.Effect == PermissionEffectEnum.Allow && entry.Direction != PermissionDirectionEnum.TakeFrom)
                checks.Add(GameCheck.Guess(CheckSeverityEnum.Tip,
                    $"{name}: the player may choose who sees each card they put there, also face down where everyone should see it. " +
                    "Set its Visibility choices to Cell, so the card lies as the cell shows it.", at));
            if (entry.Visibilities.Any(v => !Enum.IsDefined(typeof(Models.Global.Enums.ParameterOptions.ActionOptions.VisibilityOptionEnum), v)))
                checks.Add(new(CheckSeverityEnum.Error, $"{name}: unknown visibility choice in {string.Join(", ", entry.Visibilities)}.", at));
        }

        CheckTakeAndDrop(c, settings, checks); // v0.51

        // (A game whose player actions ask for cards is played by picking them: no hand moves is its design.)
        if (settings.DenyByDefault && settings.Entries.All(e => e.Effect == PermissionEffectEnum.Deny) && !c.AnyPicks)
            checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                "Move permissions deny every move and no entry allows any, so nobody can move cards by hand. " +
                "That's fine if the game is played only with buttons and player actions.", "/permissions"));
    }

    /// <summary>
    /// The lists of numbers that may also hold parts to work out (v0.45: who sees a button, where a pick is
    /// from, a permission line's players, teams and cells): each such part is a formula that gives what the
    /// list holds ("me.Hand" cells, "game.Dealer" a player).
    /// </summary>
    private static void CheckFixedLists(Context c, List<GameCheck> checks)
    {
        void Left(string name, string label, Tables.RefList list)
        {
            foreach (var text in list.Texts)
            {
                if (label is "cells" or "from") CheckPositions(c, name, label, text, checks, worksOut: true);
                else if (label is "teamIds") CheckFormula(c, $"{name} ({label})", text, checks, listPlace: true);
                else CheckPlayers(c, name, label, text, checks);
            }
        }

        foreach (var button in c.Game.ManualTriggers)
        {
            Left($"Button \"{button.Name}\"", "visibleTo", button.VisibleTo);
            foreach (var pick in button.Picks) Left($"Action \"{button.Name}\"", "from", pick.From);
        }

        var entries = c.Game.Permissions?.Entries ?? new();
        var line = 0;
        for (var i = 0; i < entries.Count; i++)
        {
            // (numbered as CheckPermissions numbers them: the copies of one "for each row" line are one line)
            if (i == 0 || string.IsNullOrEmpty(entries[i].Family) || entries[i].Family != entries[i - 1].Family) line++;
            var name = string.IsNullOrWhiteSpace(entries[i].Description) ? $"Move permission {line}" : $"Move permission {line} ({entries[i].Description})";
            Left(name, "playerIds", entries[i].PlayerIds);
            Left(name, "teamIds", entries[i].TeamIds);
            Left(name, "cells", entries[i].Cells);
        }
    }

    /// <summary>Unused cells are hidden: the starting deck and rules shouldn't put cards there.</summary>
    private static void CheckUnusedCells(Context c, List<GameCheck> checks)
    {
        var unused = c.Game.Grid.Where(kv => kv.Value.Unused).Select(kv => kv.Key).ToHashSet();
        if (unused.Count == 0) return;

        if (unused.Contains(c.Game.StartingPosition))
            checks.Add(new(CheckSeverityEnum.Error,
                $"The starting deck lands in cell {c.Game.StartingPosition}, which is marked as not used."));
        var referenced = c.ReferencedCells.Where(unused.Contains).OrderBy(i => i).ToList();
        if (referenced.Count > 0)
            checks.Add(GameCheck.Guess(CheckSeverityEnum.Warning,
                $"Rules use cells {string.Join(", ", referenced)}, which are marked as not used (players won't see them). " +
                UseCellHint));
        foreach (var (id, cell) in c.Game.Grid.Where(kv => kv.Value.Unused && !string.IsNullOrWhiteSpace(kv.Value.Label)))
            checks.Add(new(CheckSeverityEnum.Tip, $"Cell {id} is marked as not used but has the label \"{cell.Label}\". " + UseCellHint));
    }

    /// <summary>v0.46: how to make a cell used again, for a fix round that can't see where its "unused" came from.</summary>
    private const string UseCellHint = "To use a cell, write it in \"grid\" with \"unused\": false; a group key like " +
                                       "\"0-6\": {\"unused\": true} also covers every cell inside it.";

    /// <summary>
    /// The three cell settings (v0.35): merged areas that can't be built (the same check the room makes), layout and
    /// take names, cells covered by a merged cell that the game still uses, and two tips about cells where any card
    /// may be taken.
    /// </summary>
    private static void CheckCellLayouts(Context c, List<GameCheck> checks)
    {
        var areas = Cells.CellAreas.Resolve(c.Game.Width, c.Game.Height, c.Game.Grid);
        foreach (var problem in areas.Problems) checks.Add(new(CheckSeverityEnum.Error, problem));

        var coveredBy = areas.Areas.SelectMany(a => a.Covered.Select(s => (Square: s, a.Cell)))
            .ToDictionary(x => x.Square, x => x.Cell);
        if (coveredBy.TryGetValue(c.Game.StartingPosition, out var deckCover))
            checks.Add(new(CheckSeverityEnum.Error,
                $"The starting deck lands in cell {c.Game.StartingPosition}, which merged cell {deckCover} covers; " +
                $"use cell {deckCover}."));
        foreach (var (id, cell) in c.Game.Grid.Where(kv => !coveredBy.ContainsKey(kv.Key) && !kv.Value.Unused).OrderBy(kv => kv.Key))
            CheckShownWhen(c, id, cell, checks);
        var used = c.ReferencedCells.Where(coveredBy.ContainsKey).OrderBy(i => i).ToList();
        if (used.Count > 0)
            checks.Add(new(CheckSeverityEnum.Error,
                $"Rules use cells {string.Join(", ", used.Select(s => $"{s} (covered by merged cell {coveredBy[s]})"))}: " +
                "a merged cell is one cell with the first corner's number; use that number."));
        foreach (var (id, cell) in c.Game.Grid.Where(kv => coveredBy.ContainsKey(kv.Key)))
            if (!string.IsNullOrWhiteSpace(cell.Label) || cell.Layout != null || cell.LastCard != null || cell.Take != null || cell.Outline != null)
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"Cell {id} is covered by merged cell {coveredBy[id]}, so its own settings do nothing."));

        foreach (var (id, cell) in c.Game.Grid.Where(kv => !coveredBy.ContainsKey(kv.Key)).OrderBy(kv => kv.Key))
        {
            if (!Cells.CellLayouts.TryParseLayout(cell.Layout, out var layout))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"Cell {id}: \"{cell.Layout}\" is not a layout (pile, scatter, fan, row, grid, cascade)."));
            if (!Cells.CellLayouts.TryParseLastCard(cell.LastCard, out var lastCard))
                checks.Add(new(CheckSeverityEnum.Error, $"Cell {id}: lastCard is \"{cell.LastCard}\"; it can be middle or anywhere."));
            else if (lastCard == Cells.CellLastCardEnum.Anywhere && layout != Cells.CellLayoutEnum.Scatter)
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"Cell {id}: its last card is said to lie anywhere, but only the layout scatter does that; as a {Cells.CellLayouts.Name(layout)} it changes nothing."));
            if (!Cells.CellLayouts.TryParseTake(cell.Take, out var take))
                checks.Add(new(CheckSeverityEnum.Error, $"Cell {id}: take is \"{cell.Take}\"; it can be top or any."));
            if (!Cells.CellLayouts.TryParseOutline(cell.Outline, out _))
                checks.Add(new(CheckSeverityEnum.Error,
                    $"Cell {id}: outline is \"{cell.Outline}\"; it can be always or never (leave it out for automatic)."));
            if (take != Cells.CellTakeEnum.Any) continue;
            if (!Cells.CellLayouts.ShowsSeveral(layout))
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"Cell {id} lets players take any card but shows only its top card (layout pile): " +
                    "give it a layout that spreads the cards, e.g. fan or row."));
            if (c.SingleCardReads.Contains(id))
                checks.Add(new(CheckSeverityEnum.Tip,
                    $"A formula reads one card of cell {id} ([…:{id}]), where players take any card: it reads the card " +
                    $"that arrived last. To look at all of them use total(…, {id}) or cards({id})."));
        }
    }

    /// <summary>v0.59: a cell shown only while something is true, and what a player would then miss.</summary>
    private static void CheckShownWhen(Context c, int id, CreateNamespace.GridItem cell, List<GameCheck> checks)
    {
        if (string.IsNullOrWhiteSpace(cell.ShownWhen)) return;
        var name = string.IsNullOrWhiteSpace(cell.Label) ? $"Cell {id}" : $"Cell {id} ({cell.Label.Trim()})";
        var at = $"/grid/{id}/shownWhen";
        CheckFormula(c, $"{name}: shown while", cell.ShownWhen, checks);
        if (c.Game.StartingPosition == id)
            checks.Add(new(CheckSeverityEnum.Tip, $"{name}: the starting deck lies there, and players see the cell only while {cell.ShownWhen.Trim()}.", at));
        // A line that lets everyone at any time is the one that also lets a player when the cell isn't there
        if (c.Game.Permissions?.Entries.Any(line => line.Effect == PermissionEffectEnum.Allow && line.Covers(PermissionDirectionEnum.DropOnto) &&
                                                    string.IsNullOrWhiteSpace(line.When) && line.Cells.Contains(id)) == true)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{name}: players may put cards there at any time, but see it only while {cell.ShownWhen.Trim()}, so a card can go out of sight. Give that move permission the same condition.", at));
    }

    private static int CellVisibility(Context c, int cell) =>
        c.Game.Grid.TryGetValue(cell, out var item) ? (int)item.Visibility : 2;
}

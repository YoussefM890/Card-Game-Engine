using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Action = Card_Game_Engine.Models.Global.Classes.Action;
using P = Card_Game_Engine.Models.Global.Enums.ActionParameterEnum;

namespace Card_Game_Engine.Engine.Checks;

/// <summary>
/// v0.63: a deck nobody shuffles. The cards lie in the order they stand on the Deck page, so where rules or players take
/// whichever card comes next, every game starts with the same ones. Said only when it is certain: the cards differ, somebody
/// takes from the pile without choosing which, no step shuffles or sorts it (in no way to play either) and chance has no part in
/// it. What can't be told from the file (a pile worked out while playing) counts as "maybe shuffled" and is not said.
/// The builder says it on the Deck page too, with a button that makes the rule (edit-deck/not-shuffled.component.ts, by its <see cref="GameCheck.Fix"/>).
/// </summary>
public static partial class GameChecker
{
    private const string NotShuffled = "Nothing shuffles the deck, so every game starts with the same cards.";

    private static void CheckShuffle(Context c, List<GameCheck> checks)
    {
        var deck = new DeckInPlay(c);
        if (deck.CardsDiffer && !deck.MaybeShuffled && deck.TakenAsItComes)
            checks.Add(new(CheckSeverityEnum.Tip,
                $"{NotShuffled} Add a rule: at the game start, Shuffle Deck at cell {c.Game.StartingPosition}, before any card is dealt.",
                "/startingDeck", GameCheck.Shuffle));
    }

    /// <summary>One way to play shuffles its deck, so whoever made the game thought of it: not said for the others either.</summary>
    private static bool SomeWayShuffles(CreateGame game, IEnumerable<CreateGame> variants) =>
        variants.Prepend(game).Any(way =>
        {
            var opened = TableOpening.OpenForCheck(way).Game;
            return new DeckInPlay(new Context(opened, way)).MaybeShuffled;
        });

    /// <summary>What the rules and the players do with the cards the game starts with.</summary>
    private sealed class DeckInPlay
    {
        /// <summary>A cell itself, its cards or those on top: cell(8), cell(8).top, cell(8).cards, cell(8).cards.first(5).</summary>
        private static readonly Regex WrittenCell = new(@"^cell\(\s*(\d+)\s*\)(\s*\.\s*(top|cards|cards\s*\.\s*first(\(\s*\d+\s*\))?))?$", RegexOptions.IgnoreCase);

        /// <summary>What a formula ends with: me.Hand, game.Turn.next.Hand, tables.Seats.Hand (then it is every row's).</summary>
        private static readonly Regex LastName = new(@"^(?<before>.+)\.\s*(?<name>[\p{L}_][\p{L}\p{N}_]*)$", RegexOptions.Singleline);

        /// <summary>Change List's "Shuffle".</summary>
        private const string ShufflesAList = "4";

        private readonly Context _c;
        private readonly int _start;
        private readonly List<Action> _steps;

        /// <summary>The variables chance has a part in (a die, a free cell): not the players, who only say whose card it is.</summary>
        private readonly HashSet<string> _byChance = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Where the pile lies: its cell, and those it is moved to as a whole.</summary>
        private readonly HashSet<int> _pile;

        /// <summary>A step shuffles or sorts the pile, or chance has a part in it, or it can't be told.</summary>
        public bool MaybeShuffled { get; }

        public DeckInPlay(Context c)
        {
            _c = c;
            _start = c.Game.StartingPosition;
            _pile = new() { _start };
            _steps = (c.Game.Rules ?? new()).SelectMany(RuleItems.AllSteps).ToList();
            FindChance();
            MaybeShuffled = Shuffled();
        }

        public bool CardsDiffer => (_c.Game.StartingDeck ?? new())
            .Select(card => (card.Value, card.Suit, card.Name?.Trim() ?? "", card.Face?.Trim() ?? "",
                string.Join(";", (card.Values ?? new()).OrderBy(v => v.Key).Select(v => $"{v.Key}={v.Value}"))))
            .Distinct().Skip(1).Any();

        /// <summary>A rule, an action or a player's own hand takes the next card of the pile, whichever it is.</summary>
        public bool TakenAsItComes
        {
            get
            {
                var moves = _steps.Where(s => s.Id == (int)ActionEnum.MoveCard).ToList();
                var takes = moves.Where(s => Given(s, P.Which) == null && !IsWhole(s) &&
                                             Cells(s, P.FromPosition, P.FromPositions).Any(f => f.All && f.Cells.Any(_pile.Contains))).ToList();
                // One card each to more open places than there can be players: a board that is set up (chess), and its cards lie in
                // the order of its squares
                var laid = takes.Select(s => (Step: s, Open: OpenPlaces(s))).Where(x => x.Open != null).ToList();
                var board = laid.SelectMany(x => x.Open!).Distinct().Count() > MaxPlayers ? laid.Select(x => x.Step).ToHashSet() : new();
                if (takes.Any(s => !board.Contains(s))) return true;
                if (moves.Any(s => Parts(s, P.FromPosition, P.FromPositions).Any(TakesAPick))) return true;
                // By hand: only while no rule takes from it (a pile that puts named pieces in their places is empty by then)
                return !moves.Any(s => MayBe(s, P.FromPosition, P.FromPositions)) && ByHand();
            }
        }

        private static string? Given(Action step, P setting) => GameChecker.Given(step, setting);

        private static IEnumerable<string> Parts(Action step, params P[] settings) =>
            settings.SelectMany(s => PickCells.Parts(Given(step, s) ?? ""));

        /// <summary>The cells a setting's parts can mean. All: those and no others; else one of them, or (none) it can't be told.</summary>
        private List<(List<int> Cells, bool All)> Cells(Action step, params P[] settings) => Parts(step, settings).Select(CellsOf).ToList();

        private (List<int> Cells, bool All) CellsOf(string part)
        {
            part = part.Trim();
            if (int.TryParse(part, out var cell)) return (new() { cell }, true);
            if (Expression.FixedNumber(part) is { } worked) return (new() { (int)worked }, true);
            if (WrittenCell.Match(part) is { Success: true } written) return (new() { int.Parse(written.Groups[1].Value) }, true);
            // A table's column (Hand): whoever's it is, it is one of the cells that stand there
            if (LastName.Match(part) is not { Success: true } last || last.Groups["before"].Value.Trim().Equals("game", StringComparison.OrdinalIgnoreCase)) return (new(), false);
            var found = new List<int>();
            foreach (var table in _c.Game.Tables ?? new())
            {
                if (table.Column(last.Groups["name"].Value) is not { Kind: ColumnTypeEnum.Cell or ColumnTypeEnum.Cells } column) continue;
                foreach (var row in table.Rows)
                {
                    if ((row.Text(column.Name) ?? column.Formula) is not { } text) continue;
                    if (TableCells.FixedNumbers(column, text, _c.Game.Players, _c.Game.Teams ?? new()) is not { } numbers) return (new(), false);
                    found.AddRange(numbers);
                }
            }

            return (found, found.Count > 0 && Regex.IsMatch(last.Groups["before"].Value, @"^\s*tables\s*\.\s*[\p{L}\p{N}_]+\s*$", RegexOptions.IgnoreCase));
        }

        /// <summary>Whether one of these cells may be one of the setting's (what can't be told may be any).</summary>
        private bool MayBe(HashSet<int> cells, Action step, params P[] settings) =>
            Cells(step, settings).Any(p => p.Cells.Count == 0 || p.Cells.Any(cells.Contains));

        private bool MayBe(Action step, params P[] settings) => MayBe(_pile, step, settings);

        /// <summary>Every card moves, and to one cell: the pile only lies somewhere else then.</summary>
        private bool IsWhole(Action step) => step.Id == (int)ActionEnum.MoveCard && Given(step, P.CardCount) == "0" && Given(step, P.Which) == null &&
                                             (Given(step, P.ToPosition) != null || Cells(step, P.ToPositions) is [{ All: true, Cells.Count: 1 }]);

        /// <summary>The cells a step lays one card each on, when everybody sees them (null: it does something else).</summary>
        private List<int>? OpenPlaces(Action step)
        {
            var to = Cells(step, P.ToPosition, P.ToPositions);
            return Given(step, P.CardCount) is null or "1" && to.All(t => t.All) &&
                   to.SelectMany(t => t.Cells).ToList() is var cells && cells.All(c => (_c.Game.Grid?.GetValueOrDefault(c)?.Visibility ?? GridItemVisibility.Visible) == GridItemVisibility.Visible)
                ? cells : null;
        }

        private bool Shuffled()
        {
            // Where the pile lies as a whole, and where its cards may come to, now or later (and what is put back into it)
            var (reached, anywhere) = (new HashSet<int>(_pile), false);
            for (var more = true; more;)
            {
                more = false;
                foreach (var step in _steps.Where(s => s.Id == (int)ActionEnum.MoveCard))
                {
                    var from = Cells(step, P.FromPosition, P.FromPositions);
                    var to = Cells(step, P.ToPosition, P.ToPositions);
                    if (IsWhole(step) && to is [{ All: true, Cells: [var next] }] && from.Any(f => f.All && f.Cells.Any(_pile.Contains))) more |= _pile.Add(next);
                    if (from.Any(f => f.Cells.Count == 0 || f.Cells.Any(reached.Contains)))
                    {
                        more |= AddTo(reached, to.SelectMany(t => t.Cells));
                        anywhere |= to.Any(t => t.Cells.Count == 0);
                    }

                    if (to.Any(t => t.Cells.Any(_pile.Contains))) more |= AddTo(reached, from.SelectMany(f => f.Cells));
                }
            }

            foreach (var step in _steps)
            {
                switch ((ActionEnum)step.Id)
                {
                    case ActionEnum.ShuffleDeck when anywhere || MayBe(reached, step, P.AtPositions):
                    case ActionEnum.SortCards when Cells(step, P.AtPositions).Any(a => a.All && a.Cells.Any(_pile.Contains)):
                    // Chance says which card, how many or where to
                    case ActionEnum.MoveCard when ByChance(step) && (MayBe(step, P.FromPosition, P.FromPositions) ||
                                                                     Cells(step, P.ToPosition, P.ToPositions).Any(t => t.Cells.Any(_pile.Contains))):
                    case ActionEnum.SwapCards when ByChance(step) && MayBe(step, P.First, P.Second):
                    // ... or what the cards are worth (dice that are cards)
                    case ActionEnum.SetVariable or ActionEnum.ChangeVariable
                        when ByChance(step) && _c.StepVariables(_c.VariableBox(step.Parameters)).Any(v => v.Scope == VariableScopeEnum.Card):
                        return true;
                }
            }

            return (_c.Game.Variables ?? new()).Any(v => v.Scope == VariableScopeEnum.Card && AsksChance(v.InitialValue));
        }

        private static bool AddTo(HashSet<int> cells, IEnumerable<int> more)
        {
            var before = cells.Count;
            cells.UnionWith(more);
            return cells.Count > before;
        }

        /// <summary>The variables chance has a part in, and those worked out from them.</summary>
        private void FindChance()
        {
            var variables = (_c.Game.Variables ?? new()).Where(v => v.Type is not (VariableTypeEnum.Player or VariableTypeEnum.PlayerList)).ToList();
            foreach (var variable in variables.Where(v => AsksChance(v.InitialValue))) _byChance.Add(variable.Name.Trim());
            for (var before = -1; before != _byChance.Count;)
            {
                before = _byChance.Count;
                foreach (var step in _steps.Where(s => ByChance(s) || (s.Id == (int)ActionEnum.ChangePlayerList && Given(s, P.Operation) == ShufflesAList)))
                foreach (var variable in _c.StepVariables(_c.VariableBox(step.Parameters)).Where(variables.Contains))
                    _byChance.Add(variable.Name.Trim());
            }
        }

        private bool ByChance(Action step) => (step.Parameters ?? new()).Any(p => AsksChance(p.Value));

        private bool AsksChance(string? formula)
        {
            if (string.IsNullOrWhiteSpace(formula) || int.TryParse(formula, out _)) return false;
            return formula.Contains("random", StringComparison.OrdinalIgnoreCase) ||
                   Expression.ChanceIn(formula, _c.Schema, _c.FormulaNames) != null ||
                   (_byChance.Count > 0 && Expression.NamesRead(formula, _c.FormulaNames).Any(_byChance.Contains));
        }

        /// <summary>A move of what a player action picked: a click on the pile gives its top card, whichever it is.</summary>
        private bool TakesAPick(string from) => (_c.Game.ManualTriggers ?? new()).SelectMany(a => a.Picks ?? new()).Any(pick =>
            pick.From.Contains(_start) && string.IsNullOrWhiteSpace(pick.Which) && (pick.IsCell || OnlyTheTop) &&
            (_c.Game.Variables ?? new()).FirstOrDefault(v => v.Id == pick.Variable) is { } variable &&
            string.Equals(from.Trim(), $"game.{variable.Name.Trim()}", StringComparison.OrdinalIgnoreCase));

        /// <summary>The pile shows one card, and only that one can be taken.</summary>
        private bool OnlyTheTop => _c.Game.Grid?.GetValueOrDefault(_start) is not { } cell ||
                                   (!cell.Unused && CellLayouts.TryParseTake(cell.Take, out var take) && take == CellTakeEnum.Top &&
                                    CellLayouts.TryParseLayout(cell.Layout, out var layout) && !CellLayouts.ShowsSeveral(layout));

        private bool ByHand() => OnlyTheTop && (_c.Game.Permissions is not { IsEmpty: false } settings ||
                                                _c.Game.Players.Any(p => MayBy(settings, p, _start, PermissionDirectionEnum.TakeFrom) != null));
    }
}

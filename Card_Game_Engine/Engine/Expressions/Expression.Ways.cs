using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Expressions;

/// <summary>
/// v0.61: from a cell to other cells, as the board is drawn in the builder. "Go" leads to one cell (here.up, here.up(3),
/// here.up(2).right, here.go(game.Direction)), "path" gives every cell on the way, nearest first
/// (here.path(up, left, until c =&gt; c.count &gt; 0)). How far: a number of steps, until or while something is true of
/// the cells, or to the edge. A merged cell is one step, and a square the game doesn't use ends the way, as the edge does.
/// Words of a cell only: a column of the game's own with such a name (a table found by cells) wins, as it was there first.
/// </summary>
public static partial class Expression
{
    /// <summary>The words a cell has for its place and for going from it, as messages list them.</summary>
    internal static IReadOnlyList<string> PlaceWords => Ways.Words;

    /// <summary>Whether the word leads from a cell to others (up, go, path), so its brackets say how far.</summary>
    internal static bool LeadsOverTheBoard(string word) => Ways.Has(word) && !Ways.Facts.Contains(word.ToLowerInvariant());

    /// <summary>The directions as the list as you type offers them, with path()'s words for several at once.</summary>
    internal static IEnumerable<(string Word, string Note)> WayDirections(bool path) =>
        Ways.Directions.Select(d => (d.Name, $"{(path ? "the cells going" : "one step")} {d.Name.Replace("_", " and ")}"))
            .Concat(path ? Ways.Groups.Select(g => (g.Name, $"{(g.Count == 8 ? "all eight directions" : string.Join(", ", Ways.Names.Skip(g.From).Take(g.Count)))}")) : Array.Empty<(string, string)>());

    internal const string WayEdge = Ways.Edge;

    private static class Ways
    {
        /// <summary>The eight directions: how many squares down and to the right one step goes.</summary>
        public static readonly IReadOnlyList<(string Name, int Down, int Right)> Directions = new[]
        {
            ("up", -1, 0), ("down", 1, 0), ("left", 0, -1), ("right", 0, 1),
            ("up_left", -1, -1), ("up_right", -1, 1), ("down_left", 1, -1), ("down_right", 1, 1),
        };

        /// <summary>Several directions by one word, in path().</summary>
        public static readonly IReadOnlyList<(string Name, int From, int Count)> Groups = new[]
            { ("straight", 0, 4), ("diagonal", 4, 4), ("around", 0, 8) };

        public const string Edge = "edge";

        /// <summary>What a cell tells about its place: its row and column on the board (1 is the first), how many it covers, and whether it is there.</summary>
        public static readonly string[] Facts = { "row", "column", "wide", "tall", "exists" };

        public static readonly IReadOnlyList<string> Names = Directions.Select(d => d.Name).ToList();

        /// <summary>Every word of a cell this file reads, as messages list them.</summary>
        public static readonly IReadOnlyList<string> Words = Names.Append("go").Append("path").Concat(Facts).ToList();

        private static readonly Dictionary<string, int> ByName =
            Directions.Select((d, i) => (d.Name, i)).ToDictionary(d => d.Name, d => d.i, StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> All = Words.ToHashSet(StringComparer.OrdinalIgnoreCase);

        public static bool Has(string word) => All.Contains(word);

        /// <summary>The direction a word names ("up", "Up left", "up-left"); -1: none.</summary>
        public static int Of(string word) =>
            ByName.TryGetValue(word, out var known) ? known
            : ByName.TryGetValue(word.Trim().Replace(' ', '_').Replace('-', '_'), out var written) ? written : -1;

        /// <summary>The directions a word stands for in path(): one, or a group's; empty: none.</summary>
        public static IEnumerable<int> AllOf(string word)
        {
            if (Of(word) is >= 0 and var one) return new[] { one };
            var group = Groups.FirstOrDefault(g => string.Equals(g.Name, word.Trim(), StringComparison.OrdinalIgnoreCase));
            return Enumerable.Range(group.From, group.Count);
        }

        public static string NoDirection(string what, bool path) =>
            $"{what} is not a direction. Directions: {string.Join(", ", Names)}{(path ? $"; several at once: {string.Join(", ", Groups.Select(g => g.Name))}" : "")}.";

        public const string HowFar = "a number of steps, until c => ..., while c => ... or edge";
    }

    /// <summary>until c =&gt; c.count &gt; 0, while c =&gt; c.count = 0: where a way over the board stops.</summary>
    private sealed class Stop : Node
    {
        private readonly Node[] _parts;

        public Stop(bool until, Lambda each)
        {
            Until = until;
            Each = each;
            _parts = new Node[] { each.Body };
        }

        /// <summary>Until: ends on the first cell it is true of. While: ends before the first cell it isn't true of.</summary>
        public bool Until { get; }
        public Lambda Each { get; }
        public string Word => Until ? "until" : "while";
        public override IReadOnlyList<Node> Parts => _parts;

        private string Misplaced => $"\"{Word} {Each.Item} => ...\" says where a way over the board stops: it goes inside a cell's up(), down(), " +
                                    $"left(), right(), go() or path(), e.g. here.path(up, {Word} c => c.count {(Until ? ">" : "=")} 0).";

        public override ExprValue Evaluate(ExpressionContext context) => throw new ExpressionException(Misplaced);

        public override FormulaType Infer(TypeEnv env)
        {
            env.Problems.Add(Misplaced);
            env.Each(Each, FormulaType.Unknown);
            return FormulaType.Unknown;
        }
    }

    private sealed partial class Member
    {
        /// <summary>How far a way goes: a number of steps, until or while something is true, or (neither) to the edge.</summary>
        private readonly record struct Far(int? Steps, Stop? Stop);

        /// <summary>One of the words above asked of a cell; null: not one of them, or the game's own column has the name.</summary>
        private ExprValue? OfPlace(ExprValue cell, ExpressionContext context)
        {
            if (!Ways.Has(_key) || OwnColumn(context.Room.Tables)) return null;
            var grid = context.State.Grid;
            var at = cell.Number is { } number ? PlaceOf((int)Math.Round(number), grid) : -1;
            if (Ways.Facts.Contains(_key))
            {
                Nothing();
                if (_key == "exists") return ExprValue.Of(at >= 0);
                if (at < 0) return ExprValue.Nothing(FormulaType.Number);
                var width = context.Room.CardContainerService.GetWidth();
                return ExprValue.Of(_key switch
                {
                    "row" => at / width + 1,
                    "column" => at % width + 1,
                    "wide" => grid[at].SpanColumns,
                    _ => grid[at].SpanRows,
                });
            }

            var (directions, far) = Way(context);
            if (_key != "path")
                return Walk(at, directions[0], far, context, out var end) && end >= 0 ? ExprValue.OfCell(end) : ExprValue.Nothing(FormulaType.Cell);

            var way = new List<int>();
            foreach (var direction in directions) Walk(at, direction, far, context, out _, way);
            return ExprValue.OfList(way.Distinct().Select(ExprValue.OfCell).ToList(), FormulaType.Cell);
        }

        /// <summary>
        /// Goes from a cell in one direction. Every cell reached is put in <paramref name="passed"/>. False: there is no cell where
        /// the way should end (past the edge, or nothing on it that "until" is true of).
        /// </summary>
        private static bool Walk(int from, int direction, Far far, ExpressionContext context, out int end, List<int>? passed = null)
        {
            end = from;
            if (from < 0) return false;
            var grid = context.State.Grid;
            var width = context.Room.CardContainerService.GetWidth();
            var (_, down, right) = Ways.Directions[direction];
            var steps = far.Steps ?? int.MaxValue;
            if (steps < 0) (down, right, steps) = (-down, -right, -steps);
            var (row, column) = (from / width, from % width); // (a merged cell: its first square)
            for (var n = 0; n < steps; n++)
            {
                var here = grid[end];
                // Over the whole of a merged cell, so it is one step
                if (down != 0) row = down < 0 ? end / width - 1 : end / width + here.SpanRows;
                if (right != 0) column = right < 0 ? end % width - 1 : end % width + here.SpanColumns;
                var next = row < 0 || column < 0 || column >= width || row * width + column >= grid.Count ? -1 : PlaceOf(row * width + column, grid);
                if (next < 0) return far is { Steps: null, Stop: not { Until: true } };
                var stops = far.Stop is { } stop && stop.Each.For(ExprValue.OfCell(next), context).AsBool() == stop.Until;
                if (stops && !far.Stop!.Until) return true;
                end = next;
                passed?.Add(next);
                if (stops) return true;
            }

            return true;
        }

        /// <summary>The cell that has this square: itself, or the merged cell over it; -1: a square the game doesn't use.</summary>
        private static int PlaceOf(int square, List<GridItem> grid)
        {
            if (square < 0 || square >= grid.Count) throw new ExpressionException($"There is no cell {square}.");
            return grid[square].CoveredBy ?? (grid[square].Unused ? -1 : square);
        }

        /// <summary>The directions and how far, from the word and what is in its brackets.</summary>
        private (IReadOnlyList<int> Directions, Far Far) Way(ExpressionContext context)
        {
            var directions = new List<int>();
            if (_key is not ("go" or "path")) directions.Add(Ways.Of(_key));
            Far? far = null;
            foreach (var arg in _args)
            {
                if (arg is Stop stop)
                {
                    SayFar(new Far(null, stop));
                    continue;
                }

                var value = EvalTyped(arg, context);
                if (value is { Number: { } steps, Kind: ValueKind.Plain })
                {
                    SayFar(new Far((int)Math.Round(steps), null));
                    continue;
                }

                foreach (var one in ItemsOf(value, context) ?? new[] { value })
                {
                    var word = OnlyTyped(one) ? "" : one.ToString();
                    if (string.Equals(word, Ways.Edge, StringComparison.OrdinalIgnoreCase))
                    {
                        SayFar(new Far(null, null));
                        continue;
                    }

                    var named = _key == "path" ? Ways.AllOf(word).ToList() : Ways.Of(word) is >= 0 and var d ? new List<int> { d } : new List<int>();
                    if (named.Count == 0) throw new ExpressionException($".{_name}(): " + Ways.NoDirection(one.Described(), _key == "path"));
                    directions.AddRange(named);
                }
            }

            if (directions.Count == 0) throw new ExpressionException(NeedsDirection(_name, _key));
            if (_key != "path" && directions.Count > 1) throw new ExpressionException(OneDirection(_name, _key));
            return (directions, far ?? new Far(_key == "path" ? null : 1, null));

            void SayFar(Far said) => far = far == null ? said : throw new ExpressionException(FarOnce(_name));
        }

        private static string NeedsDirection(string name, string key) =>
            $".{name}() takes a direction, e.g. {(key == "path" ? "here.path(up, left)" : "here.go(up)")}. Directions: {string.Join(", ", Ways.Names)}.";

        private static string OneDirection(string name, string key) => key == "go"
            ? $".{name}() takes one direction: for the cells of several write here.path(up, left)."
            : $".{name}() goes {key.Replace('_', ' ')}: in its brackets goes only how far ({Ways.HowFar}).";

        private static string FarOnce(string name) => $".{name}() is told how far twice: give one of {Ways.HowFar}.";

        private sealed record OwnName(object Tables, bool Has);

        private OwnName? _own;

        /// <summary>Whether a table found by cells has a column of this name. Kept for the game last asked about, as bots ask thousands of times a second.</summary>
        private bool OwnColumn(GameTables tables)
        {
            var known = _own;
            if (known != null && ReferenceEquals(known.Tables, tables.All)) return known.Has;
            var has = GameTables.ColumnsOfCells(tables.All).Contains(_name);
            _own = new(tables.All, has);
            return has;
        }

        /// <summary>The type of one of the words asked of a cell, with what is wrong in its brackets (null: not one of them).</summary>
        internal static FormulaType? InferPlace(TypeEnv env, string name, string key, IReadOnlyList<Node> args)
        {
            if (!Ways.Has(key)) return null;
            if (Ways.Facts.Contains(key))
            {
                foreach (var arg in args) env.Typed(arg);
                if (args.Count > 0) env.Problems.Add($".{name} takes nothing between brackets.");
                return key == "exists" ? FormulaType.YesNo : FormulaType.Number;
            }

            var (directions, fars) = (key is "go" or "path" ? 0 : 1, 0);
            foreach (var arg in args)
            {
                if (arg is Stop stop)
                {
                    fars++;
                    var gives = env.Each(stop.Each, FormulaType.Cell);
                    if (gives.Kind is FormulaKind.Card or FormulaKind.List or FormulaKind.Team or FormulaKind.Player or FormulaKind.Cell or FormulaKind.Row)
                        env.Problems.Add($"{stop.Word} {stop.Each.Item} => ... needs yes/no for each cell, and it gives {gives.Words}.");
                    continue;
                }

                if (arg is Lambda)
                {
                    env.Each((Lambda)arg, FormulaType.Cell);
                    env.Problems.Add($".{name}() stops \"until\" or \"while\" something is true of the cells: write until {((Lambda)arg).Item} => ... or while {((Lambda)arg).Item} => ....");
                    fars++;
                    continue;
                }

                var type = env.Typed(arg);
                if (arg is Literal { Value: { Number: null, Bool: null } written })
                {
                    var word = written.ToString();
                    if (string.Equals(word, Ways.Edge, StringComparison.OrdinalIgnoreCase)) fars++;
                    else if (key == "path" && Ways.AllOf(word).Any() || Ways.Of(word) >= 0) directions++;
                    else
                    {
                        directions++;
                        env.Problems.Add($".{name}(): " + Ways.NoDirection($"\"{word}\"", key == "path") +
                                         Card_Game_Engine.Engine.Names.CloseNames.DidYouMean(word, Ways.Names.Append(Ways.Edge)));
                    }

                    continue;
                }

                switch (type.Kind)
                {
                    case FormulaKind.Number:
                        fars++;
                        break;
                    case FormulaKind.Choice when type.Of is { } of && env.Schema.Variable(of) is { Options.Count: > 0 } choice && !choice.Options.Any(o => Ways.Of(o.Name) >= 0):
                        directions++;
                        env.Problems.Add($".{name}(): {of} has no direction among its choices ({string.Join(", ", choice.Options.Select(o => o.Name.Trim()))}). " +
                                         $"Name them as the directions are: {string.Join(", ", Ways.Names)}.");
                        break;
                    case FormulaKind.Choice or FormulaKind.Text:
                        directions++;
                        break;
                    case FormulaKind.Unknown or FormulaKind.List:
                        directions = Math.Max(1, directions); // told only while it plays
                        break;
                    default:
                        env.Problems.Add($".{name}() takes {(key is "go" or "path" ? "a direction and how far" : "how far")} ({Ways.HowFar}), and it is given {type.Words}.");
                        break;
                }
            }

            if (directions == 0) env.Problems.Add(NeedsDirection(name, key));
            else if (directions > 1 && key != "path") env.Problems.Add(OneDirection(name, key));
            if (fars > 1) env.Problems.Add(FarOnce(name));
            return key == "path" ? FormulaType.ListOf(FormulaType.Cell) : FormulaType.Cell;
        }

        /// <summary>Whether a table found by cells has this column (so only the cell to ask is missing).</summary>
        private bool KnownOfCells(ExpressionContext context) => OwnColumn(context.Room.Tables);

        /// <summary>Whether what is asked is a cell reached from another (here.up, game.Head.go(right)).</summary>
        public bool LeadsToACell => Ways.Of(_key) >= 0 || _key == "go";

        /// <summary>Whether what is asked is a way's cells (here.path(up)).</summary>
        public bool IsAPath => _key == "path";

        /// <summary>Whether a list asked this gives some of its own items (path(up).where(...)), or (<paramref name="one"/>) one of them.</summary>
        public bool KeepsItems(bool one) => _key == "random" ? one == (_args.Count == 0) // (.random is one, .random(3) three of them)
            : one ? _key is "first" or "last" or "at" or "find"
            : _key is "where" or "take" or "skip" or "sort" or "reverse" or "distinct" or "plus" or "without";
    }
}

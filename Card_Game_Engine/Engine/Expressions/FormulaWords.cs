namespace Card_Game_Engine.Engine.Expressions;

/// <summary>Where a word of the formula language is written (v0.51): a group of the Formula words page.</summary>
public enum WordGroup
{
    /// <summary>A word a formula starts with (game, me, this...).</summary>
    Start,

    /// <summary>After the game's dot, whatever the game holds (players, teams; its variables are the game's own).</summary>
    Game,

    /// <summary>A word a rule's trigger gives it (moved, changed): from the triggers' own lists.</summary>
    Rule,

    /// <summary>After a cell's dot (top, cards).</summary>
    Cell,

    /// <summary>After a card's dot (Rank, Suit, Color, Name, cell; the game's own card variables are its own).</summary>
    Card,

    /// <summary>After a player's dot (name, team; the player's variables are the game's own).</summary>
    Player,

    /// <summary>After a side's dot (name, players).</summary>
    Side,

    /// <summary>v0.60: after a timer's dot (left, running, player).</summary>
    Timer,

    /// <summary>After a table row's dot (next, previous; the columns are the game's own).</summary>
    Row,

    /// <summary>After a list's dot (count, first, where(...)...).</summary>
    List,

    /// <summary>A function (max(...), if(...), cell(17)...).</summary>
    Function,

    /// <summary>Plain words and signs (and, or, not, yes, =, &lt;&gt;...).</summary>
    Sign,
}

/// <summary>
/// One word of the formula language (v0.51): what the Formula words page, the list as you type and the hover note
/// say about it. <paramref name="Note"/> is the short line (the list as you type), <paramref name="What"/> the
/// sentence (the page and the hover), <paramref name="Where"/> where it can be written, <paramref name="Example"/>
/// one formula. <paramref name="Call"/>: written with brackets (at(0), max(a, b)). <paramref name="Picture"/>: a small
/// picture the page draws (top, moved).
/// </summary>
public sealed record FormulaWord(string Word, WordGroup Group, string Note, string What, string Where, string Example,
    bool Call = false, string? Picture = null)
{
    /// <summary>
    /// v0.53: the places the Formula words page filters by, read from <see cref="Where"/> (a sentence for people) in
    /// this one place; every word has at least one (a test holds it), so rewording a Where can't drop a word.
    /// </summary>
    public IReadOnlyList<string> Places => FormulaPlaces.All.Where(p => p.Test.IsMatch(Where)).Select(p => p.Label).ToList();
}

/// <summary>v0.53: the places a formula word can be written, as the Formula words page names them, in its order.</summary>
public static class FormulaPlaces
{
    public static readonly (string Label, System.Text.RegularExpressions.Regex Test)[] All =
    {
        ("Anywhere", Re(@"^anywhere")),
        ("After a dot", Re(@"^after ")),
        ("In a rule", Re(@"\brules?\b")),
        ("In a button", Re(@"\bbuttons?\b")),
        ("In a player action", Re(@"player actions?")),
        ("In a move permission", Re(@"move permissions?")),
        ("In Which Cards or Sort", Re(@"which cards|sort")),
        ("In a step", Re(@"\bsteps?\b")),
        ("In a table", Re(@"\btable|each row")),
    };

    private static System.Text.RegularExpressions.Regex Re(string pattern) =>
        new(pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
}

/// <summary>
/// v0.51: the one list of the formula language's words. The page, the list as you type, the hover notes, the words
/// a name can't be and the builder read it; a test keeps it in step with the functions and list words the engine
/// works out (<see cref="Expression.BuiltInFunctions"/>, <see cref="Expression.ListWordNames"/>). The words a
/// trigger gives come from the triggers themselves (<see cref="Running.GivenWord"/>), so a new trigger's word is
/// listed without touching this file.
/// </summary>
public static class FormulaWords
{
    private const string Anywhere = "anywhere";

    private static readonly FormulaWord[] Fixed =
    {
        // ---- the start of a formula
        new("game", WordGroup.Start, "the game: game.Round, game.players",
            "The game: its own variables (game.Round), every player (game.players) and every side (game.teams).", Anywhere, "game.Round + 1"),
        new("me", WordGroup.Start, "the player acting or looking: me.Score",
            // v0.53: who "me" is in each place
            "Who me is depends on where you write it. In a rule started by a button or a player action: the player who pressed it. " +
            "Under Card Moved (and the steps it starts): the player who moved the cards. In a move permission: the player whose " +
            "move is being checked. In a button's or a player action's condition: the player looking at the button. " +
            "In a step's For players, \"me\" is that same player. In a rule the game itself starts (Game Start) nobody is acting, so me is nobody there.",
            "buttons, player actions, move permissions, Card Moved and the rules they start", "me.Score"),
        new("this", WordGroup.Start, "the card asked about: this.Rank",
            "The card asked about: picked or taken, checked by Which Cards, or the card whose own value is worked out.",
            "Which Cards, Sort By, move permissions, a card variable's value", "this.Suit = Hearts"),
        new("owner", WordGroup.Start, "the player or side a step works through",
            "In a step for several players or sides, the one it is doing now.", "a step's value when it is for players or sides", "owner.Score * 2"),
        new("here", WordGroup.Start, "the cell being decided (a move permission)",
            "The cell being decided: where a card is taken from or dropped, or where Which Cards' card lies.",
            "move permissions, Which Cards, Sort Cards", "cards(here) = 0"),
        new("row", WordGroup.Start, "this row of the table",
            "The row being worked out: in a table's formula column, or a part written for each row of a table.",
            "a table's formula columns, parts for each row", "row.Hand"),
        new("tables", WordGroup.Start, "the game's tables: tables.Seats",
            "The game's tables: tables.Seats is its rows, tables.Seats.Hand every row's Hand.", Anywhere, "tables.Seats.Hand"),

        // ---- after a dot
        new("players", WordGroup.Game, "every player, in seat order", "Every player, in seat order, as a list.", "after game",
            "game.players.Score.max"),
        new("teams", WordGroup.Game, "every side", "Every side, as a list.", "after game", "game.teams.count"),
        new("top", WordGroup.Cell, "its top card", "The top card of the cell: the last one laid there.", "after a cell", "cell(17).top.Rank",
            Picture: "top"),
        new("cards", WordGroup.Cell, "its cards", "Every card in the cell, as a list.", "after a cell", "game.Pile.cards"),
        new("count", WordGroup.Cell, "how many cards lie there", "How many cards lie in the cell (the same as .cards.count).",
            "after a cell", "cell(17).count = 0"),
        // v0.61: from a cell to other cells (Expression.Ways.cs), as the board is drawn in the builder
        new("up", WordGroup.Cell, "the cell above it (up(3): three above)",
            "The cell above, or up(3): three above. In brackets goes how far: a number of steps, until c => c.count > 0 (ends on the first such cell), " +
            "while c => c.count = 0 (ends before the first cell that isn't so) or edge. A merged cell is one step. Past the edge there is no cell (.exists).",
            "after a cell", "game.Clicked.up"),
        new("down", WordGroup.Cell, "the cell below it (down(while c => c.count = 0): it falls)",
            "The cell below, or how far down the brackets say (as up).", "after a cell", "game.Clicked.down(while c => c.count = 0)"),
        new("left", WordGroup.Cell, "the cell left of it (left(edge): the start of its row)",
            "The cell to the left, or how far the brackets say (as up).", "after a cell", "game.Clicked.left(edge)"),
        new("right", WordGroup.Cell, "the cell right of it", "The cell to the right, or how far the brackets say (as up).", "after a cell", "game.Head.right"),
        new("up_left", WordGroup.Cell, "the cell above it on the left", "One step up and left at once, or how far the brackets say (as up).", "after a cell", "game.Clicked.up_left"),
        new("up_right", WordGroup.Cell, "the cell above it on the right", "One step up and right at once, or how far the brackets say (as up).", "after a cell", "game.Clicked.up_right"),
        new("down_left", WordGroup.Cell, "the cell below it on the left", "One step down and left at once, or how far the brackets say (as up).", "after a cell", "game.Clicked.down_left"),
        new("down_right", WordGroup.Cell, "the cell below it on the right", "One step down and right at once, or how far the brackets say (as up).", "after a cell", "game.Clicked.down_right"),
        new("go", WordGroup.Cell, "the cell in a direction a value says: go(game.Direction)",
            "The cell in a direction that a value gives: a choice named Up, Down, Left, Right, Up_left... After it how far, as in up( ).",
            "after a cell", "game.Head.go(game.Direction)", Call: true),
        new("path", WordGroup.Cell, "all cells on the way, nearest first: path(up, left)",
            "Every cell on the way in one direction or several, nearest first, as a list: to the edge, or how far you say (path(up, 2), " +
            "path(left, until c => c.count > 0), the cell it stops on included). straight, diagonal and around are four, four and all eight directions.",
            "after a cell", "game.Clicked.path(straight, until c => c.count > 0)", Call: true),
        new("row", WordGroup.Cell, "its row on the board (1: the top one)", "Which row of the board the cell is in, 1 the top one; a merged cell: its first.",
            "after a cell", "here.row = game.Clicked.row"),
        new("column", WordGroup.Cell, "its column on the board (1: the left one)",
            "Which column of the board the cell is in, 1 the left one; a merged cell: its first.", "after a cell", "here.column = game.Clicked.column"),
        new("wide", WordGroup.Cell, "how many columns it covers", "How many columns of the board the cell covers: 1, or more for a merged cell.", "after a cell", "here.wide"),
        new("tall", WordGroup.Cell, "how many rows it covers", "How many rows of the board the cell covers: 1, or more for a merged cell.", "after a cell", "here.tall"),
        new("exists", WordGroup.Cell, "whether there is a cell there", "No when a way led past the edge of the board, or found no such cell; else yes.",
            "after a cell", "game.Head.right.exists"),
        new("Rank", WordGroup.Card, "the card's Rank", "Its rank, Ace to King (and Joker), or the game's own ranks.", "after a card", "this.Rank = Ace"),
        new("Suit", WordGroup.Card, "the card's Suit", "Its suit, or the game's own suits.", "after a card", "cell(17).top.Suit"),
        new("Color", WordGroup.Card, "the card's Color", "Its colour: Red or Black, or the game's own colours.", "after a card", "this.Color = Red"),
        new("Name", WordGroup.Card, "the card's Name", "What players call it: \"Queen of Spades\".", "after a card", "this.Name"),
        new("cell", WordGroup.Card, "the cell it is in", "The cell the card lies in now.", "after a card", "game.Played.first.cell"),
        new("name", WordGroup.Player, "its name", "The player's name, as players see it.", "after a player", "game.Turn.name"),
        new("team", WordGroup.Player, "the player's side", "The side the player is on.", "after a player", "me.team"),
        new("next", WordGroup.Player, "the player after, in seating order (next(2): two further)",
            "The player seated after, going round to the first after the last: with two players, the other one.",
            "after a player", "me.next.Score"),
        new("previous", WordGroup.Player, "the player before, in seating order",
            "The player seated before, going round to the last before the first.", "after a player", "game.Turn.previous"),
        new("left", WordGroup.Timer, "how many seconds are left", "The whole seconds a timer has left (0: its time is over, or it isn't started).",
            "after a timer", "game.Turn_Clock.left"),
        new("running", WordGroup.Timer, "whether it runs", "Yes while the timer runs; no when it is paused, over or not started.",
            "after a timer", "game.Turn_Clock.running"),
        new("player", WordGroup.Timer, "the player it runs for", "The player the timer was started for, or nobody.",
            "after a timer", "game.Turn_Clock.player"),
        new("players", WordGroup.Side, "the side's players", "Every player of the side, as a list.", "after a side", "me.team.players"),
        new("next", WordGroup.Row, "the next row, going round (next(2): two further)",
            "The next row of the table, going round to the first after the last; next(2) is two further.", "after a table's row", "row.next.Hand"),
        new("previous", WordGroup.Row, "the row before, going round",
            "The row before, going round to the last before the first.", "after a table's row", "row.previous.Hand"),
        // v0.53: a Variable column's cell holding a player's, side's or card's variable
        new("of", WordGroup.Row, "whose value: of(player)",
            "After a Variable column's cell that holds a player's, side's or card's variable: whose value to read " +
            "(a game variable's cell is its value already).", "after a Variable column", "lane.Damage.of(lane.Player)", true),

        // ---- after a list's dot
        new("count", WordGroup.List, "how many", "How many there are; count(x => ...) counts those that pass.", "after a list", "game.Played.count"),
        new("first", WordGroup.List, "the first", "The first one.", "after a list", "moved.first.Rank"),
        new("last", WordGroup.List, "the last", "The last one.", "after a list", "game.Played.last"),
        new("at", WordGroup.List, "one by its place: at(0)", "One by its place, counted from 0.", "after a list", "game.players.at(0)", true),
        // v0.61
        new("random", WordGroup.List, "one of them by chance (random(3): three different ones)",
            "One of them by chance; random(3) is three different ones, as a list. In a step's boxes, a starting value and a timer's time only: there it is worked " +
            "out once. To ask for it elsewhere, set a variable to it first and ask for the variable.",
            "after a list, in a step, a starting value or a timer's time", "tables.Spots.where(s => s.Cell.count = 0).random.Cell"),
        new("has", WordGroup.List, "whether it holds: has(x)", "Whether the list holds it.", "after a list", "game.Winners.has(me)", true),
        new("where", WordGroup.List, "the items that pass: where(x => ...)",
            "The ones a condition holds for, or the ones with these values: where(Player = me) is where(x => x.Player = me).",
            "after a list", "tables.Lanes.where(Player = me)", true),
        new("find", WordGroup.List, "the one that passes: find(Name = value)",
            "The one item with these values (or that passes x => ...), or nothing. Name several to pick one row by them: " +
            "find(Player = me, Lane = 2). More than one match is a mistake the host is told about.",
            "after a list", "tables.Seats.find(Hand = this.cell).Player", true),
        new("any", WordGroup.List, "whether one passes: any(x => ...)", "Whether at least one passes.", "after a list",
            "game.players.any(p => p.Score > 100)", true),
        new("all", WordGroup.List, "whether all pass: all(x => ...)", "Whether every one passes.", "after a list",
            "moved.all(c => c.Suit = Hearts)", true),
        new("map", WordGroup.List, "a value of each: map(x => ...)", "A value worked out for each one.", "after a list",
            "game.players.map(p => p.Score)", true),
        new("sum", WordGroup.List, "adds them", "All of them added up.", "after a list", "game.players.Score.sum"),
        new("max", WordGroup.List, "the biggest", "The biggest.", "after a list", "game.players.Score.max"),
        new("min", WordGroup.List, "the smallest", "The smallest.", "after a list", "game.players.Score.min"),
        new("sort", WordGroup.List, "in order", "In order, smallest first.", "after a list", "game.players.Score.sort"),
        new("reverse", WordGroup.List, "the other way round", "In the other order.", "after a list", "game.Played.reverse"),
        new("distinct", WordGroup.List, "each once", "Each one once.", "after a list", "moved.Suit.distinct"),
        new("take", WordGroup.List, "the first n: take(n)", "The first n.", "after a list", "game.Played.take(2)", true),
        new("skip", WordGroup.List, "without the first n: skip(n)", "Without the first n.", "after a list", "game.Played.skip(1)", true),
        new("plus", WordGroup.List, "with more: plus(x)", "With more added at the end.", "after a list", "game.Winners.plus(me)", true),
        new("without", WordGroup.List, "without some: without(x)", "Without those.", "after a list", "game.players.without(me)", true),
        new("flat", WordGroup.List, "lists in it opened", "A list of lists made one list.", "after a list", "tables.Seats.Hand.cards.flat"),
        new("cards", WordGroup.List, "the cards in them", "The cards lying in a list of cells.", "after a list of cells", "tables.Seats.Hand.cards"),

        // ---- functions
        new("max", WordGroup.Function, "the biggest: max(a, b) or max(list)", "The biggest of the numbers.", Anywhere, "max(game.players.Score)", true),
        new("min", WordGroup.Function, "the smallest: min(a, b) or min(list)", "The smallest of the numbers.", Anywhere, "min(this.Rank, 10)", true),
        new("sum", WordGroup.Function, "adds numbers: sum(list)", "The numbers added up.", Anywhere, "sum(game.players.Score)", true),
        new("avg", WordGroup.Function, "the average: avg(list)", "The average, rounded.", Anywhere, "avg(game.players.Score)", true),
        new("count", WordGroup.Function, "how many: count(list)", "How many there are.", Anywhere, "count(moved)", true),
        new("cards", WordGroup.Function, "the cards in cells: cards(game.Pile)", "How many cards lie in the cells.", Anywhere, "cards(17) = 0", true),
        new("rank", WordGroup.Function, "a rank's place: rank(this.Rank)", "A rank's place in the order of ranks, as a number.", Anywhere,
            "rank(this.Rank) > 10", true),
        new("suit", WordGroup.Function, "a suit's place: suit(this.Suit)", "A suit's place in the order of suits, as a number.", Anywhere,
            "suit(this.Suit)", true),
        new("abs", WordGroup.Function, "without its sign: abs(n)", "The number without its minus.", Anywhere, "abs(game.Bid - game.Taken)", true),
        new("total", WordGroup.Function, "adds a value of every card: total(c => c.Points, 9)",
            "A value of every card in the cells, added up.", Anywhere, "total(c => c.Points, 9)", true),
        new("adds", WordGroup.Function, "whether some cards add up to n: adds(c => c.Points, 11, 9)",
            "Whether some of the cards in the cells add up to the number.", Anywhere, "adds(c => c.Points, 11, 9)", true),
        new("odd", WordGroup.Function, "odd(n)", "Whether the number is odd.", Anywhere, "odd(game.Round)", true),
        new("even", WordGroup.Function, "even(n)", "Whether the number is even.", Anywhere, "even(game.Round)", true),
        new("mod", WordGroup.Function, "the rest after dividing: mod(a, b)", "What is left after dividing a by b.", Anywhere, "mod(game.Round, 4)", true),
        new("from", WordGroup.Function, "the cells cards came from: from(game.Played)", "The cells the cards lie in.", Anywhere,
            "from(game.Played)", true),
        new("players", WordGroup.Function, "players(): how many players", "How many players the game has (every player is game.players).",
            Anywhere, "100 / players()", true),
        new("teams", WordGroup.Function, "teams(): how many sides", "How many sides the game has (every side is game.teams).", Anywhere,
            "teams() = 2", true),
        new("if", WordGroup.Function, "if(condition, then, otherwise)", "One value when the condition holds, another when not.", Anywhere,
            "if(this.Rank = Ace, 11, this.Rank)", true),
        new("range", WordGroup.Function, "the numbers from a to b: range(1, 5)", "The whole numbers from a to b.", Anywhere, "range(1, 5)", true),
        // v0.61
        new("random", WordGroup.Function, "a whole number by chance: random(1, 6)",
            "A whole number by chance, from the first to the last, both included: random(1, 6) is a die. In a step's boxes, a starting value and a " +
            "timer's time only: there it is worked out once, where a condition is asked again and again. To ask for it elsewhere, set a variable to it first " +
            "and ask for the variable.", "a step, a variable's starting value, a timer's time", "random(1, 6)", true),
        new("list", WordGroup.Function, "a list: list(a, b, c)", "A list of the values.", Anywhere, "list(North, South)", true),
        new("cell", WordGroup.Function, "a cell by its number: cell(17)", "A cell of the board, by its number.", Anywhere, "cell(17).top", true),

        // ---- plain words and signs
        new("and", WordGroup.Sign, "both", "Both hold.", Anywhere, "game.Turn = me and game.Phase = Play"),
        new("or", WordGroup.Sign, "either", "At least one holds.", Anywhere, "this.Rank = 8 or this.Suit = game.Lead"),
        new("not", WordGroup.Sign, "the opposite", "The opposite of a yes / no.", Anywhere, "not game.Passed"),
        new("yes", WordGroup.Sign, "yes", "Yes (also true).", Anywhere, "game.Passed = yes"),
        new("no", WordGroup.Sign, "no", "No (also false).", Anywhere, "me.Nil_Bid = no"),
        new("true", WordGroup.Sign, "yes", "Yes.", Anywhere, "game.Passed = true"),
        new("false", WordGroup.Sign, "no", "No.", Anywhere, "game.Passed = false"),
        new("=", WordGroup.Sign, "the same", "The same (<> is not the same).", Anywhere, "game.Phase = Bidding"),
        new("<>", WordGroup.Sign, "not the same", "Not the same.", Anywhere, "this.Suit <> Hearts"),
        new("< > <= >=", WordGroup.Sign, "smaller, bigger", "Smaller, bigger, or the same. Choices compare by their order.", Anywhere,
            "game.Phase > Bidding"),
        new("+ - * /", WordGroup.Sign, "add, take away, times, divide", "Numbers worked out; brackets first.", Anywhere, "(game.Bid + 1) * 10"),
        new("\"...\"", WordGroup.Sign, "a text or a name with spaces", "Quotes keep a text as it is.", Anywhere, "\"Round over\""),
    };

    /// <summary>Every word, the triggers' own words in their place (after the start words).</summary>
    public static IReadOnlyList<FormulaWord> All => _all ??= Fixed.Where(w => w.Group == WordGroup.Start)
        .Concat(GivenWords())
        .Concat(Fixed.Where(w => w.Group != WordGroup.Start))
        .ToList();

    private static List<FormulaWord>? _all;

    /// <summary>The words every trigger gives the rules it starts (moved, changed), each from its trigger's list.</summary>
    private static IEnumerable<FormulaWord> GivenWords() => EngineRegistry.Catalog.Triggers
        .SelectMany(t => t.Gives.Select(g => new FormulaWord(g.Word, WordGroup.Rule, g.Note, Capital(g.Note) + ".",
            $"a rule started by {t.Display}, and its inner rules", g.Example, Picture: g.Word == "moved" ? "moved" : null)))
        .DistinctBy(w => w.Word, StringComparer.OrdinalIgnoreCase);

    public static IEnumerable<FormulaWord> In(WordGroup group) => All.Where(w => w.Group == group);

    /// <summary>A word of a group ("top" after a cell), or null.</summary>
    public static FormulaWord? Of(string word, WordGroup group) =>
        All.FirstOrDefault(w => w.Group == group && string.Equals(w.Word, word.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The words a formula reads as they are, never as a name (game, me, and, moved...): the start words, the
    /// triggers' words and the plain words. A name can't be one of these.
    /// </summary>
    public static IReadOnlySet<string> Reserved => _reserved ??= All
        .Where(w => w.Group is WordGroup.Start or WordGroup.Rule or WordGroup.Sign && w.Word.All(c => char.IsLetter(c)))
        .Select(w => w.Word).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static HashSet<string>? _reserved;

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}

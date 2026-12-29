using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Names;

/// <summary>One thing a formula field may offer where the caret is: what to write, what it is, a short note.</summary>
/// <param name="Text">What is written (Score, players, max).</param>
/// <param name="Kind">game, player, card, column, table, list, function, value, word.</param>
/// <param name="Note">What it is, in words ("the player variable, a number").</param>
/// <param name="Call">Written with "( )" after it (a function or a list's member that takes something).</param>
public sealed record Completion(string Text, string Kind, string Note, bool Call = false)
{
    /// <summary>v0.50: what Go to opens for it (variable, column, table, function, choice, player, team), null: nothing of the game's.</summary>
    public string? Thing { get; init; }

    /// <summary>v0.50: a column's table (Go to's "of").</summary>
    public string? Of { get; init; }

    /// <summary>
    /// v0.53 (n-formula-graph): the thing the word leads to, as <see cref="NameCompletion.LeadKey"/> writes it
    /// (player, team, cell, card, row:Lanes, list:card); null: a plain value, where a formula ends. Worked out by the
    /// same typing the checker uses, so the Map and the walker can't disagree with what formulas give.
    /// </summary>
    public string? Leads { get; init; }

    /// <summary>v0.53: a column read on its key's thing through a keyed table (me.Hand through Seats): that table.</summary>
    public string? Key { get; init; }

    /// <summary>v0.53: a way back to what the thing belongs to (card.cell, player.team).</summary>
    public bool Back { get; init; }
}

/// <summary>
/// v0.50 (one reading of a formula, PO finding 20): a name of a formula as the engine reads it where it is written:
/// its place (End one past), its colour (game, player, card, column, function, value), what it is in words, and
/// what Go to opens. Colours, the hover note and Go to in the builder draw only from this; the list as you type
/// comes from the same member lists (<see cref="NameCompletion.Read"/>), so they can't disagree.
/// </summary>
public sealed record ReadPart(int Start, int End, string Kind, string Hint, string? Thing = null, string? Of = null);

/// <param name="From">Where the word being typed starts (what a pick replaces, up to <paramref name="To"/>).</param>
/// <param name="To">Where it ends.</param>
public sealed record Completions(int From, int To, List<Completion> Items)
{
    /// <summary>
    /// v0.53: why nothing is offered after a dot, when the value before it is a plain one ("a number has nothing after a
    /// dot"; for cards(...) how to write the cards instead). Null when something is offered or nothing is known.
    /// </summary>
    public string? Why { get; init; }
}

/// <summary>
/// v0.50, what a formula field offers as someone types (n-formula-autocomplete): after a dot, what the value before it
/// has, by the same types the checker uses (game. its variables, me. a player's, this. a card's, row. the table's
/// columns, a list its own words and its items' names); a new word, the words a name is reached from, the game's
/// functions, players, sides and choices. Never an error: text that can't be read offers nothing.
/// </summary>
public static class NameCompletion
{
    private static readonly JsonSerializerOptions FileJson = new(JsonSerializerDefaults.Web);
    private const int Most = 40;

    // v0.51 layer 2: what each word of the language means comes from the one list, FormulaWords (the Formula words page
    // says the same)
    private static IEnumerable<FormulaWord> ListWords => FormulaWords.In(WordGroup.List);

    /// <param name="open">v0.50: asked with nothing typed (Ctrl+Space): every word that may start a name there.</param>
    /// <param name="words">v0.51: the words the rule the field is in gives ("moved", "changed:player"); null: none.</param>
    /// <param name="chance">v0.61: the field is worked out once (a step's box, a starting value), so it may ask chance: random(1, 6).
    /// Anywhere else what asks chance isn't offered, and whoever types it is told why.</param>
    public static Completions At(JsonObject game, string? text, int caret, string? table = null, IEnumerable<string>? locals = null,
        bool open = false, IEnumerable<string>? words = null, string? takes = null, bool chance = false)
    {
        var ruleWords = Card_Game_Engine.Engine.Running.RuleWords.Parse(words);
        text ??= "";
        caret = Math.Clamp(caret, 0, text.Length);
        var from = caret;
        while (from > 0 && IsWord(text[from - 1])) from--;
        var to = caret;
        while (to < text.Length && IsWord(text[to])) to++;
        var typed = text[from..caret];
        var none = new Completions(from, to, new());
        if (text[..from].Count(c => c == '"') % 2 == 1) return none; // inside quotes: a text or a choice being written

        var before = from - 1;
        while (before >= 0 && text[before] == ' ') before--;
        var afterDot = before >= 0 && text[before] == '.';
        var schema = SchemaOf(game, out var players, out var teams);
        var rowTable = string.IsNullOrWhiteSpace(table) ? null : schema.Table(table);
        var known = Expression.MultiWordNames(players, teams, schema.Variables);
        var localNames = Named(locals);
        var localTypes = LocalTypes(schema, localNames);
        var asks = chance ? null : Expression.ChanceIn(Around(text, caret), schema, known, rowTable, localTypes);
        if (asks != null) none = none with { Why = Expression.NoChance(asks) };
        if (typed.Length > 0 && char.IsDigit(typed[0])) return none;

        // v0.52: in find( or where( where a name is given a value: the item's own names (a table's columns), at once
        if (!afterDot && ByValuesItem(text, before, schema, known, rowTable) is { } item)
            return new Completions(from, to, Filtered(Of(item, schema).Where(c => c.Kind is not ("list" or "word")).ToList(), typed, true));

        // v0.61: in the brackets of a cell's up(), go(), path()...: the directions and how far, at once
        if (!afterDot && WayWord(text, before, schema, known, rowTable, localTypes, ruleWords) is { } way)
        {
            var (others, no) = typed.Length == 0 ? (new(), new()) : ByChance(Words(text, schema, players, teams, rowTable, localNames, ruleWords));
            var fits = Filtered(OfWay(way), typed, true).Concat(Filtered(others, typed, false)).Take(Most).ToList();
            return new Completions(from, to, fits) { Why = fits.Count == 0 ? NotHere(no) : null };
        }

        // Nothing typed yet: no list on every space, but at the start of an empty field (or asked for) what a name starts with
        var starting = !afterDot && typed.Length == 0 && (open || text.Trim().Length == 0);
        if (!afterDot && typed.Length == 0 && !starting) return none;

        var (items, barred) = ByChance(afterDot
            ? Members(text, before, schema, known, rowTable, teams, localTypes, ruleWords)
            // (v0.57: where a sound or an icon goes, their names come first)
            : Picked(game, takes).Concat(Words(text, schema, players, teams, rowTable, localNames, ruleWords)).ToList());
        // v0.53: what each one leads to, typed as it would be written there (the walker steps by it)
        var chain = afterDot ? text[ChainStart(text, before)..before].Trim() : null;
        var offered = Filtered(items, typed, afterDot || starting)
            .Select(c => c with { Leads = StartLead(chain, c) ?? LeadKey(TypeOfWord(chain, c, w => Expression.TypeOf(w, schema, known, rowTable, localTypes, ruleWords))) })
            .ToList();
        string? why = null;
        if (afterDot && offered.Count == 0 && items.Count == 0 && chain is { Length: > 0 })
            why = NothingAfter(chain, Expression.TypeOf(chain, schema, known, rowTable, localTypes, ruleWords));
        if (offered.Count == 0) why = NotHere(barred) ?? why;
        return new Completions(from, to, offered) { Why = why };

        // The words that can be written here, and those that ask chance where it can't be asked
        (List<Completion> Fit, List<Completion> Barred) ByChance(List<Completion> words)
        {
            var no = chance ? new() : words.Where(c => AsksChance(c, schema)).ToList();
            return (words.Except(no).ToList(), no);
        }

        // Why nothing is offered for what is typed: it is a word that asks chance (null: it isn't)
        string? NotHere(List<Completion> no) =>
            typed.Length > 1 && no.Find(c => OneName.Key(c.Text).StartsWith(OneName.Key(typed), StringComparison.Ordinal)) is { } one
                ? Expression.NoChance(afterDot ? "." + one.Text : one.Text + "()") : null;
    }

    /// <summary>v0.61: the word asks chance: random(1, 6), .random, or a function of the game's whose formula does.</summary>
    private static bool AsksChance(Completion word, FormulaSchema schema) => word.Kind switch
    {
        "list" => word.Text == "random",
        "function" => schema.Functions.FirstOrDefault(f => Same(f.Name, word.Text)) is { } own ? schema.AsksChance(own) : word.Text == "random",
        _ => false,
    };

    /// <summary>In a text with {formulas} the one the caret is in, else all of it.</summary>
    private static string Around(string text, int caret)
    {
        var open = caret == 0 ? -1 : text.LastIndexOf('{', caret - 1);
        if (open < 0) return text;
        var close = text.IndexOf('}', open);
        return close < 0 ? text[(open + 1)..] : text[(open + 1)..close];
    }

    /// <summary>v0.53: what to say when a plain value (number, yes/no, text) is followed by a dot.</summary>
    internal static string? NothingAfter(string chain, FormulaType type)
    {
        if (type.Kind is not (FormulaKind.Number or FormulaKind.YesNo or FormulaKind.Text)) return null;
        if (type.Kind == FormulaKind.Number && System.Text.RegularExpressions.Regex.Match(chain, @"^cards\s*\((?<arg>.*)\)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline) is { Success: true } m
            && m.Groups["arg"].Value.Trim() is { Length: > 0 } arg)
            return $"cards({arg}) is a number: how many cards. For the cards write {arg}.cards";
        return type.Kind switch
        {
            FormulaKind.Number => "A number has nothing after a dot.",
            FormulaKind.YesNo => "A yes/no has nothing after a dot.",
            _ => "Text has nothing after a dot.",
        };
    }

    /// <summary>
    /// v0.53: "game" and "tables" are no values but lead on (game.Round, tables.Seats): the Game map's "game" and
    /// "tables" things. Only as start words.
    /// </summary>
    private static string? StartLead(string? chain, Completion word) =>
        chain == null && !word.Call && word.Text is var text && (text.Equals("game", StringComparison.OrdinalIgnoreCase)
            || text.Equals("tables", StringComparison.OrdinalIgnoreCase))
            ? text.ToLowerInvariant()
            : null;

    /// <summary>
    /// v0.53: a thing's key, as the Map and the walker name it: player, team, cell, card, row:Table, list:card. Null
    /// for a plain value (number, yes/no, text, choice), a list of values or of lists, and what can't be told.
    /// </summary>
    public static string? LeadKey(FormulaType type) => type.Kind switch
    {
        FormulaKind.Player => "player",
        FormulaKind.Team => "team",
        FormulaKind.Cell => "cell",
        FormulaKind.Card => "card",
        FormulaKind.Timer => "timer",
        FormulaKind.Row => type.Of == null ? null : "row:" + type.Of,
        // v0.53: a player's, side's or card's variable from a Variable column goes on to .of(...) (whose value)
        FormulaKind.Variable => "variable",
        FormulaKind.List when type.Item is { Kind: not (FormulaKind.List or FormulaKind.Variable) } item && LeadKey(item) is { } of => "list:" + of,
        _ => null,
    };

    /// <summary>
    /// v0.53: the type a word gives where it is offered (after <paramref name="chain"/>'s dot, or as a start word when
    /// it is null). A word written with brackets is tried with a list item's yes (where, find) and then with a number
    /// (at), as people write them.
    /// </summary>
    internal static FormulaType TypeOfWord(string? chain, Completion word, Func<string, FormulaType> typeOf)
    {
        var written = chain == null ? word.Text : $"{chain}.{word.Text}";
        if (!word.Call) return typeOf(written);
        foreach (var with in new[] { "(mapItem => yes)", "(1)", "()" })
            if (typeOf(written + with) is { Kind: not FormulaKind.Unknown } type) return type;
        return FormulaType.Unknown;
    }

    /// <summary>
    /// v0.53: everything a value has after its dot, unfiltered and unlimited (the Game map lists all of it), each with
    /// what it leads to. <paramref name="chain"/> is written as in a formula; <paramref name="locals"/> gives the types
    /// of names it starts with that the game doesn't have.
    /// </summary>
    internal static List<(Completion Word, FormulaType Leads)> AllAfter(FormulaSchema schema, IReadOnlyList<string> known, List<Team> teams,
        string chain, IReadOnlyDictionary<string, FormulaType> locals)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return Members(chain + ".", chain.Length, schema, known, null, teams, locals)
            .Where(c => c.Text.Length > 0 && seen.Add(c.Text))
            .Select(c =>
            {
                var leads = TypeOfWord(chain, c, w => Expression.TypeOf(w, schema, known, null, locals));
                return (c with { Leads = LeadKey(leads) }, leads);
            })
            .ToList();
    }

    private static List<string> Named(IEnumerable<string>? locals) =>
        (locals ?? Array.Empty<string>()).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()).ToList();

    /// <summary>
    /// v0.61: the word of a way over the board (up, go, path) whose brackets the caret is straight in, after "(" or ",":
    /// here.path(up, |. Null: not there, or it isn't asked of a cell.
    /// </summary>
    private static string? WayWord(string text, int before, FormulaSchema schema, IReadOnlyList<string> known, GameTable? rowTable,
        IReadOnlyDictionary<string, FormulaType> locals, Card_Game_Engine.Engine.Running.RuleWords? words)
    {
        if (before < 0 || text[before] is not ('(' or ',')) return null;
        var depth = 0;
        for (var k = before; k >= 0; k--)
        {
            if (text[k] == ')') depth++;
            else if (text[k] == '(' && depth-- == 0)
            {
                var end = k;
                while (end > 0 && text[end - 1] == ' ') end--;
                var start = end;
                while (start > 0 && IsWord(text[start - 1])) start--;
                var word = text[start..end].ToLowerInvariant();
                if (!Expression.LeadsOverTheBoard(word)) return null;
                var dot = start - 1;
                while (dot >= 0 && text[dot] == ' ') dot--;
                if (dot < 0 || text[dot] != '.') return null;
                var head = ChainStart(text, dot);
                var chain = text[head..dot].Trim();
                var on = Expression.TypeOf(chain, schema, known, rowTable, locals, words);
                if (on.Kind == FormulaKind.Unknown && LocalItem(text, head, chain, schema, known, rowTable) is { } item) on = item;
                return on.Kind == FormulaKind.Cell ? word : null;
            }
        }

        return null;
    }

    /// <summary>What can stand in the brackets of a way: its directions (go, path) and how far.</summary>
    private static List<Completion> OfWay(string word)
    {
        var found = new List<Completion>();
        if (word is "go" or "path") found.AddRange(Expression.WayDirections(word == "path").Select(d => new Completion(d.Word, "word", d.Note)));
        found.Add(new("until c => ", "word", "to the first cell this is true of, e.g. c.count > 0"));
        found.Add(new("while c => ", "word", "as long as this is true of the cells, e.g. c.count = 0"));
        found.Add(new(Expression.WayEdge, "word", "to the edge of the board"));
        return found;
    }

    private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '_';

    /// <summary>
    /// v0.52: the item of the list whose find( or where( the caret gives a name in (right after "(" or ","):
    /// tables.Lanes.find(Pl| offers Lanes' columns. Null: not there.
    /// </summary>
    private static FormulaType? ByValuesItem(string text, int before, FormulaSchema schema, IReadOnlyList<string> known, GameTable? rowTable)
    {
        if (before < 0 || text[before] is not ('(' or ',')) return null;
        var depth = 0;
        for (var k = before; k >= 0; k--)
        {
            if (text[k] == ')') depth++;
            else if (text[k] == '(' && depth-- == 0)
            {
                var end = k;
                while (end > 0 && text[end - 1] == ' ') end--;
                var start = end;
                while (start > 0 && IsWord(text[start - 1])) start--;
                if (text[start..end].ToLowerInvariant() is not ("find" or "where")) return null;
                var dot = start - 1;
                while (dot >= 0 && text[dot] == ' ') dot--;
                if (dot < 0 || text[dot] != '.') return null;
                var list = Expression.TypeOf(text[ChainStart(text, dot)..dot].Trim(), schema, known, rowTable);
                return list.Kind == FormulaKind.List && list.Item is { Kind: not FormulaKind.Unknown } item ? item : null;
            }
        }

        return null;
    }

    /// <summary>
    /// v0.50: the type of each of a function's inputs the field reads (the field sends their names: the first function
    /// with an input of that name says its type), so cards. in a function's formula offers what a list of cards has.
    /// </summary>
    private static Dictionary<string, FormulaType> LocalTypes(FormulaSchema schema, List<string> locals)
    {
        var types = new Dictionary<string, FormulaType>(StringComparer.OrdinalIgnoreCase);
        // v0.52: a named row ("lane:Lanes") is a row of its table
        foreach (var (name, table) in Expression.RowLocals(locals).Rows)
            types[name] = FormulaType.RowOf(schema.Table(table)?.Name.Trim() ?? table);
        foreach (var local in locals)
        {
            var input = schema.Functions.SelectMany(f => f.Inputs).FirstOrDefault(i => Same(i.Name, local));
            if (input != null && FormulaType.Parse(input.Type) is { } type && type.Kind != FormulaKind.Unknown) types[local] = type;
        }
        return types;
    }

    /// <summary>The names a formula can use in a game file (its variables, card columns, tables, functions, players, sides).</summary>
    public static FormulaSchema SchemaOf(JsonObject game, out List<Player> players, out List<Team> teams)
    {
        players = Read<List<Player>>(game, "players") ?? new();
        teams = (Read<List<Team>>(game, "teams") ?? new()).Where(t => !t.Solo).ToList();
        var playerList = players;
        var teamList = teams;
        return new FormulaSchema(Read<List<VariableDefinition>>(game, "variables"), new CardColumns(Read<CardColumnSettings>(game, "cardColumns")),
            Read<List<GameTable>>(game, "tables"), Read<List<GameFunction>>(game, "functions"))
        {
            Players = playerList.Select(p => p.Role?.Trim() ?? "").Where(n => n.Length > 0).ToList(),
            Teams = teamList.Select(t => t.Name?.Trim() ?? "").Where(n => n.Length > 0).ToList(),
            Timers = Read<List<Card_Game_Engine.Engine.Timers.TimerDefinition>>(game, "timers") ?? new(),
        };
    }

    private static T? Read<T>(JsonObject game, string key) where T : class
    {
        try
        {
            return game[key]?.Deserialize<T>(FileJson);
        }
        catch (JsonException)
        {
            return null; // a part the page has half written
        }
    }

    /// <summary>The start of the chain that ends at the dot at <paramref name="dot"/> (words, calls and dots).</summary>
    private static int ChainStart(string text, int dot)
    {
        var k = dot - 1;
        while (k >= 0)
        {
            while (k >= 0 && text[k] == ' ') k--;
            if (k >= 0 && text[k] == ')')
            {
                var depth = 0;
                for (; k >= 0; k--)
                {
                    if (text[k] == ')') depth++;
                    else if (text[k] == '(' && --depth == 0) break;
                }
                k--;
            }
            else if (k >= 0 && text[k] == '"')
            {
                // a quoted name ("Seat 1".): the whole quote is the start
                var open = text.LastIndexOf('"', Math.Max(k - 1, 0));
                return open >= 0 && open < k ? open : k + 1;
            }
            var end = k;
            while (k >= 0 && IsWord(text[k])) k--;
            if (k == end) return k + 1;
            var stop = k;
            while (stop >= 0 && text[stop] == ' ') stop--;
            if (stop < 0 || text[stop] != '.') return k + 1;
            k = stop - 1;
        }
        return 0;
    }

    private static List<Completion> Members(string text, int dot, FormulaSchema schema, IReadOnlyList<string> known, GameTable? rowTable,
        List<Team> teams, IReadOnlyDictionary<string, FormulaType> locals, Card_Game_Engine.Engine.Running.RuleWords? words = null)
    {
        var start = ChainStart(text, dot);
        var chain = text[start..dot].Trim();
        switch (chain.ToLowerInvariant())
        {
            case "game":
                return schema.Variables.Where(v => v.Scope == VariableScopeEnum.Game)
                    .Select(v => new Completion(v.Name.Trim(), "game", $"the game's variable, {Words(v)}") { Thing = "variable" })
                    .Concat(schema.Timers.Where(t => !t.Each && t.Name.Trim().Length > 0).Select(t => new Completion(t.Name.Trim(), "game", "the game's timer") { Thing = "timer" })) // v0.60
                    .Concat(FormulaWords.In(WordGroup.Game).Where(w => w.Word != "teams" || teams.Count > 0)
                        .Select(w => new Completion(w.Word, "list", w.Note)))
                    .ToList();
            case "tables":
                return schema.Tables.Select(t => new Completion(t.Name.Trim(), "table", $"the table, {t.Columns.Count} columns") { Thing = "table" }).ToList();
        }

        // A player's or a side's name (North., "Seat 1".)
        var bare = chain.Trim('"', ' ');
        if (schema.Players.Any(p => Same(p, bare))) return Of(FormulaType.Player, schema);
        if (schema.Teams.Any(t => Same(t, bare))) return Of(FormulaType.Team, schema);
        var type = Expression.TypeOf(chain, schema, known, rowTable, locals, words);
        if (type.Kind == FormulaKind.Unknown && LocalItem(text, start, chain, schema, known, rowTable) is { } item) type = item;
        return Of(type, schema);
    }

    /// <summary>
    /// A lambda's item (c in where(c => c.) or total(c => c.Points, ...)): the list's item it is asked of, a card
    /// for total and adds. Null: the chain's head is not one.
    /// </summary>
    private static FormulaType? LocalItem(string text, int start, string chain, FormulaSchema schema, IReadOnlyList<string> known,
        GameTable? rowTable)
    {
        var head = new string(chain.TakeWhile(IsWord).ToArray());
        if (head.Length == 0) return null;
        var lambda = System.Text.RegularExpressions.Regex.Matches(text[..start], $@"(\w+)\s*\(\s*{head}\s*=>").LastOrDefault();
        // v0.61: until c => c. and while c => c. ask each cell of a way
        var stop = System.Text.RegularExpressions.Regex.Matches(text[..start], $@"\b(until|while)\s+{head}\s*=>", System.Text.RegularExpressions.RegexOptions.IgnoreCase).LastOrDefault();
        if (stop != null && stop.Index > (lambda?.Index ?? -1)) return chain[head.Length..].Trim().Length == 0 ? FormulaType.Cell : null;
        if (lambda == null) return null;
        var method = lambda.Groups[1].Value.ToLowerInvariant();
        FormulaType item;
        if (method is "total" or "adds") item = FormulaType.Card;
        else
        {
            var dot = lambda.Index - 1;
            while (dot >= 0 && text[dot] == ' ') dot--;
            if (dot < 0 || text[dot] != '.') return null;
            var list = Expression.TypeOf(text[ChainStart(text, dot)..dot].Trim(), schema, known, rowTable);
            item = list.Kind == FormulaKind.List && list.Item != null ? list.Item
                : list.Kind == FormulaKind.Cell ? FormulaType.Card : FormulaType.Unknown;
        }
        if (item.Kind == FormulaKind.Unknown) return null;
        return chain[head.Length..].Trim().Length == 0 ? item : null; // c.Spot.: deeper than the item is not followed
    }

    /// <summary>What a value of this type has after its dot.</summary>
    private static List<Completion> Of(FormulaType type, FormulaSchema schema)
    {
        var found = new List<Completion>();
        switch (type.Kind)
        {
            case FormulaKind.List:
                found.AddRange(ListWords.Select(w => new Completion(w.Word, "list", w.Note, w.Call)));
                if (type.Item != null && type.Item.Kind != FormulaKind.List)
                    found.AddRange(Of(type.Item, schema).Where(c => c.Kind != "list" && !ListWords.Any(w => w.Word == c.Text))
                        .Select(c => c with { Note = $"{c.Note} (every one's)" }));
                break;
            case FormulaKind.Row:
                if (type.Of != null && schema.Table(type.Of) is { } table)
                    found.AddRange(table.Columns.Select(c => new Completion(c.Name.Trim(), "column", $"the column of {table.Name.Trim()}")
                        { Thing = "column", Of = table.Name.Trim() }));
                // (of is listed with the row's words in Formula words, but it comes after a Variable column's cell)
                found.AddRange(FormulaWords.In(WordGroup.Row).Where(w => w.Word != "of").Select(w => new Completion(w.Word, "word", w.Note)));
                break;
            case FormulaKind.Variable:
                // v0.53: a player's, side's or card's variable read from a Variable column: .of(...) says whose value
                if (FormulaWords.Of("of", WordGroup.Row) is { } of) found.Add(new Completion(of.Word, "word", of.Note, true));
                break;
            case FormulaKind.Timer: // v0.60
                found.AddRange(FormulaWords.In(WordGroup.Timer).Select(w => new Completion(w.Word, "word", w.Note)));
                break;
            case FormulaKind.Card:
            case FormulaKind.Cell:
            case FormulaKind.Player:
            case FormulaKind.Team:
                foreach (var name in schema.Has(type.Kind).Split(", ", StringSplitOptions.RemoveEmptyEntries))
                    found.Add(Member(name, type.Kind, schema));
                break;
        }
        return found;
    }

    private static Completion Member(string name, FormulaKind of, FormulaSchema schema)
    {
        // v0.61: up, path, row... of a cell, unless a table found by cells has a column of that name
        if (of == FormulaKind.Cell && Expression.PlaceWords.Any(w => Same(w, name)) && schema.Keyed(name, ColumnTypeEnum.Cell, ColumnTypeEnum.Cells) == null)
            return new(name, "word", FormulaWords.Of(name, WordGroup.Cell)?.Note ?? "", FormulaWords.Of(name, WordGroup.Cell)?.Call ?? false);
        var def = schema.Variables.FirstOrDefault(v => Same(v.Name, name) && (of == FormulaKind.Card ? v.Scope == VariableScopeEnum.Card
            : of == FormulaKind.Team ? v.Scope == VariableScopeEnum.Team
            : v.Scope is VariableScopeEnum.Player or VariableScopeEnum.Team));
        if (def != null)
        {
            var whose = def.Scope switch { VariableScopeEnum.Card => "card", VariableScopeEnum.Team => "side", _ => "player" };
            return new(name, of == FormulaKind.Card ? "card" : "player", $"the {whose} variable, {Words(def)}") { Thing = "variable" };
        }
        if (of == FormulaKind.Player && schema.Timers.Any(t => t.Each && Same(t.Name, name)))
            return new(name, "player", "the player's own timer") { Thing = "timer" };
        if (of == FormulaKind.Card && schema.Variable(name) is { } own && own.Scope == VariableScopeEnum.Card)
            return new(name, "card", $"the card's own, {Words(own)}") { Thing = "variable" };
        // What every card has (Rank, Suit, Color, or the deck's own columns): a card's value
        if (of == FormulaKind.Card && !Same(name, "cell")) return new(name, "card", $"the card's {name}");
        if (schema.Tables.FirstOrDefault(t => t.Column(name) != null) is { } table)
            return new(name, "column", $"the column of {table.Name.Trim()}, found by {table.KeyColumn?.Name.Trim()}")
                { Thing = "column", Of = table.Name.Trim(), Key = table.Name.Trim() };
        var group = of switch
        {
            FormulaKind.Cell => WordGroup.Cell, FormulaKind.Card => WordGroup.Card,
            FormulaKind.Team => WordGroup.Side, _ => WordGroup.Player,
        };
        // v0.53: back to what the thing belongs to: a card's cell, a player's side
        var back = (of == FormulaKind.Card && Same(name, "cell")) || (of == FormulaKind.Player && Same(name, "team"));
        return new(name, "word", (FormulaWords.Of(name, group) ?? FormulaWords.Of(name, WordGroup.Player))?.Note ?? "") { Back = back };
    }

    private static string Words(VariableDefinition def)
    {
        var shown = string.IsNullOrWhiteSpace(def.ShownAs) ? "" : $", shown as {def.ShownAs.Trim()}";
        return def.Type switch
        {
            VariableTypeEnum.Number => "a number",
            VariableTypeEnum.Boolean => "yes or no",
            VariableTypeEnum.Enum => "one of " + string.Join(", ", def.Options.Take(4).Select(o => o.Name)) + (def.Options.Count > 4 ? ", ..." : ""),
            VariableTypeEnum.Player => "a player",
            VariableTypeEnum.PlayerList => "players",
            VariableTypeEnum.Cards => "cards",
            VariableTypeEnum.Cell => "a cell",
            _ => def.Type.ToString().ToLowerInvariant(),
        } + shown;
    }

    private static List<Completion> Words(string text, FormulaSchema schema, List<Player> players, List<Team> teams, GameTable? rowTable,
        List<string> locals, Card_Game_Engine.Engine.Running.RuleWords? words = null)
    {
        var found = new List<Completion>();
        // The part's row first: in a part "for each row of" a table, most names start there
        if (rowTable != null) found.Add(new("row", "value", $"this row of {rowTable.Name.Trim()}: row.{rowTable.Columns.FirstOrDefault()?.Name.Trim()}"));
        // v0.51: then what started the rule (moved, changed), said as its trigger says it
        foreach (var word in words?.Names() ?? Enumerable.Empty<string>())
            found.Add(new(word, "value", GivenNote(word)));
        // (row only in a part for each row: above)
        // v0.54: in a rule where nobody acts (Game Start, a condition) "me" is nobody: not offered
        found.AddRange(FormulaWords.In(WordGroup.Start).Where(w => w.Word != "row" && !(w.Word == "me" && words is { Acts: false }))
            .Select(w => new Completion(w.Word, "value", w.Note)));
        // v0.52: a named row ("lane:Lanes") is this part's row, said as row is
        var (localNames, rows) = Expression.RowLocals(locals);
        foreach (var (name, table) in rows)
            found.Insert(0, new(name, "value", $"this row of {table}: {name}.{schema.Table(table)?.Columns.FirstOrDefault()?.Name.Trim()}"));
        found.AddRange(localNames.Where(l => !rows.ContainsKey(l)).Select(l => new Completion(l, "value", "an input of the function")));
        found.AddRange(schema.Functions.Where(f => !string.IsNullOrWhiteSpace(f.Name))
            .Select(f => new Completion(f.Name.Trim(), "function", "the game's function", true)));
        found.AddRange(FormulaWords.In(WordGroup.Function).Select(w => new Completion(w.Word, "function", w.Note, true)));
        // (written with _ for a space, as every name: Player_1, v0.50)
        found.AddRange(players.Where(p => !string.IsNullOrWhiteSpace(p.Role)).Select(p => new Completion(OneName.AsWritten(p.Role), "value", "a player")));
        found.AddRange(teams.Where(t => !string.IsNullOrWhiteSpace(t.Name)).Select(t => new Completion(OneName.AsWritten(t.Name), "value", "a side")));
        foreach (var v in schema.Variables.Where(v => v.Type == VariableTypeEnum.Enum))
            found.AddRange(v.Options.Where(o => !string.IsNullOrWhiteSpace(o.Name))
                .Select(o => new Completion(o.Name.Trim(), "value", $"a choice of {v.Name.Trim()}")));
        found.AddRange(FormulaWords.In(WordGroup.Sign).Where(w => w.Word.All(char.IsLetter)).Select(w => new Completion(w.Word, "word", w.Note)));
        return found;
    }

    /// <summary>v0.57: the names of the list the box takes one of, as a formula writes them.</summary>
    private static IEnumerable<Completion> Picked(JsonObject game, string? takes) => takes is null ? Enumerable.Empty<Completion>()
        : Appearance.PickedValue.Names(takes, game["files"] is JsonObject files ? files.Deserialize<Dictionary<string, Files.GameFile>>(FileJson) : null,
                game["effects"] is JsonObject effects ? effects.Deserialize<Dictionary<string, Effects.GameEffect>>(FileJson) : null)
            .Select(n => new Completion(Appearance.PickedValue.InFormula(n.Name), "value", n.Note));

    private static bool Same(string? a, string? b) => OneName.Key(a ?? "") == OneName.Key(b ?? "");

    /// <summary>The ones that start with what is typed, then the ones that hold it, each name once, at most <see cref="Most"/>.</summary>
    private static List<Completion> Filtered(List<Completion> items, string typed, bool afterDot)
    {
        var key = OneName.Key(typed);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unique = items.Where(i => i.Text.Length > 0 && seen.Add(i.Text)).ToList();
        if (key.Length == 0) return afterDot ? unique.Take(Most).ToList() : new();
        var starts = unique.Where(i => OneName.Key(i.Text).StartsWith(key, StringComparison.Ordinal));
        var holds = unique.Where(i => !OneName.Key(i.Text).StartsWith(key, StringComparison.Ordinal) && OneName.Key(i.Text).Contains(key, StringComparison.Ordinal));
        // The word typed in full and nothing longer: nothing to offer
        var list = starts.Concat(holds).Take(Most).ToList();
        return list.Count == 1 && string.Equals(list[0].Text, typed, StringComparison.OrdinalIgnoreCase) ? new() : list;
    }

    // ---- v0.50: the reading of a whole formula (PO finding 20: one reading for colours, hover, Go to and the list)

    private static readonly HashSet<string> Owners = new() { "game", "player", "card", "column" };

    /// <summary>v0.51: what a word a trigger gives means, from the trigger's own list (one place: the builder shows the same line).</summary>
    public static string GivenNote(string word) =>
        EngineRegistry.Catalog.Triggers.SelectMany(t => t.Gives).FirstOrDefault(g => Same(g.Word, word))?.Note ?? "";

    /// <summary>
    /// Every name of a formula as the engine reads it where it is written (<paramref name="table"/>: the table row.
    /// is a row of; <paramref name="locals"/>: a function's inputs). A name after a dot is looked up in what the
    /// value before the dot has (the same lists the list as you type offers), so row.top in a part for each row of
    /// Lanes, where Lanes has no column top, gets no colour. Words of the language (game, me, row...) and the game's
    /// choices, players and sides are values. A path takes its last name's colour (game.Turn.Morale is a player's).
    /// Text that can't be read gives nothing (it is drawn plain).
    /// </summary>
    public static List<ReadPart> Read(JsonObject game, string? text, string? table = null, IEnumerable<string>? locals = null,
        IEnumerable<string>? words = null)
    {
        text ??= "";
        var ruleWords = Card_Game_Engine.Engine.Running.RuleWords.Parse(words);
        var parts = new List<ReadPart>();
        if (text.Trim().Length == 0) return parts;
        var schema = SchemaOf(game, out var players, out var teams);
        var rowTable = string.IsNullOrWhiteSpace(table) ? null : schema.Table(table);
        var known = Expression.MultiWordNames(players, teams, schema.Variables);
        var localNames = Named(locals);
        var localTypes = LocalTypes(schema, localNames);
        List<NameAt> names;
        try
        {
            names = Expression.NamesIn(text, known, localNames);
        }
        catch (ExpressionException)
        {
            return parts;
        }

        // The words a name is reached from (game., me, row. in a part for each row...) and a list item's name (c in c => c.Points)
        var blanked = System.Text.RegularExpressions.Regex.Replace(text, "\"[^\"]*\"", m => new string(' ', m.Length));
        var items = System.Text.RegularExpressions.Regex.Matches(blanked, @"([\p{L}_][\p{L}\p{N}_]*)\s*=>").Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(blanked,
                     @"(?<![\p{L}\p{N}_.])(game|me|owner|this|row|tables|here|moved|changed)(?![\p{L}\p{N}_])"))
        {
            var word = m.Groups[1].Value;
            if (items.Contains(word) || Expression.RowLocals(localNames).Names.Any(l => Same(l, word))) continue;
            var dotted = System.Text.RegularExpressions.Regex.IsMatch(blanked[(m.Index + m.Length)..], @"^\s*\.");
            if (!dotted && !Same(word, "me")) continue;
            if (Same(word, "row") && rowTable == null) continue; // row means nothing outside a part for each row
            parts.Add(new(m.Index, m.Index + m.Length, "value", FormulaWords.Of(word, WordGroup.Start)?.What ?? GivenNote(word)));
        }
        // v0.52: a named row (lane in lane.Facing) is a value as row is
        foreach (var (rowName, rowOf) in Expression.RowLocals(localNames).Rows)
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(blanked,
                         $@"(?<![\p{{L}}\p{{N}}_.]){System.Text.RegularExpressions.Regex.Escape(rowName)}(?![\p{{L}}\p{{N}}_])(?=\s*\.)",
                         System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                parts.Add(new(m.Index, m.Index + m.Length, "value", $"this row of {rowOf}"));

        var choices = schema.Variables.Where(v => v.Type == VariableTypeEnum.Enum).SelectMany(v => v.Options.Select(o => (o.Name, Of: v.Name)))
            .Where(o => !string.IsNullOrWhiteSpace(o.Name)).ToList();
        foreach (var name in names)
        {
            switch (name.Kind)
            {
                case NameKindEnum.Reference:
                case NameKindEnum.Table:
                case NameKindEnum.Member:
                {
                    var dot = name.Start - 1;
                    while (dot >= 0 && text[dot] == ' ') dot--;
                    if (dot < 0 || text[dot] != '.') break;
                    var offered = Members(text, dot, schema, known, rowTable, teams, localTypes, ruleWords);
                    var item = offered.FirstOrDefault(i => Same(i.Text, name.Name));
                    if (item == null) break;
                    if (Owners.Contains(item.Kind)) parts.Add(new(name.Start, name.End, item.Kind, item.Note, item.Thing, item.Of));
                    else if (item.Kind == "table") parts.Add(new(name.Start, name.End, "value", item.Note, item.Thing));
                    break;
                }
                case NameKindEnum.Call:
                    if (schema.Function(name.Name) != null)
                        parts.Add(new(name.Start, name.End, "function", "the game's function", "function"));
                    break;
                case NameKindEnum.Word:
                case NameKindEnum.Text:
                {
                    var written = name.Name.Trim();
                    if (choices.FirstOrDefault(c => Same(c.Name, written)) is { Name: not null } choice)
                        parts.Add(new(name.Start, name.End, "value", $"a choice of {choice.Of.Trim()}", "choice", choice.Of.Trim()));
                    else if (players.Any(p => Same(p.Role, written)))
                        parts.Add(new(name.Start, name.End, "value", "a player", "player"));
                    else if (teams.Any(t => Same(t.Name, written)))
                        parts.Add(new(name.Start, name.End, "value", "a side", "team"));
                    break;
                }
            }
        }

        parts = parts.OrderBy(p => p.Start).ToList();
        // A path takes its last name's colour (row.Lane.top.Cost is a card's): a name joined to the next coloured one
        // by dots and the language's own words (top, first...) gets its kind, and so do those words
        var gap = new System.Text.RegularExpressions.Regex(@"^(?:\s*\.\s*([\p{L}_][\p{L}\p{N}_]*))*\s*\.\s*$");
        var leads = new List<ReadPart>();
        for (var i = parts.Count - 2; i >= 0; i--)
        {
            var (part, next) = (parts[i], parts[i + 1]);
            if (!Owners.Contains(part.Kind) || !Owners.Contains(next.Kind)) continue;
            var between = gap.Match(text[part.End..next.Start]);
            if (!between.Success) continue;
            var hint = $"leads to {text[next.Start..next.End]}, {(next.Hint.StartsWith("leads to ") ? next.Hint[(next.Hint.IndexOf(", ", StringComparison.Ordinal) + 2)..] : next.Hint)}";
            parts[i] = part with { Kind = next.Kind, Hint = hint };
            foreach (System.Text.RegularExpressions.Capture word in between.Groups[1].Captures)
                leads.Add(new(part.End + word.Index, part.End + word.Index + word.Length, next.Kind, hint));
        }
        parts = parts.Concat(leads).OrderBy(p => p.Start).ToList();
        // v0.54: and and or without brackets: the or is marked where the checker's warning is (the builder underlines it)
        foreach (var (start, end) in Expression.MixedOrs(text, known))
            parts.Add(new(start, end, "mixed", "and with or without brackets: this reads as (A and B) or C. Put brackets around the part you mean."));
        parts = parts.OrderBy(p => p.Start).ToList();
        return parts;
    }

    /// <summary>
    /// v0.50 (PO finding 21): the formula with each name written as the game writes it (cost is Cost, game.round is
    /// game.Round, Top_Card a choice written top_card). Only the capitals change: what a name means stays (the engine
    /// reads names whatever their capitals). Names it can't place, and text that can't be read, are left as written.
    /// </summary>
    /// <param name="takes">The list the box takes one of (a sound, an effect), whose own words stay as they are.</param>
    public static string Spell(JsonObject game, string? text, string? table = null, IEnumerable<string>? locals = null, string? takes = null)
    {
        if (string.IsNullOrWhiteSpace(text)) return text ?? "";
        var schema = SchemaOf(game, out var players, out var teams);
        return Spell(schema, players, teams, text, table, locals, takes);
    }

    private static string Spell(FormulaSchema schema, List<Player> players, List<Team> teams, string text, string? table, IEnumerable<string>? locals,
        string? takes = null)
    {
        var rowTable = string.IsNullOrWhiteSpace(table) ? null : schema.Table(table);
        var known = Expression.MultiWordNames(players, teams, schema.Variables);
        var localNames = Named(locals);
        var localTypes = LocalTypes(schema, localNames);
        List<NameAt> names;
        try
        {
            names = Expression.NamesIn(text, known, localNames);
        }
        catch (ExpressionException)
        {
            return text;
        }

        var edits = new List<(int Start, int End, string Text)>();
        void Fix(NameAt name, string? spelled)
        {
            if (spelled == null) return;
            var written = text[name.Start..name.End];
            spelled = spelled.Trim();
            // Only capitals (and _ for a space where the name is written with _): never another name
            if (written != spelled && string.Equals(written.Replace(' ', '_'), spelled.Replace(' ', '_'), StringComparison.OrdinalIgnoreCase))
                edits.Add((name.Start, name.End, written.Contains('_') ? spelled.Replace(' ', '_')
                    : written.Contains(' ') ? spelled.Replace('_', ' ') : spelled));
        }

        var choices = schema.Variables.Where(v => v.Type == VariableTypeEnum.Enum).SelectMany(v => v.Options.Select(o => o.Name))
            .Where(o => !string.IsNullOrWhiteSpace(o)).ToList();
        foreach (var name in names)
        {
            switch (name.Kind)
            {
                case NameKindEnum.Reference:
                case NameKindEnum.Table:
                case NameKindEnum.Member:
                {
                    var dot = name.Start - 1;
                    while (dot >= 0 && text[dot] == ' ') dot--;
                    if (dot < 0 || text[dot] != '.') break;
                    Fix(name, Members(text, dot, schema, known, rowTable, teams, localTypes).FirstOrDefault(i => Same(i.Text, name.Name))?.Text);
                    break;
                }
                case NameKindEnum.Call:
                    Fix(name, schema.Function(name.Name)?.Name);
                    break;
                case NameKindEnum.Word:
                    // (a word of the list the box takes one of, hit in an effect's, is no choice of the game)
                    if (takes != null && name.About == null && Appearance.PickedValue.AppWord(takes, name.Name) != null) break;
                    // (a quoted word is the player's or choice's own text: left as written)
                    var written = name.Name.Trim();
                    Fix(name, choices.FirstOrDefault(c => Same(c, written))
                              ?? players.FirstOrDefault(p => Same(p.Role, written))?.Role
                              ?? teams.FirstOrDefault(t => Same(t.Name, written))?.Name);
                    break;
            }
        }

        // The language's own words before a dot are written small (Game.Turn is game.Turn)
        var blanked = System.Text.RegularExpressions.Regex.Replace(text, "\"[^\"]*\"", m => new string(' ', m.Length));
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(blanked,
                     @"(?<![\p{L}\p{N}_.])(game|me|owner|this|row|tables|here)(?=\s*\.)", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            var word = m.Groups[1].Value;
            if (word == word.ToLowerInvariant() || Expression.RowLocals(localNames).Names.Any(l => Same(l, word)) || edits.Any(e => e.Start == m.Index)) continue;
            edits.Add((m.Index, m.Index + m.Length, word.ToLowerInvariant()));
        }

        return edits.Count == 0 ? text : Expression.ReplaceAt(text, edits.OrderBy(e => e.Start).ToList());
    }

    /// <summary>v0.50 (PO finding 21): every formula of a game spelled as the game writes its names, in place (the AI's games).</summary>
    public static int SpellGame(JsonObject game)
    {
        var speller = new Speller(game);
        speller.Walk();
        return speller.Changed;
    }

    private sealed class Speller : GameWalker
    {
        private readonly FormulaSchema _schema;
        private readonly List<Player> _players;
        private readonly List<Team> _teams;
        public int Changed { get; private set; }

        public Speller(JsonObject game) : base(game) => _schema = SchemaOf(game, out _players, out _teams);

        private string Fixed(string text)
        {
            if (!Expression.LooksLikeFormula(text)) return text;
            // An outer part puts its row.X in first: each table around it, outermost first
            var result = text;
            foreach (var table in RowTables.DefaultIfEmpty(null))
                result = Spell(_schema, _players, _teams, result, table, Locals, Takes);
            return result;
        }

        private void Rewrite(JsonObject holder, string key, Func<string, string> change)
        {
            if (Text(holder[key]) is not { } text) return;
            var changed = change(text);
            if (string.Equals(changed, text, StringComparison.Ordinal)) return;
            holder[key] = changed;
            Changed++;
        }

        protected override void Formula(JsonObject holder, string key) => Rewrite(holder, key, Fixed);
        protected override void Cells(JsonObject holder, string key) => Rewrite(holder, key, t => MapParts(t, p => int.TryParse(p, out _) ? p : Fixed(p)));
        protected override void Message(JsonObject holder, string key) => Rewrite(holder, key, t => MapMessage(t, Fixed));
        protected override void Players(JsonObject holder, string key) => List(holder, key);
        protected override void Teams(JsonObject holder, string key) => List(holder, key);
        protected override void Choices(JsonObject holder, string key) => List(holder, key);
        protected override void Numbers(JsonObject holder, string key) => List(holder, key);

        private void List(JsonObject holder, string key)
        {
            if (holder[key] is JsonArray list)
            {
                for (var i = 0; i < list.Count; i++)
                    if (Text(list[i]) is { } text)
                    {
                        var changed = MapParts(text, p => int.TryParse(p, out _) ? p : Fixed(p));
                        if (changed == text) continue;
                        list[i] = changed;
                        Changed++;
                    }
            }
            else Rewrite(holder, key, t => MapParts(t, p => int.TryParse(p, out _) ? p : Fixed(p)));
        }
    }
}

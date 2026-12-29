using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Names;

/// <summary>An existing name a written one may have meant ("Did you mean").</summary>
/// <param name="Kind">One of <see cref="NameKinds"/>, or "word" for the engine's own (me, count...).</param>
/// <param name="Name">As it would be written in its place: a column of a named table is "Seats.Hand".</param>
/// <param name="Of">A column's table, a choice's variable.</param>
public sealed record CloseName(string Kind, string Name, string? Of);

/// <summary>One thing a missing name could be made as.</summary>
/// <param name="Of">A column's table, a choice's variable (null for the rest).</param>
/// <param name="Words">What it is in plain words ("a number each player has"), for the strip and the warning.</param>
/// <param name="Sure">Everything about it is told by the writing: it may be made without asking (Create automatically).</param>
/// <param name="Draft">The thing exactly as the game file holds it, without an id (the builder gives the next free one).</param>
public sealed record NameCandidate(string Kind, string? Of, string Words, bool Sure, JsonObject Draft);

/// <summary>A name written in a formula that names nothing in the game.</summary>
/// <param name="Start">Where it is in the text as written (with <paramref name="End"/>, one past its last character).</param>
/// <param name="WrittenAs">reference (game.X), table (tables.X), member (me.X), call (X(...)), word (X) or text ("X").</param>
/// <param name="Close">"Did you mean": nearest first, at most 3.</param>
/// <param name="OtherKind">The name is another kind of thing, written the wrong way ("Total is a function: write Total(...)").</param>
/// <param name="Candidates">What it could be made as, most likely first; empty when nothing can be guessed.</param>
public sealed record MissingName(string Name, int Start, int End, string WrittenAs, List<CloseName> Close, string? OtherKind,
    List<NameCandidate> Candidates);

/// <summary>
/// Finds the names a formula writes that name nothing in the game, and guesses what each should be (v0.49, "create
/// a missing name where it is typed"; design: .planning/v0.49-design.md sections 1 and 2). The engine guesses, not
/// the page: a formula's words and what each word is (an engine word, a card's value like Hearts, a list's item
/// c =&gt; ...) are known only here (<see cref="Expression.NamesIn"/>), and a second reader in the builder would drift.
///
/// What a missing name is comes from how it is written (one method per <see cref="NameKindEnum"/>: the "writing
/// table"); its type from the box and its neighbours (<see cref="Evidence"/>); whose it is from its owner
/// (<see cref="Whose"/>). A draft is what that page's own "Add" makes, so nothing made here can't be made by hand.
/// A kind of thing is described once (<see cref="Describe"/>), for the offer and the checker's warning alike.
/// </summary>
public sealed class NameGuess
{
    private static readonly JsonSerializerOptions FileJson = new(JsonSerializerDefaults.Web);

    /// <summary>What a choice's name can't hold (as a rename refuses them): it would not read back as the same name.</summary>
    private static readonly char[] NotInNames = { '[', ']', ':', '"', '{', '}' };

    /// <summary>Functions every argument of which is a number: a missing name inside one is a number.</summary>
    private static readonly HashSet<string> NumberFunctions = new(StringComparer.OrdinalIgnoreCase)
        { "max", "min", "sum", "avg", "abs", "mod", "odd", "even" };

    /// <summary>What "takes" says about a name that is the whole formula of its box.</summary>
    private static readonly Dictionary<string, VariableTypeEnum> BoxTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["number"] = VariableTypeEnum.Number, ["condition"] = VariableTypeEnum.Boolean, ["player"] = VariableTypeEnum.Player,
        ["players"] = VariableTypeEnum.PlayerList, ["cells"] = VariableTypeEnum.Cell, ["cards"] = VariableTypeEnum.Cards,
    };

    private readonly string? _takes;
    private readonly bool _people;
    private readonly string? _table;
    private readonly List<string> _locals;
    private readonly List<string> _localsGiven;
    private readonly List<VariableDefinition> _variables;
    private readonly CardColumns _cards;
    private readonly List<GameTable> _tables;
    private readonly List<GameFunction> _functions;
    private readonly List<Player> _players;
    private readonly List<Team> _teams;
    private readonly List<string> _buttons;
    private readonly List<Card_Game_Engine.Engine.Timers.TimerDefinition> _timers;
    private readonly IReadOnlyList<string> _multiWord;

    private NameGuess(JsonObject game, string? takes, IEnumerable<string>? locals, string? table)
    {
        _takes = string.IsNullOrWhiteSpace(takes) ? null : takes.Trim();
        // v0.59: where an effect comes from or goes to (cards, cells and players), and its words, where {amount} is no name
        _people = _takes is "player" or "players" or "spots";
        if (_takes == "spots") _takes = "cards";
        _table = string.IsNullOrWhiteSpace(table) ? null : table.Trim();
        _localsGiven = (locals ?? Array.Empty<string>()).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => l.Trim()).ToList();
        _locals = Expression.RowLocals(_localsGiven).Names; // (v0.52: a named row comes as "lane:Lanes")
        _variables = Read<List<VariableDefinition>>(game, "variables") ?? new();
        _cards = new CardColumns(Read<CardColumnSettings>(game, "cardColumns"));
        _tables = Read<List<GameTable>>(game, "tables") ?? new();
        _functions = Read<List<GameFunction>>(game, "functions") ?? new();
        _players = Read<List<Player>>(game, "players") ?? new();
        _teams = (Read<List<Team>>(game, "teams") ?? new()).Where(t => !t.Solo).ToList();
        _buttons = (game["manualTriggers"] as JsonArray ?? new JsonArray()).OfType<JsonObject>()
            .Select(b => b["name"] is JsonValue v && v.TryGetValue<string>(out var n) ? n : null).OfType<string>().ToList();
        _timers = Read<List<Card_Game_Engine.Engine.Timers.TimerDefinition>>(game, "timers") ?? new();
        _multiWord = Expression.MultiWordNames(_players, _teams, _variables.Concat(_cards.All));
    }

    private static T? Read<T>(JsonObject game, string key) where T : class
    {
        try
        {
            return game[key]?.Deserialize<T>(FileJson);
        }
        catch (JsonException)
        {
            return null; // a part the page has half written: the checker says what is wrong with it
        }
    }

    /// <summary>
    /// Every name the text writes that names nothing in the game, in the order written. Never an error: text that is
    /// not a formula has none, and text that can't be read yet (still being typed) is read as far as its words go.
    /// </summary>
    /// <param name="game">The game as the open page would apply it.</param>
    /// <param name="text">The field's text.</param>
    /// <param name="takes">What the box takes: number, condition, text, player, players, cells, cards, spots, effectText (null: not told).</param>
    /// <param name="locals">A function's inputs and names, when the field is one of its formulas.</param>
    /// <param name="table">The table whose cell (or column formula) the field is, if it is one: a name there may be a column of it.</param>
    /// <param name="chance">v0.61: the box may ask chance, so random may be what was meant ("Did you mean").</param>
    public static List<MissingName> Missing(JsonObject game, string? text, string? takes = null, IEnumerable<string>? locals = null,
        string? table = null, bool chance = false)
    {
        if (string.IsNullOrWhiteSpace(text)) return new();
        return new NameGuess(game, takes, locals, table) { _chance = chance }.Find(text);
    }

    private bool _chance;

    /// <summary>What may be meant here: random only where the box may ask chance.</summary>
    private bool Fits(string word) => _chance || word != "random";

    private List<MissingName> Find(string text)
    {
        var found = new List<MissingName>();
        foreach (var (piece, offset) in Pieces(text))
        {
            if (!Expression.LooksLikeFormula(piece))
            {
                if (TakesPlayers && Person(piece) is { } person) found.Add(Shifted(person, offset));
                continue;
            }

            List<NameAt> names;
            try
            {
                names = Expression.NamesIn(piece, _multiWord, _localsGiven);
            }
            catch (ExpressionException)
            {
                continue; // a quote not closed yet: nothing to read
            }

            // Text that can't be read as a formula may be plain words ("Pass (3 cards)"): only what is plainly a name,
            // after a dot, is taken as one there
            var readable = Readable(piece, names.Where(n => n.Kind == NameKindEnum.Call).Select(n => n.Name));
            foreach (var name in names)
            {
                if (!readable && name.Kind is not (NameKindEnum.Reference or NameKindEnum.Table or NameKindEnum.Member)) continue;
                var missing = name.Kind switch
                {
                    NameKindEnum.Reference => Reference(piece, name),
                    NameKindEnum.Table => TableName(piece, name),
                    NameKindEnum.Member => Member(piece, name),
                    NameKindEnum.Call => Call(piece, name),
                    _ => Word(name),
                };
                if (missing != null) found.Add(Shifted(Unclashed(missing), offset));
            }
        }

        return found.OrderBy(m => m.Start).ToList();
    }

    /// <summary>
    /// v0.49, one name one thing (<see cref="OneName"/>): what a missing name could be made as, without anything
    /// whose name another thing has (a "Point Value" variable when a column PointValue exists).
    /// </summary>
    private MissingName Unclashed(MissingName missing)
    {
        _holders ??= OneName.Holders(_variables, _functions, _tables, _cards);
        // As OneName holds them: a variable's scope (a player's or a side's is read me.X, as a keyed table's column is)
        bool Free(string kind, string? name, string? of, bool scoped = false, bool byOwner = false) =>
            !OneName.SharedKinds.Contains(kind) || !_holders.Any(h => OneName.Clash(h, new NameHolder(kind, name ?? "", of, "", "", scoped, byOwner)));
        bool FreeCandidate(NameCandidate c)
        {
            var scope = c.Draft["scope"] is JsonValue v && v.TryGetValue<int>(out var n) ? (VariableScopeEnum)n : VariableScopeEnum.Game;
            return c.Kind switch
            {
                NameKinds.Variable => Free(c.Kind, c.Draft["name"]?.ToString(), c.Of, scope != VariableScopeEnum.Game,
                    scope is VariableScopeEnum.Player or VariableScopeEnum.Team),
                NameKinds.Column => Free(c.Kind, c.Draft["name"]?.ToString(), c.Of, false,
                    c.Of != null && Table(c.Of)?.KeyColumn != null),
                _ => Free(c.Kind, c.Draft["name"]?.ToString(), c.Of),
            };
        }
        var kept = missing.Candidates.Where(c =>
            FreeCandidate(c) &&
            (c.Kind != NameKinds.Table || (c.Draft["columns"] as JsonArray ?? new JsonArray()).OfType<JsonObject>()
                .All(column => Free(NameKinds.Column, column["name"]?.ToString(), c.Draft["name"]?.ToString())))).ToList();
        return kept.Count == missing.Candidates.Count ? missing : missing with { Candidates = kept };
    }

    private List<NameHolder>? _holders;

    private static MissingName Shifted(MissingName missing, int offset) =>
        missing with { Start = missing.Start + offset, End = missing.End + offset };

    private bool TakesPlayers => _people;

    /// <summary>The formulas of the text with where each starts: a list's parts, a message's {...} parts, else the whole.</summary>
    private IEnumerable<(string Piece, int Offset)> Pieces(string text)
    {
        if (_takes is "cells" or "cards" or "players" or "player")
        {
            foreach (var (part, start) in GameWalker.Parts(text))
                if (part.Trim().Length > 0 && !int.TryParse(part.Trim(), out _))
                    yield return (part, start);
        }
        else if (_takes is "text" or "effectText")
        {
            // A text is words, and its {...} parts are formulas (as the engine shows a message)
            foreach (Match match in Regex.Matches(text, @"\{([^{}]*)\}"))
                if (_takes == "text" || !Effects.EffectSettings.AmountWord.IsMatch(match.Value))
                    yield return (match.Groups[1].Value, match.Groups[1].Index);
        }
        else
        {
            yield return (text, 0);
        }
    }

    /// <param name="calls">The functions the piece calls: read as known here, since a missing one is what is looked for.</param>
    private bool Readable(string piece, IEnumerable<string> calls)
    {
        try
        {
            Expression.Check(piece, _multiWord, calls.ToList(), _locals);
            return true;
        }
        catch (ExpressionException)
        {
            return false;
        }
    }

    // ------------------------------------------------------------------ what the game has

    private static bool Same(string? a, string? b) => string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>A variable by name: the game's own, else a card's own (Rank, Suit... by the game's name or the standard one).</summary>
    private VariableDefinition? Variable(string name) => _variables.FirstOrDefault(v => Same(v.Name, name)) ?? _cards.Find(name);

    /// <summary>v0.60: a timer's name (what may come after its own dot the checker says).</summary>
    private bool IsTimer(string name) => _timers.Any(t => Same(t.Name, name));

    private GameTable? Table(string name) => _tables.FirstOrDefault(t => Same(t.Name, name));

    /// <summary>The columns a name means: "Seats.Hand" (that table's), or "Hand" (every table that has one).</summary>
    private List<(GameTable Table, TableColumn Column)> Columns(string name)
    {
        var dot = name.IndexOf('.');
        if (dot > 0 && Table(name[..dot]) is { } table)
            return table.Column(name[(dot + 1)..]) is { } column ? new() { (table, column) } : new();
        return _tables.Where(t => t.Column(name) != null).Select(t => (t, t.Column(name)!)).ToList();
    }

    private bool IsFunction(string name) =>
        _functions.Any(f => Same(f.Name, name)) || Expression.BuiltInFunctions.Contains(name.Trim().ToLowerInvariant());

    private Player? PlayerNamed(string name) => _players.FirstOrDefault(p => OneName.SameWords(p.Role, name));

    private bool IsPerson(string name) => PlayerNamed(name) != null || _teams.Any(t => OneName.SameWords(t.Name, name));

    /// <summary>Every kind of thing the game has under this name, with what it belongs to.</summary>
    private IEnumerable<(string Kind, string? Of)> Taken(string name)
    {
        if (Variable(name) != null) yield return (NameKinds.Variable, null);
        foreach (var (table, _) in Columns(name)) yield return (NameKinds.Column, table.Name.Trim());
        if (IsFunction(name)) yield return (NameKinds.Function, null);
        if (Table(name) != null) yield return (NameKinds.Table, null);
        foreach (var variable in _variables.Concat(_cards.All).Where(v => v.Options.Any(o => Same(o.Name, name))))
            yield return (NameKinds.Choice, variable.Name.Trim());
        if (PlayerNamed(name) != null) yield return (NameKinds.Player, null);
        if (_teams.Any(t => OneName.SameWords(t.Name, name))) yield return (NameKinds.Team, null);
        if (IsTimer(name)) yield return (NameKinds.Timer, null);
        if (_buttons.Any(b => Same(b, name))) yield return (NameKinds.Button, null);
    }

    /// <summary>How a variable is reached by whose it is: game.X, me.X, this.X.</summary>
    private static string Reach(VariableDefinition variable) => variable.Scope switch
    {
        VariableScopeEnum.Game => $"game.{variable.Name.Trim()}",
        VariableScopeEnum.Card => $"this.{variable.Name.Trim()} (or cell(17).top.{variable.Name.Trim()})",
        _ => $"me.{variable.Name.Trim()} (or a player's name before the dot)",
    };

    /// <summary>
    /// "Total is a function: write Total(...)": the name is a thing of a kind the writing doesn't allow. That is a
    /// wrong shape, not a missing thing, so it gets this one line and nothing to make.
    /// </summary>
    private string? OtherKind(string name, params string[] allowed)
    {
        var (kind, of) = Taken(name).FirstOrDefault(t => !allowed.Contains(t.Kind));
        if (kind == null) return null;
        var n = name.Trim();
        return kind switch
        {
            NameKinds.Variable => $"{n} is a variable: write {Reach(Variable(n)!)}",
            NameKinds.Column => $"{n} is a column of {of}: write row.{n}, me.{n} or tables.{of}.{n}",
            NameKinds.Function => $"{n} is a function: write {n}(...)",
            NameKinds.Table => $"{n} is a table: write tables.{n}.{Table(n)!.Columns.FirstOrDefault()?.Name.Trim() ?? "column"}",
            NameKinds.Timer => $"{n} is a timer: write game.{n}.left, or me.{n}.left for one each player has",
            NameKinds.Choice => $"{n} is a choice of {of}: write it on its own, e.g. game.{of} = {n}",
            NameKinds.Player => $"{n} is a player: write it on its own, or before a dot ({n}.Score)",
            NameKinds.Team => $"{n} is a side: write it on its own, or before a dot ({n}.Score)",
            _ => $"{n} is a button: formulas don't read buttons",
        };
    }

    /// <summary>A name that can be given to a variable, a column, a table or a function: one word that reads after a dot, no engine word.</summary>
    private static bool Legal(string name) => Expression.IsDotName(name) && !Expression.IsEngineWord(name) && !Same(name, "all");

    /// <summary>A name a choice can be given: not empty, nothing a formula reads otherwise, no engine word.</summary>
    private static bool LegalWord(string name) =>
        name.Trim().Length > 0 && name.IndexOfAny(NotInNames) < 0 && !Expression.IsEngineWord(name) && !Same(name, "all");

    // ------------------------------------------------------------------ the writing table: what each way of writing is

    /// <summary>game.X: one of the game's own variables.</summary>
    private MissingName? Reference(string piece, NameAt name)
    {
        var written = name.Name;
        if (IsTimer(written)) return null; // v0.60
        if (Variable(written) != null) return null; // another's (me.X) is the checker's to say: it is no missing name
        var other = OtherKind(written, NameKinds.Variable);
        var (types, told) = Evidence(piece, ChainStart(piece, name.Start), name.End);
        var candidates = new List<NameCandidate>();
        if (other == null && Legal(written)) candidates.Add(VariableCandidate(written, types, told, VariableScopeEnum.Game));
        var near = CloseNames.Nearest(written, _variables.Where(v => v.Scope == VariableScopeEnum.Game)
            .Select(v => new CloseName(NameKinds.Variable, v.Name.Trim(), null))
            .Concat(_timers.Where(t => !t.Each).Select(t => new CloseName(NameKinds.Timer, t.Name.Trim(), null))), c => c.Name);
        return new(written, name.Start, name.End, "reference", near, other, Sure(candidates, near));
    }

    /// <summary>tables.X: a table (made with the column the formula asks of it, if it asks one).</summary>
    private MissingName? TableName(string piece, NameAt name)
    {
        var written = name.Name;
        if (Table(written) != null) return null;
        var other = OtherKind(written, NameKinds.Table);
        var candidates = new List<NameCandidate>();
        var asked = NextToken(piece, name.End) is { Text: "." } dot && NextToken(piece, dot.End) is { Kind: 'w' } column &&
                    NextToken(piece, column.End) is not { Text: "(" }
            ? column.Text
            : null;
        if (other == null && Legal(written))
        {
            var (types, _) = asked != null ? Evidence(piece, ChainStart(piece, name.Start), ChainEnd(piece, name.End)) : (new(), false);
            var draft = new JsonObject
            {
                ["name"] = written,
                ["columns"] = asked != null && Legal(asked)
                    ? new JsonArray(new JsonObject { ["name"] = asked, ["type"] = ColumnType(types.FirstOrDefault().Type) })
                    : new JsonArray(),
                ["rows"] = new JsonArray(),
            };
            candidates.Add(new(NameKinds.Table, null, Describe(NameKinds.Table, draft, null), false, draft)); // a table needs its rows
        }

        var near = CloseNames.Nearest(written, _tables, t => t.Name).Select(t => new CloseName(NameKinds.Table, t.Name.Trim(), null)).ToList();
        return new(written, name.Start, name.End, "table", near, other, candidates);
    }

    /// <summary>
    /// owner.X: what stands before the dot says whose: a variable each player, side or card has, or a column of the
    /// table whose row it is (row.X, tables.Seats.X) or whose rows are found by that player, side or cell.
    /// </summary>
    /// <summary>The first word of the chain that ends at the dot at <paramref name="dot"/> (cards in cards.first.).</summary>
    private static string? ChainHead(string piece, int dot)
    {
        var i = dot - 1;
        var depth = 0;
        for (; i >= 0; i--)
        {
            var c = piece[i];
            if (c == ')') depth++;
            else if (c == '(') { if (depth == 0) break; depth--; }
            else if (depth == 0 && !(char.IsLetterOrDigit(c) || c == '_' || c == '.')) break;
        }
        var chain = piece[(i + 1)..dot].Trim();
        var head = new string(chain.TakeWhile(ch => char.IsLetterOrDigit(ch) || ch == '_').ToArray());
        return head.Length > 0 ? head : null;
    }

    private MissingName? Member(string piece, NameAt name)
    {
        var written = name.Name;
        if (Expression.BuiltInMembers.Contains(written) || written is "top" or "next" or "previous") return null;
        // What comes before the dot says whose it is; what comes around the whole says its type
        var dot = PrevToken(piece, name.Start);
        // v0.60: a timer, or one of its words after it (left in game.Turn_Clock.left; after a mistyped timer too: that name is the missing one)
        if (IsTimer(written)) return null;
        if (dot is { Text: "." } && PrevToken(piece, dot.Start) is { Kind: 'w' } before &&
            (IsTimer(before.Text) || (_timers.Count > 0 && Variable(before.Text) == null && Columns(before.Text).Count == 0 && FormulaWords.Of(written, WordGroup.Timer) != null)))
            return null;
        var whose = dot is { Text: "." } ? WhoseBefore(piece, dot.Start) : (Scope: VariableScopeEnum.Player, Told: false, Table: (GameTable?)null);
        // v0.50: after a function's input (cards.count, hand.first.Rank) what is there depends on what the input holds:
        // the checker reads it with the function's types, the field doesn't guess
        if (dot is { Text: "." } && ChainHead(piece, dot.Start) is { } head && _locals.Any(l => Same(l, head))) return null;
        var columns = Columns(written);
        // v0.50: a row of a known table (row. in a part for each row of it, tables.T.) has only that table's columns:
        // a column of another table there is missing, as the checker says
        var ofThatTable = whose is { Told: true, Table: not null } && whose.Table.Columns.Any(c => Same(c.Name, written));
        var elsewhere = whose is { Told: true, Table: not null } && !ofThatTable && columns.Count > 0;
        if (ofThatTable || (columns.Count > 0 && !elsewhere)) return null;
        var variable = Variable(written);
        if (variable != null && variable.Scope != VariableScopeEnum.Game && !elsewhere) return null;
        var other = elsewhere ? null : variable != null
            ? $"{written} belongs to the game, not to each one: write game.{written}"
            : OtherKind(written, NameKinds.Variable, NameKinds.Column);
        var (types, told) = Evidence(piece, ChainStart(piece, name.Start), name.End);
        var candidates = new List<NameCandidate>();
        if (other == null && Legal(written))
        {
            if (whose.Table != null)
                candidates.Add(ColumnCandidate(whose.Table.Name.Trim(), written, types, told && whose.Told));
            else
            {
                candidates.Add(VariableCandidate(written, types, told && whose.Told, whose.Scope));
                // a player's or side's value may live in a table with a row per player or side: two homes, the person chooses
                foreach (var table in _tables.Where(t => KeyedBy(t, whose.Scope)))
                    candidates.Add(ColumnCandidate(table.Name.Trim(), written, types, false));
            }
        }

        var names = _variables.Where(v => v.Scope != VariableScopeEnum.Game).Concat(_cards.All)
            .Select(v => new CloseName(NameKinds.Variable, v.Name.Trim(), null))
            .Concat(_tables.SelectMany(t => t.Columns.Select(c => new CloseName(NameKinds.Column, c.Name.Trim(), t.Name.Trim()))))
            .Concat(Expression.BuiltInMembers.Select(m => new CloseName("word", m, null)));
        var preferred = candidates.FirstOrDefault()?.Kind ?? NameKinds.Variable;
        var near = CloseNames.Nearest(written, names, c => c.Name, c => c.Kind == preferred);
        return new(written, name.Start, name.End, "member", near.Where(n => n.Kind != "word" || Fits(n.Name)).ToList(), other, Sure(candidates, near));
    }

    /// <summary>X(...): a function of the game's own, its inputs read from what is written between the brackets.</summary>
    private MissingName? Call(string piece, NameAt name)
    {
        var written = name.Name;
        if (IsFunction(written) || Expression.IsEngineWord(written)) return null; // "and (", "not (": brackets, not a call
        var other = OtherKind(written, NameKinds.Function);
        var names = _functions.Select(f => (Name: f.Name.Trim(), Own: true))
            .Concat(Expression.BuiltInFunctions.Select(f => (Name: f, Own: false)));
        var near = CloseNames.Nearest(written, names, f => f.Name);
        var candidates = new List<NameCandidate>();
        // Close to one of the engine's own (cuont): a typo, never offered as a new function
        if (other == null && near.All(n => n.Own))
        {
            var draft = new JsonObject
            {
                ["name"] = written,
                ["inputs"] = new JsonArray(Inputs(piece, name.End).Select(i => (JsonNode)new JsonObject { ["name"] = i.Name, ["type"] = i.Type }).ToArray()),
                ["formula"] = "",
            };
            candidates.Add(new(NameKinds.Function, null, Describe(NameKinds.Function, draft, null), false, draft)); // it needs its formula
        }

        return new(written, name.Start, name.End, "call", near.Where(n => n.Own || Fits(n.Name)).Select(n => new CloseName(NameKinds.Function, n.Name, null)).ToList(),
            other, candidates);
    }

    /// <summary>
    /// A word or "text" compared with a named value (game.Phase = X): one of that variable's choices, or a player or side for a
    /// Player variable. Anything else on its own is plain text, never missing.
    /// </summary>
    private MissingName? Word(NameAt name)
    {
        if (name.About == null) return null;
        var written = name.Name.Trim();
        var writtenAs = name.Kind == NameKindEnum.Text ? "text" : "word";
        var variable = Variable(name.About);
        if (variable == null)
        {
            // A column of choices reads its variable's; one of players reads players; a reference that is missing
            // itself is made with this word as its first choice (its own draft), so the word is not listed twice
            var columns = Columns(name.About);
            if (columns.Count != 1) return null;
            var column = columns[0].Column;
            variable = column.Kind == ColumnTypeEnum.Choice && column.Of != null ? Variable(column.Of)
                : column.Kind is ColumnTypeEnum.Player or ColumnTypeEnum.Players ? new VariableDefinition { Type = VariableTypeEnum.Player }
                : null;
            if (variable == null) return null;
        }

        if (variable.Type == VariableTypeEnum.Enum && variable.Options.Count > 0)
        {
            if (variable.Options.Any(o => Same(o.Name, written))) return null;
            var of = variable.Name.Trim();
            var near = CloseNames.Nearest(written, variable.Options, o => o.Name)
                .Select(o => new CloseName(NameKinds.Choice, o.Name.Trim(), of)).ToList();
            var other = OtherKind(written, NameKinds.Choice);
            var candidates = new List<NameCandidate>();
            // The cards' own choices (a suit, a rank) are the deck's: made on the deck's page, not here
            if (other == null && LegalWord(written) && _variables.Contains(variable))
            {
                var draft = new JsonObject { ["name"] = written };
                candidates.Add(new(NameKinds.Choice, of, Describe(NameKinds.Choice, draft, of), near.Count == 0, draft));
            }

            return new(written, name.Start, name.End, writtenAs, near, other, candidates);
        }

        if (variable.Type is VariableTypeEnum.Player or VariableTypeEnum.PlayerList)
            return IsPerson(written) ? null : Person(written, name.Start, name.End, writtenAs);
        return null;
    }

    /// <summary>A plain name in a box of players ("North, Nroth"): a player or side, or missing.</summary>
    private MissingName? Person(string piece)
    {
        var written = piece.Trim();
        if (written.Length == 0 || int.TryParse(written, out _) || Same(written, "me") || IsPerson(written)) return null;
        var start = piece.IndexOf(written, StringComparison.Ordinal);
        return Person(written, start, start + written.Length, "word");
    }

    private MissingName Person(string written, int start, int end, string writtenAs)
    {
        // As it must be typed: _ for a space (Player_1, v0.50 PO finding 30)
        var names = _players.Select(p => new CloseName(NameKinds.Player, OneName.AsWritten(p.Role), null))
            .Concat(_teams.Select(t => new CloseName(NameKinds.Team, OneName.AsWritten(t.Name), null)));
        return new(written, start, end, writtenAs, CloseNames.Nearest(written, names, c => c.Name, c => c.Kind == NameKinds.Player),
            OtherKind(written, NameKinds.Player, NameKinds.Team), new());
    }

    // ------------------------------------------------------------------ whose, type, sure

    /// <summary>Sure only when one candidate fits and nothing close exists (the rest of the rule is in its own Sure).</summary>
    private static List<NameCandidate> Sure(List<NameCandidate> candidates, List<CloseName> near) =>
        candidates.Count == 1 && near.Count == 0 ? candidates : candidates.Select(c => c with { Sure = false }).ToList();

    /// <summary>A table with a row for each player (or side): where a value of each may live instead of a variable.</summary>
    private static bool KeyedBy(GameTable table, VariableScopeEnum scope) =>
        (scope, table.KeyColumn?.Kind) is (VariableScopeEnum.Player, ColumnTypeEnum.Player) or (VariableScopeEnum.Team, ColumnTypeEnum.Team);

    /// <summary>
    /// Whose a value written before.X is, from what stands before the dot: me, owner, a player's name, a Player
    /// variable, game.players = each player's; a side's name, game.teams, .team = each side's; this, .top, a Cards
    /// variable's item, a card's .cell...= each card's; row, tables.T, tables.T.at(n) = a column of that table. Told:
    /// what stands there says it (else each player's is the guess).
    /// </summary>
    private (VariableScopeEnum Scope, bool Told, GameTable? Table) WhoseBefore(string piece, int dot)
    {
        var before = PrevToken(piece, dot);
        if (before is { Text: ")" } && OpenOf(piece, before.Start) is { } open && PrevToken(piece, open) is { Kind: 'w' } called)
        {
            // cell(17).X: a value of the cell's table; row.next(2).X, tables.T.at(1).X: of that row
            var on = PrevToken(piece, called.Start) is { Text: "." } calledDot ? PrevToken(piece, calledDot.Start) : null;
            if (Same(called.Text, "cell") && on == null) return (VariableScopeEnum.Card, false, _tables.FirstOrDefault(t => t.KeyColumn?.Kind is ColumnTypeEnum.Cell or ColumnTypeEnum.Cells));
            return called.Text.ToLowerInvariant() switch
            {
                "next" or "previous" or "at" when PrevToken(piece, called.Start) is { Text: "." } calledOn => WhoseBefore(piece, calledOn.Start),
                _ => (VariableScopeEnum.Player, false, null),
            };
        }

        if (before is not { Kind: 'w' or 't' } word) return (VariableScopeEnum.Player, false, null);
        var ahead = PrevToken(piece, word.Start);
        var afterDot = ahead is { Text: "." };
        if (!afterDot)
        {
            if (Same(word.Text, "me") || Same(word.Text, "owner") || PlayerNamed(word.Text) != null) return (VariableScopeEnum.Player, true, null);
            if (Same(word.Text, "this")) return (VariableScopeEnum.Card, true, null);
            if (Same(word.Text, "row")) return (VariableScopeEnum.Game, _table != null, Table(_table ?? "") ?? (_tables.Count == 1 ? _tables[0] : null));
            if (_teams.Any(t => OneName.SameWords(t.Name, word.Text))) return (VariableScopeEnum.Team, true, null);
            return (VariableScopeEnum.Player, false, null);
        }

        var owner = PrevToken(piece, ahead!.Start);
        var ownerIsWord = owner is { Kind: 'w' } && PrevToken(piece, owner.Start) is not { Text: "." };
        if (ownerIsWord && Same(owner!.Text, "tables")) return (VariableScopeEnum.Game, Table(word.Text) != null, Table(word.Text));
        if (ownerIsWord && Same(owner!.Text, "game"))
        {
            if (Same(word.Text, "players")) return (VariableScopeEnum.Player, true, null);
            if (Same(word.Text, "teams")) return (VariableScopeEnum.Team, true, null);
            return Variable(word.Text)?.Type switch
            {
                VariableTypeEnum.Player or VariableTypeEnum.PlayerList => (VariableScopeEnum.Player, true, null),
                VariableTypeEnum.Cards => (VariableScopeEnum.Card, true, null),
                VariableTypeEnum.Cell => (VariableScopeEnum.Card, false, _tables.FirstOrDefault(t => t.KeyColumn?.Kind is ColumnTypeEnum.Cell or ColumnTypeEnum.Cells)),
                _ => (VariableScopeEnum.Player, false, null),
            };
        }

        // a.b.X: what b is
        if (Same(word.Text, "top") || Same(word.Text, "first") || Same(word.Text, "last")) return (VariableScopeEnum.Card, true, null);
        if (Same(word.Text, "team")) return (VariableScopeEnum.Team, true, null);
        if (Same(word.Text, "next") || Same(word.Text, "previous")) return WhoseBefore(piece, ahead.Start);
        if (Columns(word.Text) is [var (_, column)])
            return column.Kind switch
            {
                ColumnTypeEnum.Player or ColumnTypeEnum.Players => (VariableScopeEnum.Player, true, null),
                ColumnTypeEnum.Team => (VariableScopeEnum.Team, true, null),
                _ => (VariableScopeEnum.Player, false, null),
            };
        if (Variable(word.Text) is { Type: VariableTypeEnum.Player or VariableTypeEnum.PlayerList }) return (VariableScopeEnum.Player, true, null);
        return (VariableScopeEnum.Player, false, null);
    }

    /// <summary>Where the "(" that the ")" at <paramref name="close"/> closes stands (null: none).</summary>
    private static int? OpenOf(string text, int close)
    {
        var depth = 0;
        for (var i = close; i >= 0; i--)
        {
            if (text[i] is '"' or '\'')
            {
                i = i > 0 ? Math.Max(0, text.LastIndexOf(text[i], i - 1)) : 0;
                continue;
            }

            if (text[i] == ')') depth++;
            else if (text[i] == '(' && --depth == 0) return i;
        }

        return null;
    }

    /// <summary>Where the value a name after a dot is asked of starts: me.Hand.count's "me" (the name itself when it stands alone).</summary>
    private static int ChainStart(string text, int at)
    {
        var start = at;
        while (PrevToken(text, start) is { Text: "." } dot)
        {
            var before = PrevToken(text, dot.Start);
            if (before is { Text: ")" } && OpenOf(text, before.Start) is { } open)
                before = PrevToken(text, open) is { Kind: 'w' } called ? called : new Tok('o', "(", open, open + 1);
            if (before is not { Kind: 'w' or 't' or 'o' }) break;
            start = before.Start;
            if (before.Kind == 'o') break;
        }

        return start;
    }

    /// <summary>Where the chain of dots that goes on from <paramref name="at"/> ends (me.Hand: after Hand).</summary>
    private static int ChainEnd(string text, int at)
    {
        var end = at;
        while (NextToken(text, end) is { Text: "." } dot && NextToken(text, dot.End) is { Kind: 'w' } name)
        {
            end = name.End;
            if (NextToken(text, end) is { Text: "(" } open)
            {
                var close = Arguments(text, open.End).Sum(v => v.Length + 1) + open.End;
                end = Math.Min(text.Length, close);
            }
        }

        return end;
    }

    /// <summary>
    /// The type a name written from <paramref name="start"/> to <paramref name="end"/> has, from evidence: what the box
    /// takes when it is the whole formula, then its neighbours (+ - * / &lt; &gt; or a number: Number; and, or, not,
    /// yes, no: Yes/No; = "text" or an unknown word: Choice with it as a choice; = me or a player: Player; a list
    /// asked after a dot: the list the box takes). Told: some evidence and all of it agrees; nothing tells: Number.
    /// </summary>
    /// <param name="start">Where the value starts (game.X's "game"), or -1: only what comes after it counts.</param>
    private (List<(VariableTypeEnum Type, string? Choice)> Types, bool Told) Evidence(string piece, int start, int end)
    {
        var found = new List<(VariableTypeEnum Type, string? Choice)>();
        var left = start < 0 ? null : PrevToken(piece, start);
        var right = NextToken(piece, end);

        if (right is { Text: "." } && NextToken(piece, right.End) is { } asked)
        {
            // game.X.count, game.X.name, game.X.cards: what is asked of it says what it holds
            var member = asked.Text;
            found.Add((Same(member, "name") || Same(member, "team") || Variable(member) is { Scope: VariableScopeEnum.Player } ? VariableTypeEnum.Player
                : Same(member, "cards") || Same(member, "top") ? VariableTypeEnum.Cell
                : _takes == "players" ? VariableTypeEnum.PlayerList : VariableTypeEnum.Cards, null));
        }
        else
        {
            if (start >= 0 && BoxTypes.TryGetValue(_takes ?? "", out var box) && piece[..start].Trim().Length == 0 && piece[end..].Trim().Length == 0)
                found.Add((box, null));
            // and, or and not bind looser than every operator: next to one, the name is a yes/no only when its other
            // side does not bind it first ("... and me.Bonus > 2" compares Bonus, a number)
            static bool Binds(Tok? side) => side is { Kind: 'o', Text: not ("(" or ")" or ",") };
            foreach (var (side, other) in new[] { (left, right), (right, left) })
            {
                if (side is { Kind: 'o', Text: "+" or "-" or "*" or "/" or "<" or ">" or "<=" or ">=" }) found.Add((VariableTypeEnum.Number, null));
                if (side is { Kind: 'w', Text: var word } && (Same(word, "and") || Same(word, "or")) && !Binds(other)) found.Add((VariableTypeEnum.Boolean, null));
            }

            if (left is { Kind: 'w', Text: var not } && Same(not, "not") && !Binds(right)) found.Add((VariableTypeEnum.Boolean, null));
            if (left is { Kind: 'o', Text: "=" or "<>" or "==" or "!=" } && PrevToken(piece, left.Start) is { } before) found.AddRange(Compared(piece, before, true));
            if (right is { Kind: 'o', Text: "=" or "<>" or "==" or "!=" } && NextToken(piece, right.End) is { } after) found.AddRange(Compared(piece, after, false));
            if (start >= 0 && left is { Kind: 'o', Text: "(" or "," } && EnclosingCall(piece, start) is { } call)
            {
                if (NumberFunctions.Contains(call.Name)) found.Add((VariableTypeEnum.Number, null));
                if (Same(call.Name, "if") && call.Argument == 0) found.Add((VariableTypeEnum.Boolean, null));
            }
        }

        var told = found.Count > 0 && found.Select(f => f.Type).Distinct().Count() == 1;
        return (found, told);
    }

    /// <summary>What the other side of = or &lt;&gt; says about a name.</summary>
    /// <param name="left">The other side stands before the sign (it ends there), else after it (it starts there).</param>
    private IEnumerable<(VariableTypeEnum, string?)> Compared(string piece, Tok other, bool left)
    {
        // A value reached with a dot (game.Lead, me.Score): its last name
        var last = left
            ? PrevToken(piece, other.Start) is { Text: "." } && other.Kind == 'w' ? other.Text : null
            : NextToken(piece, other.End) is { Text: "." } && PrevToken(piece, ChainEnd(piece, other.End)) is { Kind: 'w' } end ? end.Text : null;
        if (last != null)
        {
            if (Variable(last) is { Type: not VariableTypeEnum.Enum } variable) yield return (variable.Type, null);
            else if (Columns(last) is [var (_, column)] && VariableType(column.Kind) is { } type) yield return (type, null);
            yield break;
        }

        switch (other.Kind)
        {
            case 'n':
                yield return (VariableTypeEnum.Number, null);
                break;
            case 't':
                yield return (VariableTypeEnum.Enum, other.Text);
                break;
            case 'w' when Same(other.Text, "yes") || Same(other.Text, "no") || Same(other.Text, "true") || Same(other.Text, "false"):
                yield return (VariableTypeEnum.Boolean, null);
                break;
            case 'w' when Same(other.Text, "me") || IsPerson(other.Text):
                yield return (VariableTypeEnum.Player, null);
                break;
            case 'w' when !_locals.Contains(other.Text, StringComparer.OrdinalIgnoreCase) && !Expression.IsEngineWord(other.Text):
                yield return (VariableTypeEnum.Enum, other.Text);
                break;
        }
    }

    private static VariableTypeEnum? VariableType(ColumnTypeEnum? column) => column switch
    {
        ColumnTypeEnum.Number => VariableTypeEnum.Number,
        ColumnTypeEnum.YesNo => VariableTypeEnum.Boolean,
        ColumnTypeEnum.Player => VariableTypeEnum.Player,
        ColumnTypeEnum.Players => VariableTypeEnum.PlayerList,
        ColumnTypeEnum.Cell => VariableTypeEnum.Cell,
        _ => null,
    };

    /// <summary>A column's type for a variable type (a choice is kept as text: a choice column needs its variable).</summary>
    private static string ColumnType(VariableTypeEnum type) => type switch
    {
        VariableTypeEnum.Boolean => "yesNo",
        VariableTypeEnum.Enum => "text",
        VariableTypeEnum.Player => "player",
        VariableTypeEnum.PlayerList => "players",
        VariableTypeEnum.Cards => "cells",
        VariableTypeEnum.Cell => "cell",
        _ => "number",
    };

    // ------------------------------------------------------------------ drafts

    /// <summary>
    /// A variable as the Variables page's "Add" makes it: its type and whose from the evidence, the type's own
    /// starting value (as the page gives when a type is chosen), seen by everyone.
    /// </summary>
    private NameCandidate VariableCandidate(string name, List<(VariableTypeEnum Type, string? Choice)> types, bool sure, VariableScopeEnum scope)
    {
        var type = types.Count > 0 ? types[0].Type : VariableTypeEnum.Number;
        var told = true;
        if (type is VariableTypeEnum.Cards or VariableTypeEnum.Cell && scope != VariableScopeEnum.Game)
        {
            (scope, told) = (VariableScopeEnum.Game, false); // one value for the whole game, as the page makes them
        }

        var choices = type == VariableTypeEnum.Enum
            ? types.Select(t => t.Choice?.Trim()).OfType<string>().Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : new List<string>();
        if (type == VariableTypeEnum.Enum && choices.Count == 0) choices.AddRange(new[] { "Choice 1", "Choice 2" });
        var draft = new JsonObject
        {
            ["name"] = name.Trim(),
            ["type"] = (int)type,
            ["scope"] = (int)scope,
            ["initialValue"] = type switch
            {
                VariableTypeEnum.Number => "0",
                VariableTypeEnum.Boolean => "false",
                VariableTypeEnum.Enum => "1",
                VariableTypeEnum.Player => _players.FirstOrDefault()?.Id.ToString(CultureInfo.InvariantCulture) ?? "",
                VariableTypeEnum.PlayerList => string.Join(",", _players.Select(p => p.Id.ToString(CultureInfo.InvariantCulture))),
                _ => "",
            },
            ["options"] = new JsonArray(choices.Select((c, i) => (JsonNode)new JsonObject { ["id"] = i + 1, ["name"] = c }).ToArray()),
            ["visibility"] = new JsonObject { ["audiences"] = new JsonArray(0), ["playerIds"] = new JsonArray(), ["teamIds"] = new JsonArray() },
        };
        return new(NameKinds.Variable, null, Describe(NameKinds.Variable, draft, null), sure && told, draft);
    }

    /// <summary>A column as the Tables page adds it: a name and a type (each row's cell starts empty).</summary>
    private static NameCandidate ColumnCandidate(string table, string name, List<(VariableTypeEnum Type, string? Choice)> types, bool sure)
    {
        var draft = new JsonObject { ["name"] = name.Trim(), ["type"] = ColumnType(types.Count > 0 ? types[0].Type : VariableTypeEnum.Number) };
        return new(NameKinds.Column, table, Describe(NameKinds.Column, draft, table), sure, draft);
    }

    /// <summary>
    /// A function's inputs from what a call writes between its brackets: one per value, typed from it, named after
    /// a lone named value (me.Lead_Suit gives leadSuit), else value1, value2...
    /// </summary>
    private List<(string Name, string Type)> Inputs(string piece, int end)
    {
        var inputs = new List<(string Name, string Type)>();
        if (NextToken(piece, end) is not { Text: "(" } open) return inputs;
        var values = Arguments(piece, open.End);
        for (var i = 0; i < values.Count; i++)
        {
            var value = values[i].Trim();
            if (value.Length == 0) continue;
            var lone = Regex.Match(value, @"^(?:[\p{L}_][\p{L}\p{N}_]*\s*\.\s*)+([\p{L}_][\p{L}\p{N}_]*)$");
            var named = lone.Success ? Regex.Replace(lone.Groups[1].Value.Trim().Replace('_', ' '), @"[^\p{L}\p{N} ]", "") : "";
            named = named.Length == 0 ? "" : string.Concat(named.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select((w, k) => k == 0 ? char.ToLowerInvariant(w[0]) + w[1..] : char.ToUpperInvariant(w[0]) + w[1..]));
            if (named.Length == 0 || char.IsDigit(named[0]) || !Legal(named) || Taken(named).Any(t => t.Kind != NameKinds.Variable) ||
                inputs.Any(x => Same(x.Name, named)))
                named = $"value{i + 1}";
            inputs.Add((named, InputType(value, lone.Success ? lone.Groups[1].Value.Trim() : null)));
        }

        return inputs;
    }

    /// <summary>An input's type (number, yesNo, text, player, cell, card, "choice of X", "list of card") from the value given.</summary>
    private string InputType(string value, string? reference)
    {
        if (reference != null)
        {
            if (Variable(reference) is { } variable)
                return variable.Type switch
                {
                    VariableTypeEnum.Boolean => "yesNo",
                    VariableTypeEnum.Enum => $"choice of {variable.Name.Trim()}",
                    VariableTypeEnum.Player => "player",
                    VariableTypeEnum.PlayerList => "list of player",
                    VariableTypeEnum.Cards => "list of card",
                    VariableTypeEnum.Cell => "cell",
                    _ => "number",
                };
            if (Columns(reference) is [var (_, column)])
                return column.Kind switch
                {
                    ColumnTypeEnum.YesNo => "yesNo",
                    ColumnTypeEnum.Text => "text",
                    ColumnTypeEnum.Player => "player",
                    ColumnTypeEnum.Players => "list of player",
                    ColumnTypeEnum.Team => "team",
                    ColumnTypeEnum.Cell => "cell",
                    ColumnTypeEnum.Cells => "list of cell",
                    ColumnTypeEnum.Choice when column.Of != null => $"choice of {column.Of.Trim()}",
                    _ => "number",
                };
        }

        if (value.StartsWith('"') || value.StartsWith('\'')) return "text";
        if (Same(value, "yes") || Same(value, "no") || Same(value, "true") || Same(value, "false")) return "yesNo";
        if (Same(value, "me") || IsPerson(value)) return "player";
        if (Same(value, "this")) return "card";
        if (Same(value, "here")) return "cell";
        if (Regex.IsMatch(value, @"(<|>|=|\band\b|\bor\b|\bnot\b)", RegexOptions.IgnoreCase)) return "yesNo";
        return "number";
    }

    // ------------------------------------------------------------------ the kinds in words (shared with the checker)

    /// <summary>
    /// A thing of the game file in plain words ("a number each player has", "a number column of Seats", "a choice
    /// of Phase"): the offer's words and the made-for-you warning's. A new kind is one more line here.
    /// </summary>
    public static string Describe(string kind, JsonObject thing, string? of)
    {
        string Text(string key) => thing[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
        int Number(string key) => thing[key] is JsonValue v && v.TryGetValue<int>(out var n) ? n : 0;
        IEnumerable<string> Names(string key) =>
            (thing[key] as JsonArray ?? new JsonArray()).OfType<JsonObject>().Select(o => o["name"]?.ToString().Trim() ?? "").Where(n => n.Length > 0);
        return kind switch
        {
            NameKinds.Variable => VariableWords((VariableTypeEnum)Number("type"), (VariableScopeEnum)Number("scope"), Names("options").ToList()),
            NameKinds.Column => $"{ColumnWords(Text("type"))} column of {of}",
            NameKinds.Choice => $"a choice of {of}",
            NameKinds.Function => Names("inputs").ToList() is { Count: > 0 } inputs ? $"a function of {string.Join(", ", inputs)}" : "a function with no inputs",
            NameKinds.Table => Names("columns").ToList() is { Count: > 0 } columns
                ? $"a table with the column{(columns.Count > 1 ? "s" : "")} {string.Join(", ", columns)}"
                : "a table",
            NameKinds.Button => "a button",
            NameKinds.Timer => "a timer",
            NameKinds.Player => "a player",
            NameKinds.Team => "a side",
            _ => $"a {kind}",
        };
    }

    /// <summary>How a formula writes a thing of each kind: Bonus, bonus(...), Bidding.</summary>
    public static string Written(string kind, string name) => kind switch
    {
        NameKinds.Variable or NameKinds.Column => name,
        NameKinds.Function => $"{name}(...)",
        NameKinds.Button => $"\"{name}\"",
        _ => name,
    };

    private static string VariableWords(VariableTypeEnum type, VariableScopeEnum scope, List<string> choices)
    {
        var what = type switch
        {
            VariableTypeEnum.Boolean => "a yes/no",
            VariableTypeEnum.Enum => "a choice",
            VariableTypeEnum.Player => "a player",
            VariableTypeEnum.PlayerList => "a list of players",
            VariableTypeEnum.Cards => "cards",
            VariableTypeEnum.Cell => "a cell",
            _ => "a number",
        };
        var whose = scope switch
        {
            VariableScopeEnum.Player => "each player has",
            VariableScopeEnum.Team => "each side has",
            VariableScopeEnum.Card => "each card has",
            _ => "for the game",
        };
        return $"{what} {whose}" + (type == VariableTypeEnum.Enum && choices.Count > 0 ? $": {string.Join(", ", choices)}" : "");
    }

    private static string ColumnWords(string type) => type.Trim().ToLowerInvariant() switch
    {
        "yesno" => "a yes/no",
        "text" => "a text",
        "player" => "a player",
        "players" => "a players",
        "team" => "a side",
        "cell" => "a cell",
        "cells" => "a cells",
        "choice" => "a choice",
        _ => "a number",
    };

    // ------------------------------------------------------------------ reading around a name

    /// <summary>A word, number, "text" or sign next to a name (Kind w, n, t, o).</summary>
    private sealed record Tok(char Kind, string Text, int Start, int End);

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static readonly string[] TwoSigns = { "<=", ">=", "<>", "!=", "==", "=>" };

    /// <summary>The token that starts at or after <paramref name="at"/>.</summary>
    private static Tok? NextToken(string text, int at)
    {
        var p = at;
        while (p < text.Length && char.IsWhiteSpace(text[p])) p++;
        if (p >= text.Length) return null;
        var c = text[p];
        if (c is '"' or '\'')
        {
            var e = text.IndexOf(c, p + 1);
            if (e < 0) e = text.Length;
            return new('t', text[(p + 1)..e], p, Math.Min(text.Length, e + 1));
        }

        if (IsWordChar(c))
        {
            var e = p;
            while (e < text.Length && IsWordChar(text[e])) e++;
            return new(text[p..e].All(char.IsDigit) ? 'n' : 'w', text[p..e], p, e);
        }

        if (p + 1 < text.Length && TwoSigns.Contains(text.Substring(p, 2))) return new('o', text.Substring(p, 2), p, p + 2);
        return new('o', c.ToString(), p, p + 1);
    }

    /// <summary>The token that ends at or before <paramref name="at"/>.</summary>
    private static Tok? PrevToken(string text, int at)
    {
        var e = Math.Min(at, text.Length);
        while (e > 0 && char.IsWhiteSpace(text[e - 1])) e--;
        if (e <= 0) return null;
        var c = text[e - 1];
        if (c is '"' or '\'')
        {
            var b = e >= 2 ? text.LastIndexOf(c, e - 2) : -1;
            if (b < 0) b = 0;
            return new('t', text[Math.Min(b + 1, e - 1)..(e - 1)], b, e);
        }

        if (IsWordChar(c))
        {
            var b = e;
            while (b > 0 && IsWordChar(text[b - 1])) b--;
            return new(text[b..e].All(char.IsDigit) ? 'n' : 'w', text[b..e], b, e);
        }

        if (e >= 2 && TwoSigns.Contains(text.Substring(e - 2, 2))) return new('o', text.Substring(e - 2, 2), e - 2, e);
        return new('o', c.ToString(), e - 1, e);
    }

    /// <summary>The function whose brackets a place is inside, and which of its values it is (0 = the first).</summary>
    private static (string Name, int Argument)? EnclosingCall(string text, int at)
    {
        var (depth, argument) = (0, 0);
        for (var i = at - 1; i >= 0; i--)
        {
            var c = text[i];
            if (c is '"' or '\'')
                i = i > 0 ? Math.Max(0, text.LastIndexOf(c, i - 1)) : 0;
            else if (c == ')') depth++;
            else if (c == ',' && depth == 0) argument++;
            else if (c == '(')
            {
                if (depth-- > 0) continue;
                return PrevToken(text, i) is { Kind: 'w' } name ? (name.Text, argument) : null;
            }
        }

        return null;
    }

    /// <summary>The values written between a call's brackets, from just after its "(", split at its own commas.</summary>
    private static List<string> Arguments(string text, int from)
    {
        var values = new List<string>();
        var (depth, start) = (0, from);
        for (var i = from; i < text.Length; i++)
        {
            var c = text[i];
            if (c is '"' or '\'')
            {
                var close = text.IndexOf(c, i + 1);
                i = close < 0 ? text.Length : close;
            }
            else if (c == '(') depth++;
            else if (c == ')' && depth-- == 0)
            {
                values.Add(text[start..i]);
                return values.Where(v => v.Trim().Length > 0).ToList();
            }
            else if (c == ',' && depth == 0)
            {
                values.Add(text[start..i]);
                start = i + 1;
            }
        }

        values.Add(text[start..]); // the ) is not written yet
        return values.Where(v => v.Trim().Length > 0).ToList();
    }
}

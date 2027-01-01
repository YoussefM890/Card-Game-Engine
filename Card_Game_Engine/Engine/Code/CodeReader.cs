using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.CreateGame.Classes;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using GridItem = Card_Game_Engine.Models.CreateGame.Classes.GridItem;

namespace Card_Game_Engine.Engine.Code;

/// <summary>What reading code gave: the game file, and the problems with their lines (none: the code is a game).</summary>
public sealed record CodeReadResult(JsonObject Game, List<CodeProblem> Problems)
{
    public bool Ok => Problems.Count == 0;
}

/// <summary>
/// v0.54 (Create with AI writes code): the code form read back into a game file, never run. The other way of
/// <see cref="CodeWriter"/>, and forgiving where the meaning is not in doubt (a message without its f, True for
/// Yes, a cell by number, -= for adding less). Every problem names its line and says what to write instead; the
/// reader goes on after one, so a model gets them all at once.
/// How: the things are read first (players, sides, cells, variables, tables: what the rest names), then buttons,
/// functions and checks, then the rules. A value the engine reads by its kind (a formula, cells, players, a
/// message) is put where it goes and worked out afterwards by <see cref="GameWalker"/>, the one list of such
/// places, so the reader and the writer never disagree on what a place holds.
/// </summary>
public sealed partial class CodeReader
{
    private readonly PyParser _parser;
    private readonly List<CodeProblem> _problems = new();
    private readonly JsonObject _game = new();

    // the names of the code, each to what it is
    private readonly Dictionary<string, (string What, int Line)> _taken = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _players = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _teams = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _cells = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _buttons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _tables = new(StringComparer.Ordinal);
    private readonly HashSet<string> _cellColumns = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _rules = new(StringComparer.Ordinal);
    private readonly List<string> _ruleNames = new();
    private readonly HashSet<string> _allRules = new(StringComparer.Ordinal);
    private readonly List<(VariableScopeEnum Scope, string Name, string Identifier, int Id, VariableTypeEnum Type)> _variables = new();

    private readonly JsonArray _playerList = new();
    private readonly JsonArray _teamList = new();
    private readonly JsonObject _grid = new();
    private readonly JsonArray _variableList = new();
    private readonly JsonArray _showList = new();
    private readonly JsonArray _tableList = new();
    private readonly JsonArray _functionList = new();
    private readonly JsonArray _buttonList = new();
    private readonly JsonArray _ruleList = new();
    private readonly JsonArray _testList = new();
    private readonly JsonArray _variantList = new();
    private readonly List<string> _modulesSaid = new();
    private bool _modulesGiven;
    private int _width;
    private int _height;
    private bool _boardRead;

    /// <summary>Values worked out after the walk, by where they go (holder and key).</summary>
    private readonly Dictionary<JsonObject, Dictionary<string, Pending>> _pending = new(ReferenceEqualityComparer.Instance);

    private sealed record Pending(PyNode Node, bool AsText)
    {
        /// <summary>A table's cell: players and sides by their names, as the builder writes a row.</summary>
        public bool InRow { get; init; }

        /// <summary>"x -= v" is Add To Variable with -v.</summary>
        public bool Negate { get; init; }
    }

    private FormulaCode _formulas = new();

    private readonly ThingIds _ids = new();

    private static bool HasId(PyCall call) => call.Keywords.Any(k => k.Name == "id");

    /// <summary>
    /// The ids of a kind of thing: one written with id= keeps it; one without takes its place in the list (Player 2 is
    /// -2), unless another thing of its kind has that id, then the next one after them all. So the code the writer
    /// prints reads back with the same ids, and a change that adds a thing never takes the id of one it keeps.
    /// </summary>
    private sealed class ThingIds
    {
        private readonly Dictionary<string, HashSet<int>> _given = new();
        private readonly Dictionary<string, HashSet<int>> _used = new();

        public void Given(List<PyStmt> statements)
        {
            foreach (var statement in statements)
            {
                var (kind, call) = statement switch
                {
                    PyAssign { Target: PyName, Value: PyCall { Name: "Team" or "Player" or "Table" or "PlayerAction" } c } => (c.Name!, c),
                    PyAssign { Target: PyAttr, Value: PyCall c } when IsVariable(statement) => ("variable", c),
                    PyAssign { Value: PyCall c } when IsTimer(statement) => ("timer", c), // v0.60
                    PyExprStmt { Value: PyCall { Name: "on_card" } c } => ("on_card", c),
                    PyDef d when !IsRule(d) => ("function", d.Decorators.OfType<PyCall>().FirstOrDefault(c => c.Name == "function")),
                    _ => ("", null),
                };
                if (call?.Keywords.FirstOrDefault(k => k.Name == "id").Value is { } value && Number(value) is { } id)
                    Set(_given, kind).Add(id);
            }
        }

        private static int? Number(PyNode node) => node switch
        {
            PyConst { Kind: PyConstKind.Num } n when int.TryParse(n.Value, out var i) => i,
            PyUnary { Op: "-", Operand: PyConst { Kind: PyConstKind.Num } m } when int.TryParse(m.Value, out var j) => -j,
            _ => null,
        };

        private static HashSet<int> Set(Dictionary<string, HashSet<int>> sets, string kind) =>
            sets.TryGetValue(kind, out var set) ? set : sets[kind] = new HashSet<int>();

        public int Take(string kind, int place, bool given)
        {
            var used = Set(_used, kind);
            var taken = Set(_given, kind);
            var id = place;
            if (!given && (taken.Contains(id) || used.Contains(id)))
            {
                var all = taken.Concat(used).Select(Math.Abs).DefaultIfEmpty(0).Max() + 1;
                id = place < 0 ? -all : all;
            }

            used.Add(id);
            return id;
        }
    }

    /// <summary>Reads code into a game file. Never throws for the code's sake: what is wrong is in the problems.</summary>
    public static CodeReadResult Read(string code)
    {
        var reader = new CodeReader(code, out var statements, out var problem);
        if (problem != null) return new CodeReadResult(new JsonObject(), new List<CodeProblem> { problem });
        reader.ReadAll(statements!);
        return new CodeReadResult(reader._game, reader._problems);
    }

    private CodeReader(string code, out List<PyStmt>? statements, out CodeProblem? problem)
    {
        problem = null;
        statements = null;
        try
        {
            _parser = new PyParser(code);
            statements = _parser.Module();
        }
        catch (CodeProblemException e)
        {
            _parser ??= new PyParser("");
            problem = new CodeProblem(e.Line, e.Message);
        }
    }

    // ---------------------------------------------------------------- the order of reading

    private void ReadAll(List<PyStmt> statements)
    {
        // things the rest names first: the game and its board, sides, players, cells, variables, tables
        var phases = new Func<PyStmt, bool>[]
        {
            s => IsCall(s, "game") || IsCall(s, "board"),
            s => IsAssignOf(s, "Team"),
            s => IsAssignOf(s, "Player"),
            s => IsAssignOf(s, "Cell"),
            s => IsCall(s, "card_columns") || IsVariable(s) || IsTimer(s) || IsAssignOf(s, "Table") || IsCall(s, "look") || IsCall(s, "extra"),
            s => s is PyDef def && !IsRule(def),
            s => !(s is PyDef def2 && IsRule(def2)),
            s => s is PyDef def3 && IsRule(def3),
        };
        foreach (var def in statements.OfType<PyDef>().Where(IsRule)) _allRules.Add(def.Name);
        _ids.Given(statements);
        var done = new HashSet<PyStmt>(ReferenceEqualityComparer.Instance);
        for (var phase = 0; phase < phases.Length; phase++)
        {
            if (phase == 5) _formulas = Formulas(); // functions and on: the names are all known
            foreach (var statement in statements)
            {
                if (done.Contains(statement) || !phases[phase](statement)) continue;
                done.Add(statement);
                Guard(statement.Line, () => Top(statement));
            }
        }

        if (!_boardRead) Problem(1, "the game has no board: write board(rows=3, columns=5) and a line Name = Cell(row=1, column=1) per cell");
        Assemble();
        Unused();
        Locate(); // by place in the file: the walker's upgrade to the one-list shape copies a rule's items
        _formulas = Formulas();
        new CodeBack(this).Walk();
        Leftovers();
        Goal();
        HiddenNames();
        try
        {
            _game.Deserialize<CreateGame>(CodeWriter.Web);
        }
        catch (JsonException e)
        {
            Problem(0, $"the game does not load: {e.Message}");
        }
    }

    private static bool IsCall(PyStmt statement, string name) => statement is PyExprStmt { Value: PyCall call } && call.Name == name;

    private static bool IsAssignOf(PyStmt statement, string type) =>
        statement is PyAssign { Target: PyName, Value: PyCall call } && call.Name == type;

    internal static bool IsVariable(PyStmt statement) =>
        statement is PyAssign { Target: PyAttr { Value: PyName owner }, Op: "=", Value: PyCall call } &&
        owner.Id is "game" or "player" or "team" or "card" && call.Name != null && CodeWriter.TypeNames.ContainsValue(call.Name);

    internal static bool IsRule(PyDef def) =>
        def.Decorators.Any(d => d is PyName { Id: "when" or "for_each" } || d is PyCall { Name: "when" or "for_each" });

    private void Guard(int line, System.Action read)
    {
        try
        {
            read();
        }
        catch (CodeProblemException e)
        {
            Problem(e.Line > 0 ? e.Line : line, e.Message);
        }
        catch (CodeException e)
        {
            Problem(line, e.Message);
        }
        catch (ExpressionException e)
        {
            Problem(line, e.Message);
        }
    }

    private void Problem(int line, string message)
    {
        if (!_problems.Any(p => p.Line == line && p.Message == message)) _problems.Add(new CodeProblem(line, message));
    }

    private static CodeProblemException Refuse(PyNode node, string message) => new(node.Line, message);

    private static CodeProblemException Refuse(int line, string message) => new(line, message);

    // ---------------------------------------------------------------- the top of the file

    private void Top(PyStmt statement)
    {
        switch (statement)
        {
            case PyExprStmt { Value: PyCall call }:
                TopCall(call);
                return;
            case PyAssign assign:
                TopAssign(assign);
                return;
            case PyDef def when IsRule(def):
                ReadRule(def);
                return;
            case PyDef def:
                ReadFunction(def);
                return;
            case PyRefused refused:
                throw Refuse(refused.Line, RefusedWord(refused.Keyword));
            case PyPass:
                return;
            case PyExprStmt { Value: PyConst { Kind: PyConstKind.Str } }:
                return; // a text alone at the top: a note, like a comment
            case PyIf:
                throw Refuse(statement.Line, "an if goes inside a rule (a def under @when(...)), not at the top of the file");
            case PyFor:
                throw Refuse(statement.Line, "a for goes inside a rule (a def under @when(...)); a rule for each row of a table is @for_each(Seats) above its @when");
            case PyWith:
                throw Refuse(statement.Line, "with at_the_same_time(): goes inside a rule (a def under @when(...)), around steps that play together");
            case PyReturn:
                throw Refuse(statement.Line, "return goes only at the end of a game function (a def with no @when)");
            default:
                throw Refuse(statement.Line, "this line is not part of a game: the top of the file makes things (X = Player(...), Cell(...), Table(...), PlayerAction(...), game.X = Number(0)) and rules (@when above a def)");
        }
    }

    internal static string RefusedWord(string keyword) => keyword switch
    {
        "while" => "while is not part of a game: a rule runs each time its @when happens; to go over a table write for seat in Seats:",
        "import" or "from" => "import is not needed: the engine knows every step and formula word",
        "class" => "class is not part of a game: make things with X = Player(...), Cell(...), Table(...), and rules with @when above a def",
        "try" or "except" or "finally" or "raise" or "assert" => $"{keyword} is not part of a game: a step that cannot happen does nothing, and Simulate checks the game with always(...) lines",
        "global" or "nonlocal" => $"{keyword} is not needed: a game keeps values in variables made at the top (game.X = Number(0)) and sets them with game.X = ...",
        "with" => "the only with of a game is with at_the_same_time(): around steps that play together; otherwise write the steps one per line",
        "break" or "continue" => $"{keyword} is not part of a game: a for goes over every row of a table; for some rows write for x in Seats.where(lambda x: ...)",
        "yield" or "async" or "await" => $"{keyword} is not part of a game",
        "del" => "del is not part of a game: set the variable to another value",
        "match" => "match is not part of a game: write if / elif / else",
        _ => $"{keyword} is not part of a game",
    };

    private void TopCall(PyCall call)
    {
        switch (call.Name)
        {
            case "game":
                GameCall(call);
                return;
            case "look":
                _game["appearance"] = Object(NamesIn(call, "sounds", "music", "animations"), typeof(Appearance.GameAppearance), new JsonObject());
                return;
            case "board":
                BoardCall(call);
                return;
            case "card_columns":
                CardColumns(call);
                return;
            case "always" or "never" or "sometimes" or "at_end" or "measure":
                Check(call);
                return;
            case "on_card":
                OnCard(call);
                return;
            case "pictures":
                _game["pictures"] = Plain(NamesIn(call, "behind", "back", "back_behind"), keyCase: true);
                return;
            case "files": // v0.57
                if (call.Args.Count != 1 || Literal(call.Args[0]) is not JsonObject files)
                    throw Refuse(call, "files takes one dictionary, the game's own files by id: files({\"thunder\": {\"kind\": \"sound\", ...}})");
                _game["files"] = files;
                return;
            case "effects": // v0.59
                // (their words, color and sound may be formulas: Python here, as in a step's)
                static bool MayBeFormula(PyNode setting) => setting is PyConst { Value: "text" or "color" or "sound" };
                var plain = call.Args.Count == 1 && call.Args[0] is PyDict all
                    ? all with { Pairs = all.Pairs.Select(e => (e.Key, e.Value is PyDict one ? one with { Pairs = one.Pairs.Select(s => MayBeFormula(s.Key) ? (s.Key, new PyConst(PyConstKind.Str, "")) : s).ToList() } : e.Value)).ToList() }
                    : null;
                if (plain == null || Literal(plain) is not JsonObject effects)
                    throw Refuse(call, "effects takes one dictionary, the game's own effects by id: effects({\"fireball\": {\"name\": \"Fireball\", \"looks\": \"projectile\", \"color\": \"#ff6a00\"}})");
                _game["effects"] = effects;
                foreach (var (id, looks) in ((PyDict)call.Args[0]).Pairs)
                    if (looks is PyDict own && id is PyConst { Kind: PyConstKind.Str } called && effects[called.Value] is JsonObject made)
                        foreach (var (word, given) in own.Pairs)
                            if (MayBeFormula(word) && word is PyConst setting && given is not PyConst { Kind: PyConstKind.None })
                                Later(made, setting.Value, given, asText: true);
                            else if (MayBeFormula(word)) made.Remove(((PyConst)word).Value);
                return;
            case "marked_safe":
                if (call.Args.Count != 1 || Literal(call.Args[0]) is not JsonArray marks || marks.Any(m => m is not JsonValue v || !v.TryGetValue<string>(out _)))
                    throw Refuse(call, "marked_safe takes one list of the warnings' words: marked_safe([\"...\", \"...\"])");
                _game["safeChecks"] = marks;
                return;
            case "way_to_play":
                WayToPlay(call);
                return;
            case "extra":
                if (call.Args.Count != 2 || call.Args[0] is not PyConst { Kind: PyConstKind.Str } key)
                    throw Refuse(call, "extra takes the part's name and its value: extra(\"part\", {...})");
                _game[key.Value] = Literal(call.Args[1]);
                return;
            case "print":
                throw Refuse(call, "print shows nothing in a game: a rule shows a message with show_message(text=\"...\")");
            default:
                throw Refuse(call, call.Name is { } name && (CodeNames.Action(name) != null || _rules.ContainsKey(name))
                    ? $"{name}(...) is a step: steps go inside a rule (a def under @when(...))"
                    : $"\"{Source(call.Func)}\" makes nothing: the top of the file has game(...), board(...), things made with X = ... and rules");
        }
    }

    private void GameCall(PyCall call)
    {
        if (call.Args.Count > 0)
        {
            if (call.Args[0] is PyConst { Kind: PyConstKind.Str } name) _game["name"] = name.Value;
            else if (call.Args[0] is not PyConst { Kind: PyConstKind.None }) throw Refuse(call.Args[0], "the game's name is a text: game(\"War\")");
        }

        foreach (var (key, value) in call.Keywords)
        {
            switch (key)
            {
                case "name":
                    _game["name"] = Text(value, "the game's name");
                    break;
                case "allow_undo" or "undo":
                    _game["allowUndo"] = Bool(value);
                    break;
                // v0.58: what counts for bots that think ahead (a formula in quotes), and who chooses the seats
                case "bot_goal":
                    // (one line is followed exactly; several, in a list, are weighed by practice; a change's line replaces the game's)
                    _goal.Clear();
                    _game.Remove("botGoal");
                    _goal.AddRange((value is PyList or PyTuple ? Items(value) : new List<PyNode> { value })
                        .Where(line => line is not PyConst { Kind: PyConstKind.Str } text || text.Value.Trim() != ""));
                    if (_goal.Count > 0) _game["botGoal"] = ""; // its place in the file; worked out once the names are known (GoalLine)
                    break;
                case "players_choose_seats":
                    _game["playersChooseSeats"] = Bool(value);
                    break;
                case "variants_label":
                    _game["variantsLabel"] = Text(value, "variants_label");
                    break;
                case "base_name":
                    _game["baseName"] = Text(value, "base_name");
                    break;
                case "modules":
                    _modulesGiven = true;
                    _modulesSaid.Clear();
                    _modulesSaid.AddRange(Items(value).Select(v => Text(v, "a module")));
                    break;
                default:
                    throw Refuse(value, $"game(...) has no {key}=: it takes the name, allow_undo=, bot_goal=, players_choose_seats=, variants_label=, base_name=, modules=");
            }
        }
    }

    private void BoardCall(PyCall call)
    {
        if (_boardRead) throw Refuse(call, "the board is made once: one board(rows=, columns=) line");
        _boardRead = true;
        var board = new JsonObject();
        var any = false;
        foreach (var (key, value) in call.Keywords)
        {
            switch (key)
            {
                case "rows" or "height":
                    _height = Int(value, "rows");
                    break;
                case "columns" or "width":
                    _width = Int(value, "columns");
                    break;
                default:
                    any = true;
                    Keyword(board, typeof(Appearance.BoardSettings), key, value, "board(...)");
                    break;
            }
        }

        if (call.Args.Count == 2)
        {
            _height = Int(call.Args[0], "rows");
            _width = Int(call.Args[1], "columns");
        }

        if (_width <= 0 || _height <= 0) throw Refuse(call, "the board needs its size: board(rows=3, columns=5)");
        if (Math.Max(_width, _height) > MostSquares)
        {
            (_width, _height) = (Math.Min(_width, MostSquares), Math.Min(_height, MostSquares));
            throw Refuse(call, $"a board has at most {MostSquares} rows and {MostSquares} columns");
        }

        if (any) _game["board"] = board;
    }

    private void TopAssign(PyAssign assign)
    {
        if (assign.Op != "=") throw Refuse(assign.Line, "the top of the file makes things with =; changing a value is a step inside a rule");
        switch (assign.Target)
        {
            case PyName { Id: "deck" }:
                Deck(assign.Value);
                return;
            case PyName { Id: "hand_moves" }:
                HandMoves(assign.Value);
                return;
            case PyAttr { Value: PyName owner } attr when IsTimer(assign): // v0.60
                ReadTimer(owner.Id, attr.Name, (PyCall)assign.Value, assign.Line);
                return;
            case PyAttr { Value: PyName owner } attr when owner.Id is "game" or "player" or "team" or "card":
                Variable(owner.Id, attr.Name, assign.Value, assign.Line);
                return;
            case PyName name when assign.Value is PyCall call:
                switch (call.Name)
                {
                    case "Player":
                        Claim(name.Id, "player", assign.Line);
                        ReadPlayer(name.Id, call);
                        return;
                    case "Team":
                        Claim(name.Id, "side", assign.Line);
                        ReadTeam(name.Id, call);
                        return;
                    case "Cell":
                        Claim(name.Id, "cell", assign.Line);
                        ReadCell(name.Id, call);
                        return;
                    case "Table":
                        Claim(name.Id, "table", assign.Line);
                        ReadTable(name.Id, call);
                        return;
                    case "PlayerAction":
                        Claim(name.Id, "player action", assign.Line);
                        ReadButton(name.Id, call);
                        return;
                }

                break;
        }

        throw Refuse(assign.Line, assign.Target is PyName plain
            ? $"\"{plain.Id} = ...\" makes nothing the game knows: things are X = Player(...), Team(...), Cell(...), Table(...), PlayerAction(...); a value the game keeps is a variable on its owner: game.{plain.Id} = Number(0)"
            : "this line makes nothing the game knows: a variable is made on its owner (game.X = Number(0), player.X = ..., team.X = ..., card.X = ...)");
    }

    private void Claim(string name, string what, int line)
    {
        if (_taken.TryGetValue(name, out var first))
            throw first.Line > line // told where the second one is in the file
                ? Refuse(first.Line, $"the name {name} is already the {what} made on line {line}: give this {first.What} another name")
                : Refuse(line, $"the name {name} is already the {first.What} made on line {first.Line}: give this {what} another name");
        if (GameNames.Reserved(name))
            throw Refuse(line, $"{name} is a word of the code form: give the {what} another name ({name}_1)");
        _taken[name] = (what, line);
    }

    // ---------------------------------------------------------------- players, sides, cells

    private void ReadTeam(string identifier, PyCall call)
    {
        var team = new JsonObject();
        var id = _teamList.Count + 1;
        var name = identifier.Replace('_', ' ');
        foreach (var (key, value) in call.Keywords)
        {
            if (key == "id") id = Int(value, "id");
            else if (key == "name") name = Text(value, "a side's name");
            else Keyword(team, typeof(Team), key, value, "Team(...)");
        }

        if (call.Args.Count > 0) name = Text(call.Args[0], "a side's name");
        team["id"] = id = _ids.Take("Team", id, HasId(call));
        team["name"] = name;
        _teamList.Add(Ordered(team, "id", "name"));
        _teams[identifier] = id;
    }

    private void ReadPlayer(string identifier, PyCall call)
    {
        var player = new JsonObject();
        var id = -(_playerList.Count + 1);
        var role = identifier.Replace('_', ' ');
        string? description = null;
        var sits = (int)PerspectiveEnum.Bottom;
        int? team = null;
        var noSide = false;
        if (call.Args.Count > 0) description = Text(call.Args[0], "a player's description");
        if (call.Args.Count > 1) throw Refuse(call.Args[1], "Player(...) takes its description, then settings by name: Player(\"Bottom player\", sits=top)");
        foreach (var (key, value) in call.Keywords)
        {
            switch (key)
            {
                case "id":
                    id = Int(value, "id");
                    break;
                case "name" or "role":
                    role = Text(value, "a player's name");
                    break;
                case "description":
                    description = Text(value, "a player's description");
                    break;
                case "sits" or "perspective":
                    sits = Enum(value, typeof(PerspectiveEnum), "sits");
                    break;
                case "team" when value is PyConst { Kind: PyConstKind.None }:
                    noSide = true;
                    break;
                case "team":
                    team = value is PyName side && _teams.TryGetValue(side.Id, out var found) ? found
                        : value is PyConst { Kind: PyConstKind.Num } ? Int(value, "team")
                        : throw Refuse(value, $"team= names a side made above: {string.Join(", ", _teams.Keys.DefaultIfEmpty("NS = Team()"))}");
                    break;
                default:
                    Keyword(player, typeof(Player), key, value, "Player(...)");
                    break;
            }
        }

        player["id"] = id = _ids.Take("Player", id, HasId(call));
        player["role"] = role;
        if (description != null) player["description"] = description;
        player["perspective"] = sits;
        if (!noSide) player["teamId"] = team ?? id; // a player with no side is their own (the builder writes their id)
        _playerList.Add(Ordered(player, "id", "role", "description", "perspective", "teamId"));
        _players[identifier] = id;
    }

    private void ReadCell(string identifier, PyCall call)
    {
        if (!_boardRead) throw Refuse(call, "board(rows=, columns=) goes before the cells");
        int? row = null, column = null;
        int wide = 1, tall = 1;
        var entry = new JsonObject();
        foreach (var (key, value) in call.Keywords)
        {
            switch (key)
            {
                case "row":
                    row = Int(value, "row");
                    break;
                case "column":
                    column = Int(value, "column");
                    break;
                case "wide":
                    wide = Int(value, "wide");
                    break;
                case "tall":
                    tall = Int(value, "tall");
                    break;
                case "sees":
                    Sees(entry, value);
                    break;
                case "label":
                    entry["label"] = Text(value, "a cell's label");
                    break;
                default:
                    Keyword(entry, typeof(GridItem), key, value, "Cell(...)");
                    break;
            }
        }

        if (call.Args.Count >= 2)
        {
            row = Int(call.Args[0], "row");
            column = Int(call.Args[1], "column");
        }

        if (row == null || column == null) throw Refuse(call, "a cell says where it is: Cell(row=1, column=2), counted from 1");
        // a row below the board is kept (the checker says so); a column off it would be a square of the next row
        if (row < 1 || column < 1 || column > _width)
            throw Refuse(call, $"row {row}, column {column} is off the board ({_height} rows, {_width} columns): rows and columns count from 1");
        if (wide < 1 || tall < 1 || column + wide - 1 > _width)
            throw Refuse(call, $"this cell reaches off the board ({_height} rows, {_width} columns): make wide= or tall= smaller");
        if (row > MostSquares || tall > MostSquares) throw Refuse(call, $"a board has at most {MostSquares} rows");
        var number = (row.Value - 1) * _width + column.Value - 1;
        foreach (var (other, at) in _cells)
            if (at == number)
                throw Refuse(call, $"the cell {other} is already at row {row}, column {column}: one cell per square (wide= and tall= make a cell bigger)");
        if (wide > 1 || tall > 1) entry["mergeTo"] = (row.Value + tall - 2) * _width + column.Value + wide - 2;
        _cells[identifier] = number;
        if (entry.Count == 0) return;
        entry["id"] = number;
        _grid[number.ToString(CultureInfo.InvariantCulture)] = Ordered(entry, "id", "visibility", "visibleTo", "visibleToTeams", "label");
    }

    private void Sees(JsonObject entry, PyNode value)
    {
        switch (value)
        {
            case PyName { Id: "everyone" or "visible" }:
                entry["visibility"] = (int)GridItemVisibility.Visible;
                return;
            case PyName { Id: "nobody" or "hidden" }:
                entry["visibility"] = (int)GridItemVisibility.Hidden;
                return;
            case PyConst { Kind: PyConstKind.Num }:
                entry["visibility"] = Int(value, "sees");
                return;
            case PyList or PyTuple:
                var players = new JsonArray();
                var teams = new JsonArray();
                foreach (var item in Items(value))
                {
                    if (item is PyName p && _players.TryGetValue(p.Id, out var player)) players.Add(player);
                    else if (item is PyName t && _teams.TryGetValue(t.Id, out var team)) teams.Add(team);
                    else if (item is PyConst { Kind: PyConstKind.Num } or PyUnary { Operand: PyConst }) players.Add(Int(item, "a player's id"));
                    else throw Refuse(item, $"sees=[...] lists players and sides made above ({string.Join(", ", _players.Keys.Concat(_teams.Keys))})");
                }

                entry["visibility"] = (int)GridItemVisibility.Specific;
                entry["visibleTo"] = players;
                entry["visibleToTeams"] = teams;
                return;
            case PyName single when _players.ContainsKey(single.Id) || _teams.ContainsKey(single.Id):
                Sees(entry, new PyList(new List<PyNode> { single }) { Line = single.Line });
                return;
            default:
                throw Refuse(value, "sees= is everyone, nobody, or a list of players and sides: sees=[South, North]");
        }
    }

    // ---------------------------------------------------------------- cards

    private void CardColumns(PyCall call)
    {
        var columns = new JsonObject();
        foreach (var (key, value) in call.Keywords)
        {
            var name = CodeNames.Camel(key.TrimEnd('_'));
            if (value is not PyCall { Name: "Column" } column)
            {
                columns[name] = Literal(value);
                continue;
            }

            var made = new JsonObject();
            if (column.Args.Count > 0) made["name"] = Text(column.Args[0], "a column's name");
            foreach (var (property, inner) in column.Keywords)
            {
                switch (property)
                {
                    case "options":
                        made["options"] = Options(inner, name);
                        break;
                    case "start":
                        Later(made, "initialValue", inner, asText: true);
                        break;
                    case "exceptions":
                        made["exceptions"] = Exceptions(inner);
                        break;
                    default:
                        made[CodeNames.Camel(property.TrimEnd('_'))] = Literal(inner);
                        break;
                }
            }

            columns[name] = made;
        }

        _game["cardColumns"] = columns;
    }

    /// <summary>A rank of the usual deck: 2 to 10, or Ace, Jack, Queen, King (as a word, in quotes or as a number 1 to 13).</summary>
    private static int DeckRank(PyNode node)
    {
        var text = node switch { PyConst c => c.Value, PyName n => n.Id, _ => "" };
        if (int.TryParse(text, out var number) && number is >= 1 and <= 13) return number;
        var word = Array.FindIndex(CodeWriter.RankWords, w => w.Length > 0 && (string.Equals(w, text, StringComparison.OrdinalIgnoreCase) ||
                                                                              string.Equals(w[..1], text, StringComparison.OrdinalIgnoreCase)));
        return word > 0 ? word : throw Refuse(node, $"{text} is not a rank of the usual deck: 2 to 10, Ace, Jack, Queen, King");
    }

    /// <summary>A suit of the usual deck: Hearts, Diamonds, Clubs, Spades (or 1 to 4).</summary>
    private static int DeckSuit(PyNode node)
    {
        var text = node switch { PyConst c => c.Value, PyName n => n.Id, _ => "" };
        if (int.TryParse(text, out var number) && number is >= 1 and <= 4) return number;
        var word = Array.FindIndex(CodeWriter.SuitWords, w => w.Length > 0 && (string.Equals(w, text, StringComparison.OrdinalIgnoreCase) ||
                                                                              string.Equals(w.TrimEnd('s'), text, StringComparison.OrdinalIgnoreCase)));
        return word > 0 ? word : throw Refuse(node, $"{text} is not a suit of the usual deck: Hearts, Diamonds, Clubs, Spades");
    }

    /// <summary>
    /// More than any game holds (Rummy 51: 108 cards, 8 x 8 squares). A limit is needed because one number in the code
    /// (copies=2000000000) would otherwise fill the server's memory.
    /// </summary>
    private const int MostCards = 2000;

    internal const int MostSquares = 50;

    private static int HowMany(PyNode node, string what, int most = MostCards) =>
        Int(node, what) is var number && number > most ? throw Refuse(node, $"{what} is too many: a deck has at most {MostCards} cards") : number;

    private void Deck(PyNode value)
    {
        if (value is not PyCall { Name: "standard_52" or "Deck" } call)
            throw Refuse(value, "the deck is deck = standard_52(starts_at=Deck_cell) or deck = Deck([Card(\"Ace\", \"Spades\"), ...], starts_at=...)");
        PyNode? start = call.Keywords.FirstOrDefault(k => k.Name == "starts_at").Value;
        if (start != null) _game["startingPosition"] = CellNumber(start);

        if (call.Name == "standard_52")
        {
            int copies = 1, jokers = 0;
            List<int>? ranks = null, suits = null;
            var named = false;
            foreach (var (key, v) in call.Keywords)
            {
                if (key == "copies") copies = HowMany(v, "copies", MostCards / 52);
                else if (key == "jokers") jokers = HowMany(v, "jokers");
                else if (key == "ranks") ranks = Items(v).Select(DeckRank).ToList();
                else if (key == "without") ranks = Enumerable.Range(1, 13).Except(Items(v).Select(DeckRank)).ToList();
                else if (key == "suits") suits = Items(v).Select(DeckSuit).ToList();
                else if (key == "faces")
                    named = v is PyConst { Kind: PyConstKind.Str, Value: "rank-suit" }
                        ? true
                        : throw Refuse(v, "faces=\"rank-suit\": each card shows the game's picture named after it (ace-hearts)");
                else if (key != "starts_at")
                    throw Refuse(v, "standard_52 takes without=[8, 9, 10] (or ranks=[...]), suits=[Hearts, ...], copies=, jokers= and starts_at=");
            }

            if (call.Keywords.Count(k => k.Name is "ranks" or "without") > 1)
                throw Refuse(call, "standard_52 takes ranks=[...] or without=[...], not both");
            var made = CodeWriter.Standard(copies, jokers, ranks, suits);
            if (made.Count == 0) throw Refuse(call, "this leaves no card in the deck");
            if (named)
            {
                var cardColumns = new Variables.CardColumns(_game["cardColumns"]?.Deserialize<CardColumnSettings>(CodeWriter.Web));
                foreach (var card in made.Where(c => c.Value != 14)) card.Face = CodeWriter.NamedFace(card, cardColumns);
            }

            // as the builder writes cards: no empty fields
            _game["startingDeck"] = new JsonArray(made.Select(c =>
            {
                var card = new JsonObject { ["value"] = c.Value, ["suit"] = c.Suit };
                if (c.Face != null) card["face"] = c.Face;
                return (JsonNode)card;
            }).ToArray());
            return;
        }

        var columns = new Variables.CardColumns(_game["cardColumns"]?.Deserialize<CardColumnSettings>(CodeWriter.Web));
        var deck = new JsonArray();
        var cards = call.Args.Count > 0 ? Items(call.Args[0]) : new List<PyNode>();
        foreach (var item in cards)
        {
            if (item is not PyCall { Name: "Card" } card) throw Refuse(item, "a deck lists cards: Card(\"Ace\", \"Spades\")");
            var made = new JsonObject();
            int Choice(PyNode node, VariableDefinition? column, string what)
            {
                if (node is PyConst { Kind: PyConstKind.Num }) return Int(node, what);
                var name = Text(node, what);
                return column?.Options.FirstOrDefault(o => string.Equals(o.Name.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase))?.Id
                       ?? throw Refuse(node, $"\"{name}\" is not a {what} of the cards ({string.Join(", ", column?.Options.Select(o => o.Name) ?? Array.Empty<string>())})");
            }

            if (card.Args.Count < 2) throw Refuse(card, "a card is Card(rank, suit): Card(\"Ace\", \"Spades\")");
            made["value"] = Choice(card.Args[0], columns.Rank, "rank");
            made["suit"] = Choice(card.Args[1], columns.Suit, "suit");
            var copies = 1;
            foreach (var (key, v) in card.Keywords)
            {
                if (key == "copies")
                {
                    copies = HowMany(v, "copies");
                    continue;
                }

                if (key == "values" && v is PyDict values)
                {
                    var map = new JsonObject();
                    foreach (var (k, x) in values.Pairs)
                    {
                        var name = Text(k, "a card variable's name");
                        var variable = _variables.FirstOrDefault(n => n.Scope == VariableScopeEnum.Card && (n.Name == name || n.Identifier == name));
                        map[variable.Name != null ? variable.Id.ToString(CultureInfo.InvariantCulture) : name] = Literal(x);
                    }

                    made["values"] = map;
                    continue;
                }

                made[CodeNames.Camel(key.TrimEnd('_'))] = Literal(key == "behind" ? NameOrNone(v) : v);
            }

            if (deck.Count + copies > MostCards) throw Refuse(card, $"a deck has at most {MostCards} cards");
            for (var i = 0; i < copies; i++) deck.Add(made.DeepClone());
        }

        _game["startingDeck"] = deck;
    }

    // ---------------------------------------------------------------- hand moves

    private void HandMoves(PyNode value)
    {
        var permissions = new JsonObject();
        var entries = new JsonArray();
        IEnumerable<PyNode> lines;
        switch (value)
        {
            case PyName { Id: "nobody" }:
                permissions["denyByDefault"] = true;
                lines = Array.Empty<PyNode>();
                break;
            case PyName { Id: "everyone" }:
                permissions["denyByDefault"] = false;
                lines = Array.Empty<PyNode>();
                break;
            case PyList list:
                permissions["denyByDefault"] = true;
                lines = list.Items;
                break;
            case PyCall { Name: "Moves" } moves:
                permissions["denyByDefault"] = moves.Keywords.FirstOrDefault(k => k.Name == "deny_by_default").Value is not { } deny || Bool(deny);
                lines = moves.Args.Count > 0 ? Items(moves.Args[0]) : new List<PyNode>();
                break;
            default:
                throw Refuse(value, "hand_moves is nobody, everyone, or a list of Move(allow, ...) lines");
        }

        foreach (var line in lines)
        {
            if (line is not PyCall { Name: "Move" } move) throw Refuse(line, "hand_moves lists Move(allow, ...) lines");
            var entry = new JsonObject();
            if (move.Args.Count > 0) entry["effect"] = Enum(move.Args[0], typeof(Permissions.PermissionEffectEnum), "a move's effect");
            foreach (var (key, v) in move.Keywords)
                Keyword(entry, typeof(Permissions.MovePermission), key, v, "Move(...)");
            entries.Add(entry);
        }

        permissions["entries"] = entries;
        _game["permissions"] = permissions;
    }

    // ---------------------------------------------------------------- variables

    private void Variable(string owner, string identifier, PyNode value, int line)
    {
        if (value is not PyCall call || call.Name == null || !CodeWriter.TypeNames.ContainsValue(call.Name))
            throw Refuse(value, $"{owner}.{identifier} is made with its kind: Number(0), YesNo(No), Choice(\"a\", \"b\"), Player(...), PlayerList(...), Cards(...), Cell(...), or Timer(30)");
        var scope = (VariableScopeEnum)System.Enum.Parse(typeof(VariableScopeEnum), owner, ignoreCase: true);
        var type = CodeWriter.TypeNames.First(t => t.Value == call.Name).Key;
        var variable = new JsonObject();
        var name = identifier;
        var id = _variableList.Count + 1;
        PyNode? start = null;
        foreach (var (key, v) in call.Keywords)
        {
            switch (key)
            {
                case "name":
                    name = Text(v, "a variable's name");
                    break;
                case "id":
                    id = Int(v, "id");
                    break;
                case "start" or "initial_value":
                    start = v;
                    break;
                case "seen_by":
                    variable["visibility"] = SeenBy(v);
                    break;
                case "exceptions":
                    variable["exceptions"] = Exceptions(v);
                    break;
                default:
                    Keyword(variable, typeof(VariableDefinition), key, v, $"{call.Name}(...)");
                    break;
            }
        }

        if (type == VariableTypeEnum.Enum)
        {
            var options = Options(new PyList(call.Args) { Line = call.Line });
            variable["options"] = options;
            // (v0.61: a formula, worked out when the game starts)
            if (start is not (null or PyConst or PyName or PyFString)) Later(variable, "initialValue", start, asText: true);
            else if (start != null)
            {
                // kept as the builder keeps it: the choice's number
                var choice = Text(start, "start=");
                var option = options.OfType<JsonObject>().FirstOrDefault(o => string.Equals(CodeWriter.Text(o["name"])?.Trim(), choice.Trim(), StringComparison.OrdinalIgnoreCase));
                variable["initialValue"] = option != null ? option["id"]!.ToJsonString() : choice;
            }
        }
        else
        {
            if (call.Args.Count > 1) throw Refuse(call.Args[1], $"{call.Name}(...) takes one starting value");
            start ??= call.Args.FirstOrDefault();
            if (start != null)
            {
                if (type is VariableTypeEnum.Player or VariableTypeEnum.PlayerList && start is (PyName or PyConst or PyList or PyTuple)) variable["initialValue"] = PlayersNow(start);
                else Later(variable, "initialValue", start, asText: true);
            }
        }

        if (_variables.Any(v => v.Scope == scope && (v.Name == name || v.Identifier == identifier)) || _timers.Any(t => t.Identifier == identifier))
            throw Refuse(line, $"{owner}.{identifier} is made twice");
        variable["id"] = id = _ids.Take("variable", id, HasId(call));
        variable["name"] = name;
        variable["type"] = (int)type;
        variable["scope"] = (int)scope;
        _variableList.Add(Ordered(variable, "id", "name", "type", "scope", "initialValue", "options"));
        _variables.Add((scope, name, identifier, id, type));
    }

    /// <param name="cardColumn">rank, suit or color when these are the choices of that card column: their ids say the picture</param>
    private JsonArray Options(PyNode list, string? cardColumn = null)
    {
        var options = new JsonArray();
        var given = new HashSet<JsonObject>(); // choices that say their id themselves
        foreach (var (item, i) in Items(list).Select((x, i) => (x, i)))
        {
            var option = new JsonObject { ["id"] = i + 1 };
            if (item is PyCall { Name: "Option" } call)
            {
                if (call.Args.Count > 0) option["name"] = Text(call.Args[0], "a choice's name");
                foreach (var (key, v) in call.Keywords)
                {
                    if (key == "id") (option["id"], _) = (Int(v, "id"), given.Add(option));
                    else if (key == "formula") Later(option, "formula", v, asText: true);
                    else option[CodeNames.Camel(key.TrimEnd('_'))] = Literal(v);
                }
            }
            else
            {
                option["name"] = Text(item, "a choice (in quotes)");
            }

            if (cardColumn != null && !given.Contains(option))
                option["id"] = CardBuiltIns.ChoiceId(cardColumn, CodeWriter.Text(option["name"]) ?? "", i);
            options.Add(option);
        }

        // Two choices with one id would be one choice: the one that did not say its id takes the next free one
        if (cardColumn != null)
        {
            var taken = given.Select(o => (int)o["id"]!).ToHashSet();
            foreach (var option in options.OfType<JsonObject>().Where(o => !given.Contains(o)))
            {
                var id = (int)option["id"]!;
                while (!taken.Add(id)) id = Math.Max(id + 1, 101);
                option["id"] = id;
            }
        }

        return options;
    }

    private JsonArray Exceptions(PyNode value)
    {
        if (value is not PyDict dict) throw Refuse(value, "exceptions= is {when: value, ...}: exceptions={this.Rank == Ace: 14}");
        var list = new JsonArray();
        foreach (var (when, then) in dict.Pairs)
        {
            var exception = new JsonObject();
            Later(exception, "when", when, asText: true);
            Later(exception, "value", then, asText: true);

            list.Add(exception);
        }

        return list;
    }

    private JsonObject SeenBy(PyNode value)
    {
        if (value is PyCall { Name: "Visibility" } call) return Object(call, typeof(Visibility), new JsonObject());
        var audiences = new JsonArray();
        var players = new JsonArray();
        var teams = new JsonArray();
        var items = value is PyList or PyTuple ? Items(value) : new List<PyNode> { value };
        foreach (var item in items)
        {
            if (item is not PyName name) throw Refuse(item, "seen_by= is everyone, nobody, owner, owners_team, or a list of players and sides");
            if (name.Id == "nobody" && items.Count == 1) return new JsonObject { ["audiences"] = new JsonArray(), ["playerIds"] = new JsonArray(), ["teamIds"] = new JsonArray() };
            if (name.Id == "everyone") audiences.Add((int)AudienceEnum.All);
            else if (_players.TryGetValue(name.Id, out var player)) players.Add(player);
            else if (_teams.TryGetValue(name.Id, out var team)) teams.Add(team);
            else if (CodeNames.Member(typeof(AudienceEnum), name.Id) is { } audience) audiences.Add(Convert.ToInt32(audience, CultureInfo.InvariantCulture));
            else throw Refuse(item, $"{name.Id} is not someone who sees a variable: everyone, nobody, owner, owners_team, or a player or side made above");
        }

        if (players.Count > 0) audiences.Add((int)AudienceEnum.SpecificPlayers);
        if (teams.Count > 0) audiences.Add((int)AudienceEnum.SpecificTeams);
        return new JsonObject { ["audiences"] = audiences, ["playerIds"] = players, ["teamIds"] = teams };
    }

    // ---------------------------------------------------------------- tables

    private void ReadTable(string identifier, PyCall call)
    {
        var table = new JsonObject();
        var name = identifier;
        var id = _tableList.Count + 1;
        var columns = new JsonArray();
        PyNode? rows = null;
        foreach (var (key, v) in call.Keywords)
        {
            switch (key)
            {
                case "name":
                    name = Text(v, "a table's name");
                    break;
                case "id":
                    id = Int(v, "id");
                    break;
                case "key":
                    table["key"] = Literal(v);
                    break;
                case "columns":
                    if (v is not PyDict dict) throw Refuse(v, "columns= is {\"Player\": \"player\", \"Hand\": \"cell\", ...}");
                    foreach (var (k, kind) in dict.Pairs)
                    {
                        var column = new JsonObject { ["name"] = Text(k, "a column's name") };
                        if (kind is PyCall { Name: "Column" } made)
                        {
                            column["type"] = made.Args.Count > 0 ? Text(made.Args[0], "a column's type") : "number";
                            foreach (var (property, x) in made.Keywords)
                            {
                                if (property == "formula") Later(column, "formula", x, asText: true);
                                else column[CodeNames.Camel(property.TrimEnd('_'))] = Literal(x);
                            }
                        }
                        else
                        {
                            column["type"] = Text(kind, "a column's type (\"number\", \"player\", \"cell\", ...)");
                        }

                        if (column["type"]?.GetValue<string>() is "cell" or "cells") _cellColumns.Add(column["name"]!.GetValue<string>());
                        columns.Add(column);
                    }

                    break;
                case "rows":
                    rows = v;
                    break;
                default:
                    Keyword(table, typeof(Engine.Tables.GameTable), key, v, "Table(...)");
                    break;
            }
        }

        table["id"] = id = _ids.Take("Table", id, HasId(call));
        table["name"] = name;
        table["columns"] = columns;
        var rowList = new JsonArray();
        foreach (var (item, r) in (rows == null ? new List<PyNode>() : Items(rows)).Select((x, r) => (x, r)))
        {
            if (item is not PyDict dict) throw Refuse(item, "a table's rows are {\"Column\": value, ...}");
            var row = new JsonObject();
            var hasId = dict.Pairs.Any(p => p.Key is PyConst { Value: "id" });
            if (!hasId) row["id"] = r + 1;
            foreach (var (k, x) in dict.Pairs)
            {
                var column = Text(k, "a column's name");
                if (column == "id") row["id"] = Literal(x);
                else
                {
                    Later(row, column, x, asText: false);
                    _pending[row][column] = _pending[row][column] with { InRow = true };
                }
            }

            rowList.Add(row);
        }

        table["rows"] = rowList;
        _tableList.Add(Ordered(table, "id", "name", "key", "columns", "rows"));
        _tables[identifier] = name;
    }

    // ---------------------------------------------------------------- functions

    private void ReadFunction(PyDef def)
    {
        Claim(def.Name, "function", def.Line);
        var function = new JsonObject();
        foreach (var decorator in def.Decorators)
        {
            if (decorator is PyCall { Name: "function" } call)
                foreach (var (key, v) in call.Keywords)
                    Keyword(function, typeof(GameFunction), key, v, "@function(...)");
            else
                throw Refuse(decorator, "a def without @when is a game function; it takes only @function(...) above it");
        }

        function["id"] = function["id"] is { } given
            ? _ids.Take("function", CodeWriter.Int(given) ?? 0, true)
            : _ids.Take("function", _functionList.Count + 1, false);
        function["name"] = def.Name;
        var inputs = new JsonArray();
        foreach (var (name, type) in def.Params)
        {
            var kind = type switch
            {
                null => "number",
                PyName word => char.ToLowerInvariant(word.Id[0]) + word.Id[1..],
                PyConst { Kind: PyConstKind.Str } text => text.Value,
                _ => throw Refuse(type, "an input's type is a word (card: Card) or a text (cards: \"list of card\")"),
            };
            inputs.Add(new JsonObject { ["name"] = name, ["type"] = kind });
        }

        var body = def.Body.ToList();
        if (body.FirstOrDefault() is PyExprStmt { Value: PyConst { Kind: PyConstKind.Str } description })
        {
            function["description"] = description.Value;
            body.RemoveAt(0);
        }

        function["inputs"] = inputs;
        var with = new JsonArray();
        PyNode? result = null;
        foreach (var statement in body)
        {
            switch (statement)
            {
                case PyAssign { Op: "=", Target: PyName local } assign when result == null:
                    var line = new JsonObject { ["name"] = local.Id };
                    Later(line, "formula", assign.Value, asText: true);
                    with.Add(line);
                    break;
                case PyReturn { Value: { } value } when result == null:
                    result = value;
                    break;
                case PyPass:
                    break;
                default:
                    throw Refuse(statement.Line, result != null
                        ? $"the return is the last line of {def.Name}: a game function gives one value"
                        : $"a game function has local lines (x = ...) and one return: it asks the game a question and never changes it; a rule (with @when above it) changes the game");
            }
        }

        if (result == null) throw Refuse(def.Line, $"{def.Name} needs a return: a game function gives one value (return ...); a rule has @when(...) above its def");
        if (with.Count > 0) function["with"] = with;
        Later(function, "formula", result, asText: true);
        _functionList.Add(Ordered(function, "id", "name", "description", "inputs", "with", "formula"));
    }

    // ---------------------------------------------------------------- buttons

    /// <summary>v0.62: keys="Space", keys=["Space", "Enter"], or each key with the cells it taps: keys={"Up": Up_arrow, "Left": Left_arrow}.</summary>
    private JsonArray Keys(PyNode node)
    {
        var keys = new JsonArray();
        void Add(PyNode key, PyNode? taps)
        {
            if (key is not (PyConst { Kind: PyConstKind.Str } or PyFString)) throw Refuse(key, "a key is its name in quotes: \"Space\", \"Enter\", \"Up\", \"A\", \"1\"");
            var made = new JsonObject();
            Later(made, "key", key, asText: true);
            if (taps != null && taps is not PyConst { Kind: PyConstKind.None }) Later(made, "taps", taps, asText: false);
            keys.Add(made);
        }

        if (node is PyDict dict)
            foreach (var (key, taps) in dict.Pairs) Add(key, taps);
        else
            foreach (var key in node is PyList or PyTuple ? Items(node) : new List<PyNode> { node }) Add(key, null);
        return keys;
    }

    private void ReadButton(string identifier, PyCall call)
    {
        var button = new JsonObject();
        var id = -(_buttonList.Count + 1);
        if (call.Args.Count > 0) Later(button, "description", call.Args[0], asText: true);
        if (call.Args.Count > 1) throw Refuse(call.Args[1], "PlayerAction(...) takes its description, then settings by name");
        button["name"] = identifier.Replace('_', ' ');
        foreach (var (key, v) in call.Keywords)
        {
            switch (key)
            {
                case "id":
                    id = Int(v, "id");
                    break;
                case "name":
                    Later(button, "name", v, asText: true);
                    break;
                case "description":
                    Later(button, "description", v, asText: true);
                    break;
                case "shown_to" or "visible_to":
                    Later(button, "visibleTo", v, asText: false);
                    break;
                case "keys":
                    button["keys"] = Keys(v);
                    break;
                case "picks":
                    var picks = new JsonArray();
                    foreach (var item in Items(v))
                    {
                        if (item is not PyCall { Name: "Pick" } pick) throw Refuse(item, "picks=[...] lists Pick(game.Variable, from_cells=[...]) lines");
                        var made = new JsonObject();
                        if (pick.Args.Count > 0) made["variable"] = IsVariable(pick.Args[0]) ? VariableId(pick.Args[0]) : Literal(pick.Args[0]);
                        foreach (var (k, x) in pick.Keywords)
                        {
                            if (k is "from_cells" or "from_" or "cells") Later(made, "from", x, asText: false);
                            else if (k == "variable") made["variable"] = VariableId(x);
                            else Keyword(made, typeof(CardPick), k, x, "Pick(...)");
                        }

                        picks.Add(Ordered(made, "variable", "from"));
                    }

                    button["picks"] = picks;
                    break;
                default:
                    Keyword(button, typeof(ManualTrigger), key, v, "PlayerAction(...)");
                    break;
            }
        }

        button["id"] = id = _ids.Take("PlayerAction", id, HasId(call));
        _buttonList.Add(Ordered(button, "id", "name", "description", "visibleTo"));
        _buttons[identifier] = id;
    }

    // ---------------------------------------------------------------- checks, pictures, ways to play

    private void Check(PyCall call)
    {
        var test = new JsonObject { ["kind"] = Enum(new PyName(call.Name!) { Line = call.Line }, typeof(Simulation.GameTestKindEnum), "a check") };
        if (call.Args.Count == 1) Later(test, "formula", call.Args[0], asText: true);
        else if (call.Args.Count >= 2)
        {
            test["name"] = Text(call.Args[0], "a check's name");
            Later(test, "formula", call.Args[1], asText: true);
        }

        foreach (var (key, v) in call.Keywords)
        {
            if (key == "formula") Later(test, "formula", v, asText: true);
            else Keyword(test, typeof(Simulation.GameTest), key, v, $"{call.Name}(...)");
        }

        if (!test.ContainsKey("formula")) throw Refuse(call, $"{call.Name}(...) needs what to check: {call.Name}(\"Every card is somewhere\", cards(...) == 52)");
        _testList.Add(Ordered(test, "kind", "name", "formula"));
    }

    /// <summary>v0.55: a value drawn on the cards: on_card(this.Health, look=liquid, at=bottom_right, down=[float, shake]).</summary>
    private void OnCard(PyCall call)
    {
        const string how = "on_card takes a value of the card, then its settings by name: on_card(this.Health, look=liquid, at=bottom_right)";
        if (call.Args.Count > 1) throw Refuse(call.Args[1], how);
        var show = new JsonObject();
        if (call.Args.Count == 1) Later(show, "value", call.Args[0], asText: true);
        foreach (var (key, value) in call.Keywords)
        {
            if (value is PyConst { Kind: PyConstKind.None }) continue;
            var setting = CodeNames.Camel(key);
            switch (setting)
            {
                case "id":
                    show["id"] = Int(value, "id");
                    break;
                case "when" when ShowWord(value) is { } word && Names.CloseNames.Fold(word) == Names.CloseNames.Fold(CardShow.WhenNotNormal):
                    show["when"] = CardShow.WhenNotNormal;
                    break;
                case "down" or "up":
                    show[setting] = new JsonArray((value is PyList or PyTuple ? Items(value) : new List<PyNode> { value }).Select(e => (JsonNode?)ShowName(setting, key, e)).ToArray());
                    break;
                case "cards": // v0.61: the cards it is drawn on, by name: ["Lives", "Extra life"], also bare (Extra_life) and one alone
                    show[setting] = new JsonArray((value is PyList or PyTuple ? Items(value) : new List<PyNode> { value }).Select(card =>
                        (JsonNode?)(card is PyName bare ? bare.Id.Replace('_', ' ') : ShowWord(card) ?? throw Refuse(card, "cards= takes the names of cards of the deck: cards=[\"Captain\", \"Cannon\"]"))).ToArray());
                    break;
                case "colors" when value is PyConst { Kind: PyConstKind.Str } color: // one color, full or empty
                    show[setting] = new JsonArray(color.Value, color.Value, color.Value);
                    break;
                case var _ when CardShowNames.Takes(setting):
                    show[setting] = ShowName(setting, key, value);
                    break;
                default:
                    Keyword(show, typeof(CardShow), key, value, "on_card(...)");
                    break;
            }
        }

        if (!show.ContainsKey("value"))
        {
            // v0.59: a state says only while what is true it is there: on_card(look=iced, when=this.Frozen > 0)
            if (!CardShowNames.IsState($"{show["look"]}")) throw Refuse(call, how + $". Only a state needs no value: on_card(look=iced, when=this.Frozen > 0), with look= {CardShowNames.States}");
            show["value"] = "";
        }

        show["id"] = _ids.Take("on_card", CodeWriter.Int(show["id"]) ?? _showList.Count + 1, HasId(call));
        _showList.Add(Ordered(show, "id", "value"));
    }

    /// <summary>A word written bare or in quotes; null for anything else.</summary>
    private static string? ShowWord(PyNode node) => node switch
    {
        PyName name => name.Id,
        PyConst { Kind: PyConstKind.Str } text => text.Value,
        _ => null,
    };

    /// <summary>
    /// A look, a place, an effect or a drawing by its name. A bare word has to be one; a text in quotes the engine doesn't
    /// know is kept (the checker says so), because that is how the writer prints a name a game file holds.
    /// </summary>
    private static string ShowName(string setting, string key, PyNode node)
    {
        var word = ShowWord(node) ?? throw Refuse(node, $"{key}= takes a word: {string.Join(", ", CardShowNames.Of(setting).Take(4).Select(CardShowNames.InCode))}...");
        return CardShowNames.Find(setting, word) ?? (node is PyName
            ? throw Refuse(node, $"{key}= has no \"{word}\". {CardShowNames.Instead(setting, word)}".TrimEnd() +
                                 (CardShowNames.Of(setting).Count > 9 ? " The reference lists them all under \"Values on the cards\"." : ""))
            : word);
    }

    private void WayToPlay(PyCall call)
    {
        var variant = new JsonObject();
        if (call.Args.Count > 0) variant["name"] = Literal(call.Args[0]);
        if (call.Args.Count > 1) variant["description"] = Literal(call.Args[1]);
        foreach (var (key, v) in call.Keywords) variant[CodeNames.Camel(key.TrimEnd('_'))] = Literal(v);
        _variantList.Add(variant);
    }

    // ---------------------------------------------------------------- rules

    private void ReadRule(PyDef def)
    {
        if (_rules.ContainsKey(def.Name)) throw Refuse(def.Line, $"two rules are named {def.Name}: give one another name");
        Claim(def.Name, "rule", def.Line);
        if (def.Params.Count > 0) throw Refuse(def.Line, $"a rule takes nothing: def {def.Name}():");
        var rule = new JsonObject();
        var triggers = new JsonArray();
        var finish = false;
        foreach (var decorator in def.Decorators)
        {
            var call = decorator as PyCall ?? new PyCall(decorator, new(), new()) { Line = decorator.Line };
            switch (call.Name)
            {
                case "for_each":
                    if (call.Args.Count != 1) throw Refuse(call, "@for_each takes a table: @for_each(Seats) or @for_each(Seats, as_=\"seat\")");
                    rule["each"] = TableName(call.Args[0]);
                    foreach (var (key, v) in call.Keywords)
                        if (key is "as_" or "as" or "name") rule["as"] = Text(v, "the row's name");
                        else throw Refuse(v, "@for_each takes a table and as_=\"name\"");
                    break;
                case "when":
                    foreach (var trigger in Heads(call, ref finish)) triggers.Add(trigger);
                    break;
                default:
                    throw Refuse(decorator, $"a rule starts from @when(...) (and @for_each(...) for a table's rows), not @{Source(decorator)}");
            }
        }

        rule["triggers"] = triggers;
        Body(rule, def.Body, isInner: false);
        rule["finishFirst"] = finish;
        _rules[def.Name] = _ruleList.Count;
        _ruleNames.Add(def.Name);
        _ruleList.Add(rule);
    }

    /// <summary>The triggers of one @when(...) or when(...): a button, a trigger by its name, or a condition.</summary>
    private List<JsonObject> Heads(PyCall call, ref bool finish)
    {
        var heads = new List<JsonObject>();
        var others = new List<(string Name, PyNode Value)>();
        foreach (var (key, v) in call.Keywords)
        {
            if (key == "finish_first") finish = Bool(v);
            else others.Add((key, v));
        }

        foreach (var head in call.Args) heads.Add(Head(head, others.Count > 0 && call.Args.Count == 1 ? others : null));
        if (others.Count > 0 && (call.Args.Count != 1 || heads[0]["id"]?.GetValue<int>() != (int)TriggerEnum.Condition))
            throw Refuse(others[0].Value, $"{others[0].Name}= goes with a condition: @when(game.X == 1, {others[0].Name}=...); a trigger takes its settings inside its own ( )");
        return heads;
    }

    private JsonObject Head(PyNode head, List<(string Name, PyNode Value)>? settings)
    {
        switch (head)
        {
            case PyName name when _buttons.TryGetValue(name.Id, out var button):
                return new JsonObject { ["id"] = button, ["parameters"] = new JsonArray() };
            case PyName name when CodeNames.Trigger(name.Id) is { } bare && bare.Id != (int)TriggerEnum.Condition:
                return new JsonObject { ["id"] = bare.Id, ["parameters"] = new JsonArray() };
            case PyCall { Name: "trigger" } fallback:
                return Fallback(fallback);
            case PyCall { Name: "formula", Args.Count: 1, Keywords.Count: 0 }:
                break; // a condition kept as it is
            case PyCall { Name: { } name } call when CodeNames.Trigger(name) is { } trigger && trigger.Id != (int)TriggerEnum.Condition:
                return new JsonObject { ["id"] = trigger.Id, ["parameters"] = Settings(trigger, call.Args, call.Keywords, call) };
            case PyCall { Name: "when" }:
                throw Refuse(head, "@when takes its triggers itself: @when(Battle) above, or if when(...): inside a rule");
        }

        var condition = EngineRegistry.GetTrigger((int)TriggerEnum.Condition)!.Definition;
        return new JsonObject
        {
            ["id"] = condition.Id,
            ["parameters"] = Settings(condition, new List<PyNode> { head }, settings ?? new(), head),
        };
    }

    /// <summary>A rule's (or inner rule's) lines: its description, finish_first(), rule(...), then its items.</summary>
    private void Body(JsonObject rule, List<PyStmt> body, bool isInner)
    {
        var lines = body.ToList();
        if (lines.FirstOrDefault() is PyExprStmt { Value: PyConst { Kind: PyConstKind.Str } or PyFString } doc)
        {
            Later(rule, "description", doc.Value, asText: true);
            lines.RemoveAt(0);
        }

        var actions = new JsonArray();
        rule["actions"] = actions;
        foreach (var line in lines)
        {
            if (line is PyExprStmt { Value: PyCall { Name: "finish_first" } finish } && isInner)
            {
                if (finish.Args.Count > 0 || finish.Keywords.Count > 0) throw Refuse(finish, "finish_first() takes nothing");
                rule["finishFirst"] = true;
                continue;
            }

            if (line is PyExprStmt { Value: PyCall { Name: "rule" } settings })
            {
                foreach (var (key, v) in settings.Keywords)
                {
                    if (key == "otherwise") rule["otherwise"] = Bool(v);
                    else Keyword(rule, typeof(Rule), key, v, "rule(...)");
                }

                continue;
            }

            Guard(line.Line, () => Item(line, actions));
        }
    }

    private void Item(PyStmt line, JsonArray actions)
    {
        switch (line)
        {
            case PyPass:
                return;
            case PyIf branches:
                for (var i = 0; i < branches.Branches.Count; i++)
                {
                    var (test, body, at) = branches.Branches[i];
                    var inner = new JsonObject();
                    var otherwise = i > 0;
                    var triggers = new JsonArray();
                    var finish = false;
                    if (test is PyCall { Name: "when" or "otherwise" } heads)
                    {
                        otherwise |= heads.Name == "otherwise";
                        foreach (var trigger in Heads(heads, ref finish)) triggers.Add(trigger);
                    }
                    else if (test != null)
                    {
                        triggers.Add(Head(test, null));
                    }

                    if (otherwise) inner["otherwise"] = true;
                    inner["triggers"] = triggers;
                    Body(inner, body, isInner: true);
                    if (finish) inner["finishFirst"] = true;
                    actions.Add(new JsonObject { ["rule"] = Ordered(inner, "description", "otherwise", "finishFirst", "triggers", "actions") });
                    _ = at;
                }

                return;
            case PyFor loop:
                Block(loop, actions);
                return;
            case PyWith together:
                if (together.What is not PyCall { Name: AtTheSameTime, Args.Count: 0, Keywords.Count: 0 })
                    throw Refuse(line.Line, $"write with {AtTheSameTime}(): and its steps under it; for a table's rows for seat in {AtTheSameTime}(Seats):");
                var steps = new JsonArray();
                foreach (var step in together.Body) Guard(step.Line, () => Item(step, steps));
                actions.Add(new JsonObject { ["atOnce"] = true, ["actions"] = steps });
                return;
            case PyAssign assign:
                actions.Add(Assignment(assign));
                return;
            case PyExprStmt { Value: PyCall call }:
                actions.Add(Step(call));
                return;
            case PyReturn:
                throw Refuse(line.Line, "a rule has no return: it ends after its last line; to stop early, put the rest under an if");
            case PyRefused refused:
                throw Refuse(line.Line, RefusedWord(refused.Keyword));
            case PyExprStmt { Value: PyConst { Kind: PyConstKind.Str } }:
                throw Refuse(line.Line, "a text alone is a rule's description only on its first line; to show it write show_message(text=\"...\")");
            case PyDef:
                throw Refuse(line.Line, "a def goes at the top of the file, not inside a rule");
            default:
                throw Refuse(line.Line, "a rule's lines are steps (move_cards(...)), game.X = ..., if, and for x in Table:");
        }
    }

    /// <summary>v0.56: the word around steps, or a table's rows, that play together on the board.</summary>
    internal const string AtTheSameTime = "at_the_same_time";

    private void Block(PyFor loop, JsonArray actions)
    {
        var block = new JsonObject();
        PyNode table = loop.Iter;
        if (loop.Iter is PyCall { Name: AtTheSameTime } together)
        {
            if (together.Args.Count != 1 || together.Keywords.Count > 0)
                throw Refuse(together, $"{AtTheSameTime} takes the rows: for {loop.Target} in {AtTheSameTime}(Seats):");
            block["atOnce"] = true;
            table = together.Args[0];
        }

        if (table is PyCall { Func: PyAttr { Name: "where" } where } filter)
        {
            table = where.Value;
            if (filter.Args.Count != 1 || filter.Args[0] is not PyLambda { Params.Count: 1 } lambda)
                throw Refuse(filter, $"for {loop.Target} in Table.where(lambda {loop.Target}: ...): one lambda with the row's name");
            if (lambda.Params[0] != loop.Target)
                throw Refuse(filter, $"the lambda's name is the row's: for {loop.Target} in T.where(lambda {loop.Target}: ...)");
            Later(block, "where", lambda.Body, asText: true);
        }

        if (table is not PyName name || !_tables.TryGetValue(name.Id, out var tableName))
            throw Refuse(loop.Iter, _tables.Count == 0
                ? "for goes over a table's rows, and this game has no table: make one (Seats = Table(...)) or write the steps once per player"
                : $"for goes over a table's rows: for {loop.Target} in {_tables.Keys.First()}: (tables: {string.Join(", ", _tables.Keys)})");
        block["each"] = tableName;
        if (loop.Target != "row") block["as"] = loop.Target;
        var items = new JsonArray();
        var body = loop.Body.ToList();
        if (body.FirstOrDefault() is PyExprStmt { Value: PyCall { Name: "block" } settings })
        {
            foreach (var (key, v) in settings.Keywords) Keyword(block, typeof(Models.Global.Classes.Action), key, v, "block(...)");
            body.RemoveAt(0);
        }

        foreach (var line in body) Guard(line.Line, () => Item(line, items));
        block["actions"] = items;
        actions.Add(Ordered(block, "each", "as", "where", "atOnce", "actions"));
    }

    /// <summary>game.X = v, South.X += 1, seat.Player.X -= 2, all_players.X = 0: Set Variable or Add To Variable.</summary>
    private JsonObject Assignment(PyAssign assign)
    {
        if (assign.Target is PyName plain)
            throw Refuse(assign.Line, $"\"{plain.Id} = ...\": a rule keeps values in game variables: make game.{plain.Id} = Number(0) at the top, then write game.{plain.Id} = ... here");
        if (assign.Target is not PyAttr { } target)
            throw Refuse(assign.Line, "a rule sets a variable on its owner: game.X = ..., South.X = ..., me.X += 1");
        if (assign.Op is not ("=" or "+=" or "-="))
            throw Refuse(assign.Line, $"{assign.Op} is not a step: = sets a variable, += and -= add to it; for more write game.X = game.X * 2");
        var action = EngineRegistry.GetAction(assign.Op == "=" ? (int)ActionEnum.SetVariable : (int)ActionEnum.ChangeVariable)!.Definition;
        ParameterDefinition Setting(string key) => action.Parameters.First(p => p.Key == key);
        var owner = target.Value;
        var ownerWord = owner is PyName word ? word.Id : null;

        (VariableScopeEnum Scope, string Name, string Identifier, int Id, VariableTypeEnum Type) variable;
        if (ownerWord == "game") variable = FindVariable(VariableScopeEnum.Game, target.Name, target);
        else if (ownerWord == "all_players") variable = FindVariable(VariableScopeEnum.Player, target.Name, target);
        else if (ownerWord == "all_teams") variable = FindVariable(VariableScopeEnum.Team, target.Name, target);
        else if (ownerWord is "card" or "this")
            throw Refuse(assign.Line, $"a card's variable is set with set_variable(card.{target.Name}, value, ...) and the cards it is set on");
        else
        {
            var found = _variables.Where(v => v.Scope is VariableScopeEnum.Player or VariableScopeEnum.Team && (v.Identifier == target.Name || v.Name == target.Name)).ToList();
            if (found.Count == 0)
                throw Refuse(target, NotAVariable(target.Name) ?? (_variables.Any(v => v.Identifier == target.Name)
                    ? $"{target.Name} is not a player's or a side's variable: write {CodeNames.Of(_variables.First(v => v.Identifier == target.Name).Scope)}.{target.Name}"
                    : $"{target.Name} is not a variable: make it at the top (player.{target.Name} = Number(0)) and set it here"));
            variable = found[0];
        }

        var settings = new JsonArray();
        settings.Add(new JsonObject { ["id"] = Setting("variable").Id, ["value"] = variable.Id.ToString(CultureInfo.InvariantCulture) });
        var value = new JsonObject { ["id"] = Setting("value").Id, ["value"] = "" };
        _pending.GetValueOrAdd(value)["value"] = new Pending(assign.Value, true) { Negate = assign.Op == "-=" };
        // x += 1 says what Add To Variable does anyway: the value is left out, as the builder leaves it
        if (!(assign.Op == "+=" && IsDefaultValue(Setting("value"), assign.Value))) settings.Add(value);
        if (ownerWord is not ("game" or "all_players" or "all_teams"))
        {
            var who = new JsonObject { ["id"] = Setting(variable.Scope == VariableScopeEnum.Player ? "players" : "teams").Id, ["value"] = "" };
            Later(who, "value", owner, asText: true);
            settings.Add(who);
        }

        return new JsonObject { ["id"] = action.Id, ["parameters"] = settings };
    }

    private (VariableScopeEnum Scope, string Name, string Identifier, int Id, VariableTypeEnum Type) FindVariable(VariableScopeEnum scope, string name, PyNode at)
    {
        var found = _variables.FirstOrDefault(v => v.Scope == scope && (v.Identifier == name || v.Name == name));
        if (found.Name != null) return found;
        var elsewhere = _variables.FirstOrDefault(v => v.Identifier == name || v.Name == name);
        throw Refuse(at, NotAVariable(name) ?? (elsewhere.Name != null
            ? $"{name} is a {CodeNames.Of(elsewhere.Scope)} variable: write {CodeNames.Of(elsewhere.Scope)}.{name}"
            : $"{CodeNames.Of(scope)}.{name} is not made: add {CodeNames.Of(scope)}.{name} = Number(0) (or YesNo, Choice...) at the top"));
    }

    private JsonObject Step(PyCall call)
    {
        switch (call.Name)
        {
            case "step":
                return Fallback(call);
            case "print":
                throw Refuse(call, "print shows nothing in a game: write show_message(text=\"...\")");
            case { } name when _allRules.Contains(name):
                throw Refuse(call, $"a rule can't be called: {name} runs on its own @when; to run the same steps here, write them here, or give both rules the same @when");
            case { } name when CodeNames.Action(name) is { } action:
                return new JsonObject { ["id"] = action.Id, ["parameters"] = Settings(action, call.Args, call.Keywords, call) };
            case { } name when _taken.TryGetValue(name, out var thing) && thing.What == "function":
                throw Refuse(call, $"{name} is a game function: it gives a value for a formula (game.X = {name}(...)), it is not a step");
            default:
                throw Refuse(call, $"\"{Source(call.Func)}\" is not a step: the steps are the actions of the reference (the nearest: " +
                                   $"{Nearest(Source(call.Func), EngineRegistry.Catalog.Actions.Select(CodeNames.Of))})");
        }
    }

    /// <summary>A step's or trigger's settings: the given values in order for its required ones, the others by name.</summary>
    private JsonArray Settings(ElementDefinition definition, List<PyNode> args, List<(string Name, PyNode Value)> keywords, PyNode at)
    {
        var settings = new JsonArray();
        var given = new HashSet<int>();
        var inGroups = definition.Required.SelectMany(g => g).ToHashSet();
        void Add(ParameterDefinition parameter, PyNode value, bool unnamed = false)
        {
            // several cells given without a name where one goes: the required setting's alternative that takes
            // several (from_positions); by name, the setting is kept as written
            if (unnamed && value is PyList or PyTuple && Items(value).Count > 1 && parameter.Type != ParameterTypeEnum.Positions &&
                definition.Required.FirstOrDefault(g => g.Contains(parameter.Id)) is { } group &&
                definition.Parameters.FirstOrDefault(p => group.Contains(p.Id) && p.Type == ParameterTypeEnum.Positions) is { } several)
                parameter = several;
            if (!given.Add(parameter.Id)) throw Refuse(value, $"{CodeNames.Of(parameter)} is given twice");
            // (a choice in quotes is meant as the choice)
            if (parameter.Field != null && value is PyConst { Kind: PyConstKind.Str } quoted && CodeNames.Option(parameter, quoted.Value) != null)
                value = new PyName(quoted.Value) { Line = value.Line };
            if (parameter.Field is { } field && IsPicked(parameter, value))
            {
                Picked(definition, field, parameter, value, settings);
                return;
            }

            // a value that says what the engine does anyway is left out, as the builder leaves it (pause(1))
            if (!inGroups.Contains(parameter.Id) && IsDefaultValue(parameter, value)) return;
            var setting = new JsonObject { ["id"] = parameter.Id };
            if (value is PyName word && parameter.CodeWords.FirstOrDefault(w => w.Value == word.Id) is { Key: { } meant })
                setting["value"] = meant; // count=all
            else if (parameter.OptionSource == OptionSources.Variables && IsVariable(value)) setting["value"] = VariableId(value).ToString(CultureInfo.InvariantCulture);
            else if (parameter.OptionSource == OptionSources.Timers) setting["value"] = TimerId(value); // v0.60
            else if (OptionValue(parameter, value) is { } option) setting["value"] = option;
            else if (parameter.Picker != null && value is PyName picked) setting["value"] = picked.Id; // v0.57: icon=skull, sound=none
            else Later(setting, "value", value, asText: true);
            settings.Add(setting);
        }

        // settings without their names go in the reference's order: move_cards(Deck, Hand, 5); a step with no
        // required setting takes only its first one so (show_message("Hi")): two texts could be either way round
        var order = CodeNames.InOrder(definition).Where(p => !p.Look && !p.NamedOnly).ToList(); // (looks always by name)
        if (definition.Required.All(g => g.Length == 0)) order = order.Take(CodeNames.Unnamed(definition)).ToList();
        // several cells one after another where a list of them goes: change_visibility(A, B), shuffle(Deck, Discard)
        // (not where the second one is a setting of its own: swap_cards(A, B))
        if (args.Count > 1 && order.Count > 0 && order[0].Type == ParameterTypeEnum.Positions && order.ElementAtOrDefault(1)?.Type != ParameterTypeEnum.Positions)
        {
            var places = args.TakeWhile(IsPlace).ToList();
            if (places.Count > 1)
                args = args.Skip(places.Count).Prepend(new PyList(places.SelectMany(p => p is PyList or PyTuple ? Items(p) : new List<PyNode> { p }).ToList())
                    { First = places[0].First, Last = places[^1].Last }).ToList();
        }

        for (var i = 0; i < args.Count; i++)
        {
            if (i >= order.Count)
                throw Refuse(args[i], order.Count == 0
                    ? $"{CodeNames.Of(definition)} takes its settings by name: {string.Join(", ", definition.Fields.Select(p => CodeNames.Of(p) + "="))}"
                    : $"{CodeNames.Of(definition)} takes {order.Count} setting{(order.Count == 1 ? "" : "s")} without a name, in this order: " +
                      $"{string.Join(", ", order.Select(CodeNames.Of))}; give the others by name: " +
                      string.Join(", ", definition.Fields.Except(order).Select(p => CodeNames.Of(p) + "=")));
            Add(order[i], args[i], unnamed: true);
        }

        foreach (var (key, value) in keywords)
        {
            var parameter = CodeNames.Parameter(definition, key)
                            ?? throw Refuse(value, $"{CodeNames.Of(definition)} has no setting {key}: it has {string.Join(", ", definition.Fields.Select(CodeNames.Of))}");
            Add(parameter, value);
        }

        _ = at;
        return settings;
    }

    /// <summary>v0.63: a field of several settings is given things picked (a player, a team, a formula, a list), not one of its choices.</summary>
    private bool IsPicked(ParameterDefinition parameter, PyNode value) =>
        value is not PyName word || CodeNames.Option(parameter, word.Id) == null && (_players.ContainsKey(word.Id) || _teams.ContainsKey(word.Id) || IsFormulaWord(word.Id)
            ? true
            : throw Refuse(value, $"{word.Id} is not a choice of {CodeNames.Of(parameter)}: {string.Join(", ", parameter.Options.Select(CodeNames.Of))}, or players and sides made above: " +
                                  $"[{string.Join(", ", _players.Keys.Concat(_teams.Keys).Take(6))}]"));

    /// <summary>visible_to=[South, EW, game.Dealer]: the teams go in the setting that lists teams, everything else in the one that takes both.</summary>
    private void Picked(ElementDefinition definition, OneField field, ParameterDefinition parameter, PyNode value, JsonArray settings)
    {
        var items = value is PyList or PyTuple ? Items(value) : new List<PyNode> { value };
        if (items.Count == 0) throw Refuse(value, $"{CodeNames.Of(parameter)}=[] names nobody: write {CodeNames.Of(parameter.Options.First(o => o.Key == "nobody"))} if that is meant");
        if (items.OfType<PyName>().FirstOrDefault(n => CodeNames.Option(parameter, n.Id) != null && !_players.ContainsKey(n.Id) && !_teams.ContainsKey(n.Id)) is { } choice)
            throw Refuse(choice, $"{choice.Id} stands alone: {CodeNames.Of(parameter)}={choice.Id}");
        foreach (var list in field.Lists.Select(id => definition.Parameters.First(p => p.Id == id)))
        {
            var mine = items.Where(item => list.TakesTeams != (item is PyName name && _teams.ContainsKey(name.Id))).ToList();
            if (mine.Count == 0) continue;
            var setting = new JsonObject { ["id"] = list.Id };
            Later(setting, "value", mine.Count == 1 ? mine[0] : new PyList(mine) { Line = value.Line }, asText: true);
            settings.Add(setting);
        }
    }

    /// <summary>A number, text or choice written as it is that equals the setting's default (pause(1), x += 1).</summary>
    private static bool IsDefaultValue(ParameterDefinition parameter, PyNode value) =>
        parameter.Default != null && (value is PyConst { Kind: PyConstKind.Num or PyConstKind.Str } constant && constant.Value == parameter.Default ||
                                      OptionValue(parameter, value) == parameter.Default);

    /// <summary>A setting with choices given by a choice's name (visibility=hidden), as the value the file keeps; null: not a choice.</summary>
    private static string? OptionValue(ParameterDefinition parameter, PyNode value)
    {
        if (parameter.Options.Count == 0) return null;
        // (a choice of yes and no also takes Yes, No, True and False, as every other yes and no does)
        string? One(PyNode node) => (node switch
            {
                PyName name => CodeNames.Option(parameter, name.Id) ?? YesOrNo(name.Id is "Yes" ? true : name.Id is "No" ? false : null),
                PyConst { Kind: PyConstKind.True or PyConstKind.False } word => YesOrNo(word.Kind == PyConstKind.True),
                _ => null,
            }) is { } option
            ? Convert.ToString(option.Value, CultureInfo.InvariantCulture)
            : null;
        OptionDefinition? YesOrNo(bool? yes) => yes is { } chosen && parameter.Options.Count == 2 &&
                                                CodeNames.Option(parameter, "yes") is { } on && CodeNames.Option(parameter, "no") is { } off
            ? chosen ? on : off
            : null;
        if (parameter.Type == ParameterTypeEnum.MultiSelect && value is PyList or PyTuple)
        {
            var parts = Items(value).Select(One).ToList();
            return parts.All(p => p != null) ? string.Join(",", parts) : null;
        }

        if (One(value) is { } single) return single;
        if (value is PyName unknown && !IsFormulaWord(unknown.Id) && parameter.Type is ParameterTypeEnum.Select or ParameterTypeEnum.MultiSelect)
            throw Refuse(value, $"{unknown.Id} is not a choice of {CodeNames.Of(parameter)}: {string.Join(", ", parameter.Options.Select(CodeNames.Of))}");
        return null;
    }

    private static bool IsFormulaWord(string word) =>
        word is "True" or "False" || Expression.IsEngineWord(word) || GameNames.CodeWords.Contains(word); // me, moved, changed, here...

    private JsonObject Fallback(PyCall call)
    {
        if (call.Args.Count < 2 || call.Args[1] is not PyDict settings)
            throw Refuse(call, $"{call.Name}(id, {{setting: value}}) keeps an unknown {call.Name} as it is");
        var made = new JsonObject { ["id"] = Literal(call.Args[0]) };
        var list = new JsonArray();
        foreach (var (key, value) in settings.Pairs) list.Add(new JsonObject { ["id"] = Literal(key), ["value"] = Literal(value) });
        made["parameters"] = list;
        foreach (var (key, value) in call.Keywords) made[CodeNames.Camel(key.TrimEnd('_'))] = Literal(value);
        return made;
    }

    // ---------------------------------------------------------------- names now

    /// <summary>A variable named with its owner (game.X); anything else at a variable's place is kept as it is.</summary>
    private static bool IsVariable(PyNode node) => node is PyAttr { Value: PyName { Id: "game" or "player" or "team" or "card" } };

    private int VariableId(PyNode node)
    {
        if (node is PyConst { Kind: PyConstKind.Num }) return Int(node, "a variable's id");
        if (node is not PyAttr { Value: PyName owner } attr || owner.Id is not ("game" or "player" or "team" or "card"))
            throw Refuse(node, "a variable is named with its owner: game.X, player.X, team.X or card.X");
        var scope = (VariableScopeEnum)System.Enum.Parse(typeof(VariableScopeEnum), owner.Id, ignoreCase: true);
        return FindVariable(scope, attr.Name, node).Id;
    }

    private string TableName(PyNode node) =>
        node is PyName name && _tables.TryGetValue(name.Id, out var table) ? table
        : node is PyConst { Kind: PyConstKind.Str } text ? text.Value
        : throw Refuse(node, $"a table made above goes here ({string.Join(", ", _tables.Keys.DefaultIfEmpty("none yet"))})");

    /// <summary>Surely a cell (or a list of them) by its name: one made above, cell(14), a Cell variable or a table's cell column.</summary>
    private bool IsPlace(PyNode node) => node switch
    {
        PyName name => _cells.ContainsKey(name.Id),
        PyCall { Name: "cell" } => true,
        PyList or PyTuple => Items(node).Count > 0 && Items(node).All(IsPlace),
        PyAttr attr => _cellColumns.Contains(attr.Name) ||
                       _variables.Any(v => v.Type == VariableTypeEnum.Cell && (v.Identifier == attr.Name || v.Name == attr.Name)),
        _ => false,
    };

    private int CellNumber(PyNode node)
    {
        switch (node)
        {
            case PyName name when _cells.TryGetValue(name.Id, out var cell):
                return cell;
            case PyCall { Name: "cell", Args.Count: 1 } call:
                return Int(call.Args[0], "a cell's number");
            case PyConst { Kind: PyConstKind.Num }:
                return Int(node, "a cell's number");
            default:
                throw Refuse(node, $"a cell made above goes here ({string.Join(", ", _cells.Keys.Take(6))}{(_cells.Count > 6 ? ", ..." : "")})");
        }
    }

    /// <summary>The names most like a wrong one (same start, then the rest), for "write ... instead".</summary>
    private static string Nearest(string wrong, IEnumerable<string> names)
    {
        static int Common(string a, string b)
        {
            var n = 0;
            while (n < a.Length && n < b.Length && char.ToLowerInvariant(a[n]) == char.ToLowerInvariant(b[n])) n++;
            return n;
        }

        // the same start first, then the fewest letters to change (show_mesage: show_message)
        var list = names.OrderByDescending(n => Common(wrong, n)).ThenBy(n => Distance(wrong, n)).ThenBy(n => n, StringComparer.Ordinal)
            .Take(4).ToList();
        return list.Count == 0 ? "none made yet" : string.Join(", ", list);
    }

    private static int Distance(string a, string b)
    {
        var row = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var previous = row[0];
            row[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var keep = row[j];
                row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), previous + (char.ToLowerInvariant(a[i - 1]) == char.ToLowerInvariant(b[j - 1]) ? 0 : 1));
                previous = keep;
            }
        }

        return row[b.Length];
    }

    private string PlayersNow(PyNode node)
    {
        string One(PyNode item) => item switch
        {
            PyName name when _players.TryGetValue(name.Id, out var id) => id.ToString(CultureInfo.InvariantCulture),
            PyConst { Kind: PyConstKind.Num } => Int(item, "a player's id").ToString(CultureInfo.InvariantCulture),
            PyConst { Kind: PyConstKind.Str } text => text.Value,
            _ => FormulaNow(item),
        };
        return node is PyList or PyTuple ? string.Join(", ", Items(node).Select(One)) : One(node);
    }

    // ---------------------------------------------------------------- values worked out after the walk

    private void Later(JsonObject holder, string key, PyNode node, bool asText)
    {
        holder[key] = asText ? "" : null;
        _pending.GetValueOrAdd(holder)[key] = new Pending(node, asText);
    }

    /// <summary>The values to work out by where they are in the file (a JSON pointer), once the file is put together.</summary>
    private readonly Dictionary<string, Pending> _places = new(StringComparer.Ordinal);

    private void Locate()
    {
        var paths = new Dictionary<JsonObject, string>(ReferenceEqualityComparer.Instance);
        void Visit(JsonNode? node, string path)
        {
            if (node is JsonObject map)
            {
                paths[map] = path;
                foreach (var (key, value) in map) Visit(value, $"{path}/{GameWalker.Escape(key)}");
            }
            else if (node is JsonArray list)
            {
                for (var i = 0; i < list.Count; i++) Visit(list[i], $"{path}/{i}");
            }
        }

        Visit(_game, "");
        foreach (var (holder, places) in _pending)
            if (paths.TryGetValue(holder, out var path))
                foreach (var (key, pending) in places)
                    _places[$"{path}/{GameWalker.Escape(key)}"] = pending;
        _pending.Clear();
    }

    private Pending? Take(string pointer) => _places.Remove(pointer, out var pending) ? pending : null;

    /// <summary>The walker over the read game: each place it knows gets its value worked out by its kind.</summary>
    private sealed class CodeBack(CodeReader reader) : GameWalker(reader._game)
    {
        private void Work(JsonObject holder, string key, Func<Pending, JsonNode?> convert)
        {
            if (reader.Take(Pointer) is not { } pending) return;
            reader.Guard(pending.Node.Line, () => holder[key] = convert(pending));
        }

        protected override void Number(JsonObject holder, string key) => Work(holder, key, p => reader.CellNumber(p.Node));

        protected override void Numbers(JsonObject holder, string key) => Work(holder, key, p => reader.CellsValue(p.Node, asText: false, list: true));

        protected override void Cells(JsonObject holder, string key) => Work(holder, key, p => reader.CellsValue(p.Node, p.AsText, list: false));

        protected override void Spots(JsonObject holder, string key) => Work(holder, key, p => reader.CellsValue(p.Node, p.AsText, list: false, players: true));

        protected override void Formula(JsonObject holder, string key) => Work(holder, key, p => reader.FormulaValue(p));

        protected override void Message(JsonObject holder, string key) => Work(holder, key, p => reader.MessageValue(p.Node));

        protected override void Picked(JsonObject holder, string key) => Work(holder, key, p => reader.PickedValue(p.Node));

        protected override void Players(JsonObject holder, string key) => Work(holder, key, p => reader.PeopleValue(p, reader._players, reader._playerList, "role"));

        protected override void Teams(JsonObject holder, string key) => Work(holder, key, p => reader.PeopleValue(p, reader._teams, reader._teamList, "name"));

        protected override void Choices(JsonObject holder, string key) => Work(holder, key, p => reader.ChoicesValue(p.Node));

        protected override void Each(JsonObject holder, string key) => Work(holder, key, p => reader.TableName(p.Node));

        protected override void Filter(JsonObject holder, string key) => Work(holder, key, p => reader.FormulaValue(p));
    }

    /// <summary>Places no kind of the walker took: a plain value (a count, a label), Python as a formula where it is not one.</summary>
    private void Leftovers()
    {
        foreach (var (pointer, pending) in _places)
        {
            var parts = pointer.Split('/').Skip(1).Select(p => p.Replace("~1", "/").Replace("~0", "~")).ToList();
            JsonNode? holder = _game;
            foreach (var part in parts.SkipLast(1))
                holder = holder is JsonArray list ? list[int.Parse(part, CultureInfo.InvariantCulture)] : holder?[part];
            if (holder is not JsonObject parent) continue;
            Guard(pending.Node.Line, () => parent[parts[^1]] = pending.AsText ? FormulaValue(pending) : Literal(pending.Node, names: true));
        }

        _places.Clear();
    }

    /// <summary>The squares no cell takes are not used (a cell's area covers the squares under it).</summary>
    private void Unused()
    {
        var taken = new HashSet<int>();
        foreach (var (_, number) in _cells)
        {
            var entry = _grid[number.ToString(CultureInfo.InvariantCulture)] as JsonObject;
            if (CodeWriter.Bool(entry?["unused"])) continue; // a square marked Not used is no cell, whatever it says
            var last = CodeWriter.Int(entry?["mergeTo"]) ?? number;
            if (last < number || last % _width < number % _width) last = number;
            for (var r = number / _width; r <= last / _width; r++)
            for (var c = number % _width; c <= last % _width; c++)
                taken.Add(r * _width + c);
        }

        for (var n = 0; n < _width * _height; n++)
            if (!taken.Contains(n) && _grid[n.ToString(CultureInfo.InvariantCulture)] == null)
                _grid[n.ToString(CultureInfo.InvariantCulture)] = new JsonObject { ["id"] = n, ["unused"] = true };
        var sorted = _grid.OrderBy(p => int.Parse(p.Key, CultureInfo.InvariantCulture)).ToList();
        _grid.Clear();
        foreach (var (key, value) in sorted) _grid[key] = value;
    }

    /// <summary>The lines of bot_goal, as written.</summary>
    private readonly List<PyNode> _goal = new();

    private void Goal()
    {
        if (_goal.Count == 0) return;
        var lines = new List<string>();
        foreach (var line in _goal) Guard(line.Line, () => lines.Add(GoalLine(line)));
        _game["botGoal"] = lines.Count == 1 ? lines[0] : new JsonArray(lines.Select(line => (JsonNode?)line).ToArray());
    }

    /// <summary>
    /// A line of bot_goal: Python in quotes, as formulas are everywhere else in code ("cards.where(lambda c: ...)"). One
    /// written in the builder's language ("if(me = Seat 1, 1, 0)") is kept word for word.
    /// </summary>
    private string GoalLine(PyNode line)
    {
        if (line is not PyConst { Kind: PyConstKind.Str } text) return FormulaNow(line);
        var written = text.Value.Trim();
        try
        {
            var formula = Expression.FromPython(written, _formulas);
            return CodeValues.Same(formula) == CodeValues.Same(written) ? written : formula;
        }
        catch (Exception e) when (e is CodeException or ExpressionException && ReadsAsItIs(written))
        {
            return written;
        }
    }

    /// <summary>A formula in the builder's language, word for word.</summary>
    private bool ReadsAsItIs(string formula)
    {
        try
        {
            Expression.Check(formula, _formulas.Names, _functionList.Select(f => CodeWriter.Text(f?["name"]) ?? "").ToList());
            return true;
        }
        catch (ExpressionException)
        {
            return false;
        }
    }

    private JsonNode? FormulaValue(Pending pending)
    {
        var text = FormulaNow(pending.Node);
        if (!pending.Negate) return text;
        return Regex.IsMatch(text, @"^\d+(\.\d+)?$") ? "-" + text : $"-({text})";
    }

    /// <summary>A formula's text: a text in quotes as it is, formula("...") as it is, Python turned into the builder's language.</summary>
    private string FormulaNow(PyNode node) => node switch
    {
        PyConst { Kind: PyConstKind.Str } text => text.Value,
        PyConst { Kind: PyConstKind.Num } number => number.Value,
        PyCall { Name: "formula" or "message", Args.Count: 1 } call when call.Args[0] is PyConst { Kind: PyConstKind.Str } kept => kept.Value,
        PyFString => MessageValue(node),
        _ => Expression.FromPython(Source(node), _formulas),
    };

    /// <summary>v0.57: a sound, an icon, a color: a name in quotes, or a formula giving one (coin if game.Turn == me else bell).</summary>
    private string PickedValue(PyNode node) => Appearance.PickedValue.WithoutBraces(node switch
    {
        PyConst { Kind: PyConstKind.None } => Appearance.SoundCatalog.None,
        PyConst { Kind: PyConstKind.Str } or PyFString => MessageValue(node),
        _ => FormulaNow(node),
    });

    private string MessageValue(PyNode node)
    {
        switch (node)
        {
            case PyCall { Name: "message" or "formula", Args.Count: 1 } call when call.Args[0] is PyConst { Kind: PyConstKind.Str } kept:
                return kept.Value;
            case PyFString fstring:
                return string.Concat(fstring.Parts.Select(p => p.IsCode ? "{" + Expression.FromPython(p.Text, _formulas) + "}" : p.Text));
            case PyConst { Kind: PyConstKind.Str } text:
                // a message written without its f: its { } are still formulas
                return !text.Value.Contains('{') ? text.Value : Regex.Replace(text.Value, @"\{([^{}]*)\}", m =>
                {
                    try
                    {
                        return "{" + Expression.FromPython(m.Groups[1].Value, _formulas) + "}";
                    }
                    catch (Exception e) when (e is CodeException or ExpressionException)
                    {
                        return m.Value;
                    }
                });
            default:
                return FormulaNow(node);
        }
    }

    /// <summary>Cells: a name, cell(14), a number, a formula giving cells, or a list of them.</summary>
    private JsonNode? CellsValue(PyNode node, bool asText, bool list, bool players = false)
    {
        JsonNode? One(PyNode item)
        {
            switch (item)
            {
                case PyName name when _cells.TryGetValue(name.Id, out var cell):
                    return cell;
                case PyName name when players && _players.TryGetValue(name.Id, out var player):
                    return player;
                case PyName name when !IsFormulaWord(name.Id):
                    throw Refuse(item, $"{name.Id} is not a cell: a cell made at the top goes here ({Nearest(name.Id, _cells.Keys)}), or cell(14), or a formula giving cells (me.Hand)");
                case PyCall { Name: "cell", Args.Count: 1 } call when call.Args[0] is PyConst { Kind: PyConstKind.Num }:
                    return Int(call.Args[0], "a cell's number");
                case PyConst { Kind: PyConstKind.Num }:
                    return Int(item, "a cell's number");
                case PyConst { Kind: PyConstKind.Str } text:
                    return text.Value;
                case PyCall { Name: "formula", Args.Count: 1 } call when call.Args[0] is PyConst { Kind: PyConstKind.Str } kept:
                    return kept.Value;
                default:
                    var formula = Expression.FromPython(Source(item), _formulas, isCell: true);
                    return int.TryParse(formula, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : formula;
            }
        }

        var parts = node is PyList or PyTuple ? Items(node).Select(One).ToList() : new List<JsonNode?> { One(node) };
        // as the builder joins them: cells picked on the board "7,8", formulas typed "me.Hand, game.Drawn"
        var numbers = parts.All(p => p is JsonValue v && v.GetValueKind() == JsonValueKind.Number);
        if (asText) return string.Join(numbers ? "," : ", ", parts.Select(p => p is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? v.ToJsonString() : CodeWriter.Text(p) ?? ""));
        if (!list && parts.Count == 1 && node is not (PyList or PyTuple)) return parts[0];
        return new JsonArray(parts.ToArray());
    }

    /// <summary>v0.60: one choice, or a list of them: "Open", ["Open", "Trade"]; a formula giving one stays a formula.</summary>
    private JsonNode? ChoicesValue(PyNode node) =>
        string.Join(", ", (node is PyList or PyTuple ? Items(node) : new List<PyNode> { node })
            .Select(item => item is PyConst { Kind: PyConstKind.Str } text ? text.Value : CodeWriter.Text(FormulaNow(item)) ?? ""));

    /// <summary>Players or sides: their names in code, numbers, "me" and formulas, or a list of them.</summary>
    private JsonNode? PeopleValue(Pending pending, Dictionary<string, int> ids, JsonArray made, string nameKey)
    {
        var (node, asText) = (pending.Node, pending.AsText || pending.InRow);
        string? NameOf(int id) => made.OfType<JsonObject>().Where(o => CodeWriter.Int(o["id"]) == id).Select(o => CodeWriter.Text(o[nameKey])).FirstOrDefault();
        JsonNode? One(PyNode item) => item switch
        {
            PyName name when ids.TryGetValue(name.Id, out var id) => pending.InRow && NameOf(id) is { } named ? named : id,
            PyConst { Kind: PyConstKind.Num } => Int(item, "an id"),
            PyConst { Kind: PyConstKind.Str } text => text.Value,
            _ => FormulaNow(item),
        };

        var many = node is PyList or PyTuple;
        var parts = many ? Items(node).Select(One).ToList() : new List<JsonNode?> { One(node) };
        if (asText) return string.Join(", ", parts.Select(p => p is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? v.ToJsonString() : CodeWriter.Text(p) ?? ""));
        if (!many) return parts[0];
        // a list keeps its numbers first, then its formulas (as the file writes it)
        return new JsonArray(parts.Where(p => p is JsonValue v && v.GetValueKind() == JsonValueKind.Number)
            .Concat(parts.Where(p => !(p is JsonValue v && v.GetValueKind() == JsonValueKind.Number))).Select(p => p?.DeepClone()).ToArray());
    }

    // ---------------------------------------------------------------- the file put together

    private void Assemble()
    {
        var teams = _teamList.Count > 0;
        var modules = _modulesGiven ? _modulesSaid : CodeWriter.Implied(_variableList.Count > 0, teams, _game["permissions"] != null);
        JsonNode? Out(string key) => _game.Remove(key, out var value) ? value : null;

        var ordered = new JsonObject();
        void Put(string key, JsonNode? value)
        {
            if (value != null) ordered[key] = value;
        }

        Put("name", Out("name"));
        Put("rules", _ruleList);
        Put("startingDeck", Out("startingDeck") ?? new JsonArray());
        Put("startingPosition", Out("startingPosition") ?? 0);
        Put("grid", _grid);
        ordered["width"] = _width;
        ordered["height"] = _height;
        Put("manualTriggers", _buttonList);
        Put("players", _playerList);
        ordered["modules"] = new JsonArray(modules.Select(m => (JsonNode?)m).ToArray());
        if (teams) Put("teams", _teamList);
        if (_variableList.Count > 0) Put("variables", _variableList);
        if (_timerList.Count > 0) Put("timers", _timerList);
        if (_showList.Count > 0) Put("cardShows", _showList);
        if (_tableList.Count > 0) Put("tables", _tableList);
        if (_functionList.Count > 0) Put("functions", _functionList);
        foreach (var key in new[] { "cardColumns", "permissions", "appearance", "board", "pictures", "files", "effects", "allowUndo", "botGoal", "playersChooseSeats", "variantsLabel", "baseName" })
            Put(key, Out(key));
        if (_testList.Count > 0) Put("tests", _testList);
        if (_variantList.Count > 0) Put("variants", _variantList);
        foreach (var (key, value) in _game.ToList())
        {
            _game.Remove(key);
            ordered[key] = value;
        }

        foreach (var (key, value) in ordered.ToList())
        {
            ordered.Remove(key);
            _game[key] = value;
        }
    }

    /// <summary>The names formulas use: cells, players and sides by their names in this code.</summary>
    private FormulaCode Formulas()
    {
        List<T> Read<T>(JsonArray list) => list.Deserialize<List<T>>(CodeWriter.Web) ?? new();
        var players = Read<Player>(_playerList);
        var teams = Read<Team>(_teamList);
        var variables = Read<VariableDefinition>(_variableList);
        var columns = new Variables.CardColumns(_game["cardColumns"]?.Deserialize<CardColumnSettings>(CodeWriter.Web));
        var byNumber = _cells.GroupBy(c => c.Value).ToDictionary(g => g.Key, g => g.First().Key);
        var people = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (identifier, id) in _players)
            if (players.FirstOrDefault(p => p.Id == id) is { } player)
                people[identifier] = player.Role.Trim();
        foreach (var (identifier, id) in _teams)
            if (teams.FirstOrDefault(t => t.Id == id) is { } team)
                people[identifier] = team.Name.Trim();
        var byName = people.GroupBy(p => p.Value, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Key, StringComparer.OrdinalIgnoreCase);
        var quoted = variables.Concat(_game["cardColumns"] != null ? columns.All : Enumerable.Empty<VariableDefinition>())
            .Where(v => v.Type == VariableTypeEnum.Enum).SelectMany(v => v.Options).Select(o => o.Name.Trim())
            .Where(n => n.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var cellVariables = variables.Where(v => v.Type == VariableTypeEnum.Cell).Select(v => v.Name.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new FormulaCode
        {
            Names = Expression.MultiWordNames(players, teams, variables.Concat(columns.All)),
            HoldsACell = cellVariables.Contains,
            CellName = n => byNumber.GetValueOrDefault(n),
            CellNumber = name => _cells.TryGetValue(name, out var n) ? n : null,
            Identifier = name => byName.GetValueOrDefault(name.Trim()),
            NameOf = identifier => people.GetValueOrDefault(identifier),
            Quoted = name => quoted.Contains(name.Trim()) && !byName.ContainsKey(name.Trim()),
        };
    }

    /// <summary>
    /// A cell's or rule's name in this code is kept in the file (a hidden "name") where the engine would not work
    /// out the same one, so the next print shows the names the code used.
    /// </summary>
    private void HiddenNames()
    {
        for (var round = 0; round < 4; round++)
        {
            CreateGame game;
            try
            {
                game = _game.Deserialize<CreateGame>(CodeWriter.Web)!;
            }
            catch (JsonException)
            {
                return;
            }

            var names = new GameNames(game, CodeWriter.PrintedSquares(game));
            var changed = false;
            foreach (var (identifier, number) in _cells)
            {
                if (names.Cells.GetValueOrDefault(number) == identifier) continue;
                var key = number.ToString(CultureInfo.InvariantCulture);
                if (_grid[key] is not JsonObject entry)
                {
                    entry = new JsonObject { ["id"] = number };
                    _grid[key] = entry;
                }

                if (CodeWriter.Text(entry["name"]) == identifier) continue;
                entry["name"] = identifier;
                changed = true;
            }

            for (var r = 0; r < _ruleNames.Count && r < game.Rules.Count; r++)
            {
                if (names.Rules.GetValueOrDefault(game.Rules[r]) == _ruleNames[r]) continue;
                if (_ruleList[r] is not JsonObject rule || CodeWriter.Text(rule["name"]) == _ruleNames[r]) continue;
                rule["name"] = _ruleNames[r];
                changed = true;
            }

            if (!changed) return;
        }
    }

    // ---------------------------------------------------------------- settings by name (the generic rule)

    /// <summary>An object made of a call's settings by name, each the class property whose name in snake_case it is.</summary>
    private JsonObject Object(PyCall call, Type type, JsonObject into)
    {
        if (call.Args.Count > 0) throw Refuse(call.Args[0], $"{Source(call.Func)}(...) takes its settings by name");
        foreach (var (key, value) in call.Keywords) Keyword(into, type, key, value, $"{Source(call.Func)}(...)");
        return into;
    }

    private void Keyword(JsonObject into, Type type, string key, PyNode value, string where)
    {
        var property = PropertyOf(type, key)
                       ?? throw Refuse(value, $"{where} has no setting {key}: it has {string.Join(", ", Settable(type).Select(p => CodeNames.Safe(CodeNames.Snake(JsonName(p)))))}");
        var name = JsonName(property);
        var plain = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        if (name == "each")
        {
            into[name] = TableName(value);
            return;
        }

        if (plain == typeof(string) || plain == typeof(Engine.Tables.RefList))
        {
            Later(into, name, value, asText: plain == typeof(string));
            return;
        }

        into[name] = Typed(value, plain);
    }

    private static IEnumerable<PropertyInfo> Settable(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanWrite && p.GetCustomAttribute<JsonIgnoreAttribute>() is not { Condition: JsonIgnoreCondition.Always });

    private static PropertyInfo? PropertyOf(Type type, string key) =>
        Settable(type).FirstOrDefault(p => CodeNames.Safe(CodeNames.Snake(JsonName(p))) == key || CodeNames.Snake(JsonName(p)) == key.TrimEnd('_') ||
                                            string.Equals(JsonName(p), key, StringComparison.OrdinalIgnoreCase));

    private static string JsonName(PropertyInfo property) =>
        property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.CamelCase.ConvertName(property.Name);

    /// <summary>A value for a property of a known type: an enum by its member's name, a list of them, else a literal.</summary>
    private JsonNode? Typed(PyNode value, Type type)
    {
        if (type.IsEnum) return Enum(value, type, "this setting");
        if (type == typeof(bool)) return Bool(value);
        var item = type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type) ? type.GetGenericArguments()[0] : null;
        if (item is { IsEnum: true }) return new JsonArray(Items(value).Select(v => (JsonNode?)Enum(v, item, "this setting")).ToArray());
        return Literal(value);
    }

    private static int Enum(PyNode value, Type type, string what)
    {
        if (value is PyConst { Kind: PyConstKind.Num }) return Int(value, what);
        if (value is PyName name && CodeNames.Member(type, name.Id) is { } member) return Convert.ToInt32(member, CultureInfo.InvariantCulture);
        throw Refuse(value, $"{what} is one of: {string.Join(", ", System.Enum.GetValues(type).Cast<Enum>().Select(CodeNames.Of))}");
    }

    // ---------------------------------------------------------------- literals

    /// <summary>A Python literal as JSON: "text", 3, 1.5, True, None, [ ], {"key": value}.</summary>
    private JsonNode? Literal(PyNode node, bool names = false)
    {
        switch (node)
        {
            case PyConst { Kind: PyConstKind.Str } text:
                return text.Value;
            case PyConst { Kind: PyConstKind.Num } number:
                return Number(number);
            case PyConst { Kind: PyConstKind.True }:
                return true;
            case PyConst { Kind: PyConstKind.False }:
                return false;
            case PyConst { Kind: PyConstKind.None }:
                return null;
            case PyUnary { Op: "-", Operand: PyConst { Kind: PyConstKind.Num } negative }:
                return Number(negative with { Value = "-" + negative.Value });
            case PyList or PyTuple:
                return new JsonArray(Items(node).Select(i => Literal(i, names)).ToArray());
            case PyDict dict:
                var map = new JsonObject();
                foreach (var (key, value) in dict.Pairs)
                    map[key switch
                    {
                        PyConst { Kind: PyConstKind.Str } k => k.Value,
                        PyConst { Kind: PyConstKind.Num } k => k.Value,
                        PyUnary { Op: "-", Operand: PyConst { Kind: PyConstKind.Num } k } => "-" + k.Value,
                        _ => throw Refuse(key, "a key here is a text or a number"),
                    }] = Literal(value, names);
                return map;
            case PyFString when names:
                return MessageValue(node);
            default:
                if (names) return FormulaNow(node);
                throw Refuse(node, $"a plain value goes here (a text in quotes, a number, True or False), not {Source(node)}");
        }
    }

    private static JsonNode Number(PyConst number)
    {
        var text = number.Value;
        if (long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var whole))
            return whole is >= int.MinValue and <= int.MaxValue ? JsonValue.Create((int)whole) : JsonValue.Create(whole);
        if (decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var exact)) return JsonValue.Create(exact);
        throw new CodeProblemException(number.Line, $"{text} is not a number the game can keep");
    }

    /// <summary>v0.57: settings that hold names (a look's sounds and music, what is behind a card), written bare or in quotes; None there is "none": silence, nothing.</summary>
    private static PyNode NameOrNone(PyNode node) => node switch
    {
        PyName name => new PyConst(PyConstKind.Str, name.Id) { First = name.First, Last = name.Last, Line = name.Line },
        PyConst { Kind: PyConstKind.None } none => none with { Kind = PyConstKind.Str, Value = Appearance.SoundCatalog.None },
        PyDict dict => dict with { Pairs = dict.Pairs.Select(p => p with { Value = NameOrNone(p.Value) }).ToList() },
        _ => node,
    };

    private static PyCall NamesIn(PyCall call, params string[] settings) =>
        call with { Keywords = call.Keywords.Select(k => settings.Contains(k.Name) ? k with { Value = NameOrNone(k.Value) } : k).ToList() };

    private JsonObject Plain(PyCall call, bool keyCase)
    {
        var made = new JsonObject();
        foreach (var (key, value) in call.Keywords) made[keyCase ? CodeNames.Camel(key.TrimEnd('_')) : key] = Literal(value);
        return made;
    }

    private static List<PyNode> Items(PyNode node) => node switch
    {
        PyList list => list.Items,
        PyTuple tuple => tuple.Items,
        _ => throw Refuse(node, "a list in [ ] goes here"),
    };

    private static int Int(PyNode node, string what) => node switch
    {
        PyConst { Kind: PyConstKind.Num } n when int.TryParse(n.Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var i) => i,
        PyUnary { Op: "-", Operand: PyConst { Kind: PyConstKind.Num } n } when int.TryParse(n.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var i) => -i,
        _ => throw Refuse(node, $"{what} is a whole number"),
    };

    private static string Text(PyNode node, string what) => node switch
    {
        PyConst { Kind: PyConstKind.Str } text => text.Value,
        _ => throw Refuse(node, $"{what} is a text in quotes"),
    };

    private static bool Bool(PyNode node) => node switch
    {
        PyConst { Kind: PyConstKind.True } or PyName { Id: "Yes" } => true,
        PyConst { Kind: PyConstKind.False } or PyName { Id: "No" } => false,
        _ => throw Refuse(node, "True or False goes here"),
    };

    private string Source(PyNode node) => _parser.Source(node);

    /// <summary>The object with these keys first (the order the file has them), the rest after.</summary>
    private static JsonObject Ordered(JsonObject made, params string[] first)
    {
        // in place: a value worked out later is found by its holder
        var all = made.ToList();
        made.Clear();
        foreach (var key in first)
            if (all.FirstOrDefault(p => p.Key == key) is { Key: not null } pair)
                made[key] = pair.Value;
        foreach (var (key, value) in all)
            if (!made.ContainsKey(key))
                made[key] = value;
        return made;
    }
}

internal static class CodeReaderExtensions
{
    public static Dictionary<string, TValue> GetValueOrAdd<TValue>(this Dictionary<JsonObject, Dictionary<string, TValue>> map, JsonObject key)
    {
        if (!map.TryGetValue(key, out var inner)) map[key] = inner = new Dictionary<string, TValue>(StringComparer.Ordinal);
        return inner;
    }
}

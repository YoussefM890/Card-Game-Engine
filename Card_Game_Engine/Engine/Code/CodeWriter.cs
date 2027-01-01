using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.CreateGame.Classes;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;
using Card = Card_Game_Engine.Models.CreateGame.Classes.Card;
using GridItem = Card_Game_Engine.Models.CreateGame.Classes.GridItem;

namespace Card_Game_Engine.Engine.Code;

/// <summary>What the writer leaves out (v0.54).</summary>
public sealed record CodeWriteOptions
{
    /// <summary>The game's own pictures (card art as data, often large): left out when the AI changes a game, which keeps them.</summary>
    public bool Pictures { get; init; } = true;

    /// <summary>
    /// Every player, side, variable, table, function and button says its id, also where its place gives it: for
    /// laying a change over the game (<see cref="CodeChanges"/>), so taking one out moves no other's id.
    /// </summary>
    public bool AllIds { get; init; }

    /// <summary>Ways to play left out (a change is laid over the game alone).</summary>
    public bool WaysToPlay { get; init; } = true;

    /// <summary>
    /// v0.54 on v0.53: the warnings the maker marked as safe (safeChecks), as marked_safe([...]). Left out of what the AI
    /// is shown: they are the maker's own, and an answer laid over the game keeps the game's (<see cref="CodeChanges"/>).
    /// </summary>
    public bool SafeMarks { get; init; } = true;
}

/// <summary>
/// v0.54 (Create with AI writes code): any game file the engine can import, written as Python-looking code that
/// the engine reads back with <see cref="CodeReader"/> (it never runs it). Total: what has no nice form gets a
/// plain one (formula("..."), step(id, {...}), extra("part", {...})), never an error. The order: game, look,
/// sides and players, board and cells, card columns, deck, hand moves, variables, tables, functions, buttons,
/// rules, checks, pictures, files, ways to play, other parts.
/// Names come from the engine (<see cref="CodeNames"/>: the catalog, the classes' property names in snake_case)
/// and the game (<see cref="GameNames"/>); a property is left out when it has its class's default.
/// </summary>
public sealed partial class CodeWriter
{
    internal static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>What a game says about itself for people (the AI writes them in blocks of their own, not in the code).</summary>
    internal static readonly string[] Words = { "description", "howToPlay" };

    private readonly JsonObject _file;
    private readonly CreateGame _game;
    private readonly GameNames _names;
    private readonly CodeValues _values;
    private readonly CodeWriteOptions _options;
    private readonly StringBuilder _out = new();
    private readonly List<VariableDefinition> _variables;

    /// <summary>Writes a game file (JSON) as code.</summary>
    public static string Write(string json, CodeWriteOptions? options = null) =>
        Write(JsonNode.Parse(json) as JsonObject ?? throw new JsonException("A game file is a JSON object."), options);

    /// <summary>Writes a game file as code. Throws JsonException only when the engine cannot import the file either.</summary>
    public static string Write(JsonObject file, CodeWriteOptions? options = null)
    {
        var game = file.Deserialize<CreateGame>(Web) ?? throw new JsonException("The game file is empty.");
        var canonical = (JsonObject)JsonSerializer.SerializeToNode(game, Web)!;
        var known = canonical.Select(p => p.Key).Except(Words).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var extras = file.Where(p => !known.Contains(p.Key)).Select(p => (p.Key, p.Value?.DeepClone())).ToList();
        return new CodeWriter(canonical, game, options ?? new()).Print(extras);
    }

    private CodeWriter(JsonObject canonical, CreateGame game, CodeWriteOptions options)
    {
        (_file, _game, _options) = (canonical, game, options);
        _variables = game.Variables ?? new();
        _names = new GameNames(game, PrintedSquares(game));
        _values = new CodeValues(_file, _names);
        _values.Walk();
    }

    // ---------------------------------------------------------------- the file

    private string Print(List<(string Key, JsonNode? Value)> extras)
    {
        GameLine();
        LookLine();
        Teams();
        Players();
        Board();
        CardColumns();
        Deck();
        HandMoves();
        Variables();
        Timers();
        OnTheCards();
        Tables();
        Functions();
        Buttons();
        Rules();
        Checks();
        SafeMarks();
        Pictures();
        Files();
        Effects();
        WaysToPlay();
        foreach (var (key, value) in extras)
        {
            Blank();
            Line($"extra({Str(key)}, {Literal(value)})");
        }

        return _out.ToString();
    }

    private void Line(string text)
    {
        _out.Append(text).Append('\n');
        _newlines += 1 + text.Count(c => c == '\n');
    }

    private int _newlines;

    /// <summary>Where each part of the game starts in the code (its JSON pointer: /rules/3, /grid/14...), for telling a checker message's line.</summary>
    private readonly Dictionary<string, int> _lines = new(StringComparer.Ordinal);

    private void Mark(string at) => _lines[at] = _newlines + 1;

    /// <summary>Writes a game as code, with the line each part of the game starts on (by JSON pointer).</summary>
    public static (string Code, IReadOnlyDictionary<string, int> Lines) WriteWithLines(JsonObject file, CodeWriteOptions? options = null)
    {
        var game = file.Deserialize<CreateGame>(Web) ?? throw new JsonException("The game file is empty.");
        var canonical = (JsonObject)JsonSerializer.SerializeToNode(game, Web)!;
        var known = canonical.Select(p => p.Key).Except(Words).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var extras = file.Where(p => !known.Contains(p.Key)).Select(p => (p.Key, p.Value?.DeepClone())).ToList();
        var writer = new CodeWriter(canonical, game, options ?? new());
        var code = writer.Print(extras);
        return (code, writer._lines);
    }

    /// <summary>The line of the part a JSON pointer is in (the longest part that holds it), or null.</summary>
    public static int? LineOf(IReadOnlyDictionary<string, int> lines, string? at)
    {
        if (string.IsNullOrEmpty(at)) return null;
        var path = at;
        while (path.Length > 0)
        {
            if (lines.TryGetValue(path, out var line)) return line;
            var cut = path.LastIndexOf('/');
            if (cut <= 0) break;
            path = path[..cut];
        }

        return null;
    }

    private void Blank()
    {
        if (_out.Length > 0 && !_out.ToString().EndsWith("\n\n", StringComparison.Ordinal))
        {
            _out.Append('\n');
            _newlines++;
        }
    }

    private void Section(string title)
    {
        Blank();
        Line($"# ---- {title}");
    }

    private void GameLine()
    {
        var args = new List<string> { Str(_game.Name ?? "") };
        if (_game.AllowUndo) args.Add("allow_undo=True");
        if (_game.BotGoal is { Count: > 0 } goal)
        {
            // Python in quotes: the names it reads are made below this line
            var lines = goal.Select(line => _values.Python(line) is { } python ? Str(python) : Fallback("formula", line)).ToList();
            args.Add($"bot_goal={(lines.Count == 1 ? lines[0] : $"[{string.Join(", ", lines)}]")}");
        }

        if (_game.PlayersChooseSeats) args.Add("players_choose_seats=True");
        if (_game.VariantsLabel != null) args.Add($"variants_label={Str(_game.VariantsLabel)}");
        if (_game.BaseName != null) args.Add($"base_name={Str(_game.BaseName)}");
        // v0.63: the list also holds what the maker switched on for the builder alone (timers, keys...): that says nothing of the game
        var modules = (_game.Modules ?? new()).Where(key => EngineModules.All.Any(m => m.Key.Equals(key, StringComparison.OrdinalIgnoreCase))).ToList();
        if (!SameSet(modules, ImpliedModules())) args.Add($"modules=[{string.Join(", ", modules.Select(Str))}]");
        if (_file["name"] is null) args[0] = "None";
        Line($"game({string.Join(", ", args)})");
    }

    /// <summary>The modules a game's code says it uses (the reader switches them on): variables, sides, hand moves.</summary>
    internal static List<string> Implied(bool variables, bool teams, bool handMoves)
    {
        var modules = new List<string>();
        if (variables) modules.Add(Modules.Variables);
        if (teams) modules.Add(Modules.Teams);
        if (handMoves) modules.Add(Modules.Permissions);
        return modules;
    }

    private List<string> ImpliedModules() =>
        Implied(_variables.Count > 0, CreatorTeams.Count > 0, _game.Permissions != null);

    private bool Has(string module) => (_game.Modules ?? new()).Contains(module, StringComparer.OrdinalIgnoreCase);

    private static bool SameSet(IEnumerable<string> a, IEnumerable<string> b) =>
        a.Select(x => x.ToLowerInvariant()).ToHashSet().SetEquals(b.Select(x => x.ToLowerInvariant()));

    private void LookLine()
    {
        if (_file["appearance"] is not JsonObject look) return;
        var args = Keywords(look, typeof(Appearance.GameAppearance), "/appearance");
        if (args.Count > 0) Line($"look({string.Join(", ", args)})");
    }

    // ---------------------------------------------------------------- players and sides

    private List<Team> CreatorTeams => (_game.Teams ?? new()).Where(t => !t.Solo).ToList();

    private void Teams()
    {
        if (_file["teams"] is not JsonArray teams || CreatorTeams.Count == 0) return; // printed with the module off too: the checker reads them
        Section("Sides");
        var position = 0;
        foreach (var (team, i) in Indexed(teams))
        {
            var id = Int(team["id"]) ?? 0;
            if (Bool(team["solo"])) continue;
            position++;
            var name = _names.Teams.GetValueOrDefault(id) ?? GameNames.Identifier(Text(team["name"]) ?? "Team");
            var args = new List<string>();
            if (!GameNames.Derivable(Text(team["name"]) ?? "", name)) args.Add($"name={Str(Text(team["name"]) ?? "")}");
            if (id != position || _options.AllIds) args.Add($"id={id}");
            args.AddRange(Keywords(team, typeof(Team), $"/teams/{i}", "id", "name"));
            Mark($"/teams/{i}");
            Line($"{name} = Team({string.Join(", ", args)})");
        }
    }

    private void Players()
    {
        if (_file["players"] is not JsonArray players || players.Count == 0) return;
        Section("Players");
        foreach (var (player, i) in Indexed(players))
        {
            Mark($"/players/{i}");
            var id = Int(player["id"]) ?? 0;
            var role = Text(player["role"]) ?? "";
            var name = _names.Players.GetValueOrDefault(id) ?? GameNames.Identifier(role);
            var args = new List<string>();
            if (Text(player["description"]) is { Length: > 0 } description) args.Add(Str(description));
            if (!GameNames.Derivable(role, name)) args.Add($"name={Str(role)}");
            if (Int(player["perspective"]) is { } sits && sits != (int)PerspectiveEnum.Bottom)
                args.Add($"sits={Member(typeof(PerspectiveEnum), sits)}");
            if (Int(player["teamId"]) is { } team && team != id)
                args.Add($"team={_names.Teams.GetValueOrDefault(team) ?? team.ToString(CultureInfo.InvariantCulture)}");
            else if (player["teamId"] is null) args.Add("team=None"); // no side at all; the builder writes the seat's own id
            if (id != -(i + 1) || _options.AllIds) args.Add($"id={id}");
            args.AddRange(Keywords(player, typeof(Player), $"/players/{i}", "id", "role", "description", "perspective", "teamId"));
            Line($"{name} = Player({string.Join(", ", args)})");
        }
    }

    // ---------------------------------------------------------------- the board

    /// <summary>The squares that are cells: not Not used and not under another cell's area, in order.</summary>
    internal static List<int> CellSquares(CreateGame game)
    {
        var width = Math.Max(game.Width, 1);
        var covered = new HashSet<int>();
        foreach (var (id, item) in game.Grid ?? new())
            if (item.MergeTo is { } last && last > id && !item.Unused)
                for (var r = id / width; r <= last / width; r++)
                for (var c = id % width; c <= last % width; c++)
                    if (r * width + c != id)
                        covered.Add(r * width + c);

        return Enumerable.Range(0, Math.Max(game.Width * game.Height, 0))
            .Where(n => !covered.Contains(n) && game.Grid?.GetValueOrDefault(n) is not { Unused: true })
            .ToList();
    }

    /// <summary>
    /// The squares the code lists: the cells, then the squares that are not cells but carry settings (Not used with a
    /// label, under another cell's area, a broken area): the file is the truth, and the checker speaks about them.
    /// The cells come first, so their names never depend on such a square.
    /// </summary>
    internal static List<int> PrintedSquares(CreateGame game)
    {
        var cells = CellSquares(game);
        var taken = cells.ToHashSet();
        var size = game.Width * game.Height;
        var others = (game.Grid ?? new()).Where(p => !taken.Contains(p.Key) && p.Key >= 0 && (p.Key >= size || HasSettings(p.Value))) // off the board too: the checker speaks
            .Select(p => p.Key).OrderBy(n => n);
        return cells.Concat(others).ToList();
    }

    /// <summary>A grid entry that says more than "not used": a cell's label or area on it.</summary>
    private static bool HasSettings(GridItem item) =>
        !item.Unused || !string.IsNullOrEmpty(item.Label) || item.MergeTo != null || !string.IsNullOrEmpty(item.Name); // who sees a square not used is no matter

    private void Board()
    {
        Section("Board: one line per cell (row and column count from 1)");
        var args = new List<string> { $"rows={_game.Height}", $"columns={_game.Width}" };
        if (_file["board"] is JsonObject board)
        {
            // (a file that leaves it out fills the table)
            args.Add($"fill={(board["fill"] == null || Bool(board["fill"]) ? "True" : "False")}");
            args.AddRange(Keywords(board, typeof(Appearance.BoardSettings), "/board", "fill"));
        }

        Line($"board({string.Join(", ", args)})");
        var width = Math.Max(_game.Width, 1);
        var grid = _file["grid"] as JsonObject ?? new JsonObject();
        foreach (var number in PrintedSquares(_game).OrderBy(n => n))
        {
            Mark($"/grid/{number}");
            var args2 = new List<string> { $"row={number / width + 1}", $"column={number % width + 1}" };
            var item = _game.Grid.GetValueOrDefault(number);
            var entry = grid[number.ToString(CultureInfo.InvariantCulture)] as JsonObject;
            var area = item?.MergeTo is { } last && last > number && last % width >= number % width;
            if (area)
            {
                var last2 = item!.MergeTo!.Value;
                if (last2 % width > number % width) args2.Add($"wide={last2 % width - number % width + 1}");
                if (last2 / width > number / width) args2.Add($"tall={last2 / width - number / width + 1}");
            }

            if (item?.Label is { } label) args2.Add($"label={Str(label)}");
            if (item is { VisibilitySet: true }) args2.Add($"sees={Sees(item, number)}");
            if (entry != null)
                args2.AddRange(Keywords(entry, typeof(GridItem), $"/grid/{number}", area
                    ? new[] { "id", "visibility", "visibleTo", "visibleToTeams", "label", "mergeTo", "name" }
                    : new[] { "id", "visibility", "visibleTo", "visibleToTeams", "label", "name" })); // a broken area keeps its merge_to
            Line($"{_names.Cells[number]} = Cell({string.Join(", ", args2)})");
        }
    }

    private string Sees(GridItem item, int number) => item.Visibility switch
    {
        GridItemVisibility.Visible => "everyone",
        GridItemVisibility.Hidden => "nobody",
        GridItemVisibility.Specific => "[" + string.Join(", ",
            new[] { _values.Code.GetValueOrDefault($"/grid/{number}/visibleTo"), _values.Code.GetValueOrDefault($"/grid/{number}/visibleToTeams") }
                .Where(c => c is { Length: > 2 }).Select(c => c![1..^1])) + "]",
        var other => ((int)other).ToString(CultureInfo.InvariantCulture),
    };

    // ---------------------------------------------------------------- the cards

    private void CardColumns()
    {
        if (_file["cardColumns"] is not JsonObject columns) return;
        var args = new List<string>();
        foreach (var (key, value) in columns)
        {
            if (value is null) continue;
            if (value is not JsonObject column)
            {
                args.Add($"{CodeNames.Snake(key)}={Literal(value)}");
                continue;
            }

            var parts = new List<string>();
            if (Text(column["name"]) is { } name) parts.Add(Str(name));
            foreach (var (property, inner) in column)
            {
                if (property == "name" || inner is null || (inner is JsonValue v && v.GetValueKind() == JsonValueKind.False)) continue;
                parts.Add(property switch
                {
                    "options" when inner is JsonArray options => $"options=[{string.Join(", ", options.Select((o, i) => OptionCode(o as JsonObject, i, key)))}]",
                    "initialValue" => $"start={_values.FormulaCode(Text(inner) ?? inner.ToJsonString())}",
                    "exceptions" when inner is JsonArray exceptions => $"exceptions={Exceptions(exceptions, null)}",
                    _ => $"{CodeNames.Safe(CodeNames.Snake(property))}={Literal(inner)}",
                });
            }

            args.Add($"{CodeNames.Snake(key)}=Column({string.Join(", ", parts)})");
        }

        Section("The cards' own columns");
        Line($"card_columns({string.Join(", ", args)})");
    }

    private void Deck()
    {
        Section("Deck");
        var start = _values.Code.GetValueOrDefault("/startingPosition") ?? _game.StartingPosition.ToString(CultureInfo.InvariantCulture);
        var cards = _game.StartingDeck;
        var columns = new CardColumns(_game.CardColumns);
        if (ShortDeck(cards, columns) is { } shortArgs)
        {
            shortArgs.Add($"starts_at={start}");
            Line($"deck = standard_52({string.Join(", ", shortArgs)})");
            return;
        }

        var lines = new List<string>();
        var deck = _file["startingDeck"] as JsonArray ?? new JsonArray();
        for (var i = 0; i < deck.Count;)
        {
            var same = 1;
            while (i + same < deck.Count && JsonNode.DeepEquals(deck[i], deck[i + same])) same++;
            lines.Add("    " + CardCode(deck[i] as JsonObject, columns, same) + ",");
            i += same;
        }

        Line(lines.Count == 0 ? $"deck = Deck([], starts_at={start})" : "deck = Deck([");
        if (lines.Count == 0) return;
        foreach (var line in lines) Line(line);
        Line($"], starts_at={start})");
    }

    /// <summary>The standard deck as the builder makes it: suit by suit, Ace to King, copies after each other, then the jokers.</summary>
    /// <summary>
    /// The usual deck as the builder makes it (each copy suit by suit, Ace to King, jokers last), limited to some
    /// ranks and suits: standard_52(without=[8, 9, 10]) is the 40-card deck.
    /// </summary>
    internal static List<Card> Standard(int copies, int jokers, IReadOnlyCollection<int>? ranks = null, IReadOnlyCollection<int>? suits = null)
    {
        var cards = new List<Card>();
        for (var copy = 0; copy < copies; copy++)
        for (var suit = 1; suit <= 4; suit++)
        for (var value = 1; value <= 13; value++)
            if ((ranks == null || ranks.Contains(value)) && (suits == null || suits.Contains(suit)))
                cards.Add(new Card(value, suit));
        for (var j = 0; j < jokers; j++) cards.Add(new Card(14, 5));
        return cards;
    }

    /// <summary>The face a card has when it shows the game's picture named after it (ace-hearts): faces="rank-suit".</summary>
    internal static string NamedFace(Card card, CardColumns columns)
    {
        static string Slug(string? text) => string.Join("-", (text ?? "").Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        string? Name(VariableDefinition? column, int id) => column?.Options.FirstOrDefault(o => o.Id == id)?.Name;
        return "pic:" + Slug(Name(columns.Rank, card.Value)) + "-" + Slug(Name(columns.Suit, card.Suit));
    }

    internal static readonly string[] RankWords = { "", "Ace", "", "", "", "", "", "", "", "", "", "Jack", "Queen", "King" };
    internal static readonly string[] SuitWords = { "", "Hearts", "Diamonds", "Clubs", "Spades" };

    /// <summary>
    /// standard_52's settings when the deck is exactly the usual one or part of it (plain cards in the builder's order;
    /// faces none, all named after their card, or not shown because the AI sees no pictures). Null: the card list.
    /// </summary>
    private List<string>? ShortDeck(List<Card> cards, CardColumns columns)
    {
        if (cards.Count == 0) return null;
        var jokers = cards.Count(c => c.Value == 14 && c.Suit == 5);
        var plain = cards.Where(c => !(c.Value == 14 && c.Suit == 5)).ToList();
        if (plain.Count == 0 || plain.Any(c => c.Value is < 1 or > 13 || c.Suit is < 1 or > 4)) return null;
        var ranks = plain.Select(c => c.Value).Distinct().OrderBy(v => v).ToList();
        var suits = plain.Select(c => c.Suit).Distinct().OrderBy(v => v).ToList();
        if (plain.Count % (ranks.Count * suits.Count) != 0) return null;
        var copies = plain.Count / (ranks.Count * suits.Count);
        var wanted = Standard(copies, jokers, ranks, suits);
        if (wanted.Count != cards.Count || wanted.Zip(cards).Any(p => p.First.Value != p.Second.Value || p.First.Suit != p.Second.Suit ||
                                                                       p.Second.Name != null || p.Second.Values != null || p.Second.Behind != null || p.Second.ShowName != null))
            return null;

        var named = false;
        if (_options.Pictures && cards.Any(c => c.Face != null))
        {
            // every card shows the picture named after it, the jokers none
            if (cards.Any(c => c.Face != (c.Value == 14 && c.Suit == 5 ? null : NamedFace(c, columns)))) return null;
            named = true;
        }

        string Rank(int value) => RankWords[value].Length > 0 ? RankWords[value] : value.ToString(CultureInfo.InvariantCulture);
        var args = new List<string>();
        if (ranks.Count < 13)
        {
            var missing = Enumerable.Range(1, 13).Except(ranks).ToList();
            args.Add(missing.Count <= ranks.Count ? $"without=[{string.Join(", ", missing.Select(Rank))}]" : $"ranks=[{string.Join(", ", ranks.Select(Rank))}]");
        }

        if (suits.Count < 4) args.Add($"suits=[{string.Join(", ", suits.Select(s => SuitWords[s]))}]");
        if (copies != 1) args.Add($"copies={copies}");
        if (jokers != 0) args.Add($"jokers={jokers}");
        if (named) args.Add("faces=\"rank-suit\"");
        return args;
    }

    private string CardCode(JsonObject? card, CardColumns columns, int copies)
    {
        if (card == null) return "None";
        string Choice(VariableDefinition? column, int id)
        {
            var option = column?.Options.FirstOrDefault(o => o.Id == id);
            return option != null && column!.Options.Count(o => string.Equals(o.Name, option.Name, StringComparison.OrdinalIgnoreCase)) == 1
                ? Str(option.Name)
                : id.ToString(CultureInfo.InvariantCulture);
        }

        var args = new List<string> { Choice(columns.Rank, Int(card["value"]) ?? 0), Choice(columns.Suit, Int(card["suit"]) ?? 0) };
        foreach (var (key, value) in card)
        {
            if (key is "value" or "suit" || value is null) continue;
            if (key == "face" && !_options.Pictures) continue; // a card's picture: not shown when pictures are not
            if (key == "values" && value is JsonObject values)
            {
                args.Add("values={" + string.Join(", ", values.Select(v =>
                    (int.TryParse(v.Key, out var id) && _variables.FirstOrDefault(x => x.Id == id) is { } variable ? Str(variable.Name) : Str(v.Key)) +
                    ": " + Literal(v.Value))) + "}");
                continue;
            }

            args.Add($"{CodeNames.Safe(CodeNames.Snake(key))}={Literal(value)}");
        }

        if (copies > 1) args.Add($"copies={copies}");
        return $"Card({string.Join(", ", args)})";
    }

    // ---------------------------------------------------------------- hand moves

    private void HandMoves()
    {
        if (_file["permissions"] is not JsonObject permissions) return; // printed with the module off too: the checker reads them
        Section("Who may move cards by hand");
        var deny = Bool(permissions["denyByDefault"]);
        var entries = permissions["entries"] as JsonArray ?? new JsonArray();
        if (entries.Count == 0)
        {
            Line($"hand_moves = {(deny ? "nobody" : "everyone")}");
            return;
        }

        Line(deny ? "hand_moves = [" : "hand_moves = Moves([");
        foreach (var (entry, i) in Indexed(entries))
        {
            var at = $"/permissions/entries/{i}";
            var effect = Int(entry["effect"]) ?? 1;
            var args = new List<string> { Member(typeof(Permissions.PermissionEffectEnum), effect) };
            args.AddRange(Keywords(entry, typeof(Permissions.MovePermission), at, "effect"));
            Line($"    Move({string.Join(", ", args)}),");
        }

        Line(deny ? "]" : "], deny_by_default=False)");
    }

    // ---------------------------------------------------------------- variables

    private void Variables()
    {
        if (_file["variables"] is not JsonArray variables || variables.Count == 0) return;
        Section("Variables (each on its owner: game, player, team or card)");
        foreach (var (variable, i) in Indexed(variables))
        {
            Mark($"/variables/{i}");
            Line($"{Owned(variable)} = {VariableCode(variable, i)}");
        }
    }

    /// <summary>v0.55: a line for each value drawn on the cards: on_card(this.Health, look=liquid, at=bottom_right).</summary>
    private void OnTheCards()
    {
        if (_file["cardShows"] is not JsonArray { Count: > 0 } shows) return;
        Section("Values on the cards");
        foreach (var (show, i) in Indexed(shows))
        {
            var at = $"/cardShows/{i}";
            Mark(at);
            string? Said(string key) => Text(show[key]) is { Length: > 0 } text ? text : null;
            var args = new List<string>();
            // (v0.59: a state may have no value, only while what is true it is there)
            if (Said("value") != null || !CardShowNames.IsState(Said("look"))) args.Add(_values.Code.GetValueOrDefault($"{at}/value") ?? Str(Text(show["value"]) ?? ""));
            if (Said("name") is { } name) args.Add($"name={Str(name)}");
            foreach (var key in new[] { "look", "at" })
                if (Said(key) is { } said) args.Add($"{key}={ShowName(key, said)}");
            if (Int(show["id"]) is { } id && (id != i + 1 || _options.AllIds)) args.Add($"id={id}");
            foreach (var (key, value) in show)
            {
                if (key is "id" or "value" or "name" or "look" or "at" || value is null) continue;
                var code = key switch
                {
                    "when" when string.Equals(Text(value)?.Trim(), CardShow.WhenNotNormal, StringComparison.OrdinalIgnoreCase) => CardShowNames.InCode(CardShow.WhenNotNormal),
                    "down" or "up" when value is JsonArray effects => $"[{string.Join(", ", effects.Select(e => ShowName(key, Text(e) ?? "")))}]",
                    "colors" when value is JsonArray { Count: 3 } colors && colors.All(c => Text(c) != null && Text(c) == Text(colors[0])) => Str(Text(colors[0])!),
                    _ when CardShowNames.Takes(key) && Text(value) is { } text => text.Length == 0 ? null : ShowName(key, text),
                    _ when Text(value) is "" => null,
                    _ => _values.Code.GetValueOrDefault($"{at}/{key}") ?? Literal(value),
                };
                if (code != null) args.Add($"{CodeNames.Snake(key)}={code}");
            }

            Line($"on_card({string.Join(", ", args)})");
        }
    }

    /// <summary>A look, a place, an effect: a word where the engine knows it, a text in quotes else.</summary>
    private static string ShowName(string setting, string name) => CardShowNames.Of(setting).Contains(name) ? CardShowNames.InCode(name) : Str(name);

    /// <summary>A variable on its owner: game.Phase, player.Score ("Cards up" is game.Cards_up, with name="Cards up" where it is made).</summary>
    internal static string Owned(VariableDefinition variable) =>
        $"{CodeNames.Of(variable.Scope)}.{GameNames.Identifier(variable.Name)}";

    private static string Owned(JsonObject variable) =>
        $"{CodeNames.Of((VariableScopeEnum)(Int(variable["scope"]) ?? 0))}.{GameNames.Identifier(Text(variable["name"]) ?? "")}";

    internal static readonly Dictionary<VariableTypeEnum, string> TypeNames = new()
    {
        [VariableTypeEnum.Number] = "Number",
        [VariableTypeEnum.Boolean] = "YesNo",
        [VariableTypeEnum.Enum] = "Choice",
        [VariableTypeEnum.Player] = "Player",
        [VariableTypeEnum.PlayerList] = "PlayerList",
        [VariableTypeEnum.Cards] = "Cards",
        [VariableTypeEnum.Cell] = "Cell",
    };

    private string VariableCode(JsonObject variable, int index)
    {
        var at = $"/variables/{index}";
        var type = (VariableTypeEnum)(Int(variable["type"]) ?? 0);
        var args = new List<string>();
        var options = variable["options"] as JsonArray ?? new JsonArray();
        var initial = Text(variable["initialValue"]);
        if (type == VariableTypeEnum.Enum)
        {
            args.AddRange(options.Select((o, i) => OptionCode(o as JsonObject, i)));
            if (!string.IsNullOrEmpty(initial))
            {
                var definition = variable.Deserialize<VariableDefinition>(Web)!;
                var byNumber = definition.Options.FirstOrDefault(o => o.Id.ToString(CultureInfo.InvariantCulture) == initial.Trim());
                var option = (definition.Scope != VariableScopeEnum.Card ? byNumber : null) // (as VariableValues.Start reads it)
                             ?? definition.Options.FirstOrDefault(o => string.Equals(o.Name, initial.Trim(), StringComparison.OrdinalIgnoreCase))
                             ?? byNumber;
                // (v0.61: one worked out when the game starts: list("Red", "Blue").random)
                if (option == null && StartValues.IsFormula(definition, _game.Players ?? new())) args.Add($"start={_values.FormulaCode(initial)}");
                else args.Add($"start={((option ?? definition.Options.FirstOrDefault()) is { } first ? Str(first.Name) : Str(initial))}");
            }
        }
        else if (initial != null)
        {
            args.Add(type is VariableTypeEnum.Player or VariableTypeEnum.PlayerList ? PlayersValue(initial, type == VariableTypeEnum.PlayerList)
                : _values.Code.GetValueOrDefault($"{at}/initialValue") ?? Literal(variable["initialValue"]));
        }
        else if (variable["initialValue"] is JsonValue other)
        {
            args.Add(Literal(other));
        }

        var name = Text(variable["name"]) ?? "";
        if (GameNames.Identifier(name) != name) args.Add($"name={Str(name)}"); // a variable's name is its identifier, else it says its own
        if (Int(variable["id"]) is { } id && (id != index + 1 || _options.AllIds)) args.Add($"id={id}");
        if (variable["visibility"] is JsonObject visibility && SeenBy(visibility) is { } seen) args.Add($"seen_by={seen}");
        if (variable["exceptions"] is JsonArray { Count: > 0 } exceptions) args.Add($"exceptions={Exceptions(exceptions, at)}");
        args.AddRange(Keywords(variable, typeof(VariableDefinition), at, "id", "name", "type", "scope", "initialValue", "options", "visibility", "exceptions"));
        return $"{TypeNames.GetValueOrDefault(type, "Number")}({string.Join(", ", args)})";
    }

    private string PlayersValue(string text, bool list)
    {
        var parts = Names.GameWalker.Parts(text).Select(p => p.Part.Trim()).Where(p => p.Length > 0).Select(part =>
            int.TryParse(part, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var id) && _names.Players.TryGetValue(id, out var name) ? name
            : _game.Players.FirstOrDefault(p => string.Equals(p.Role.Trim(), part, StringComparison.OrdinalIgnoreCase)) is { } player ? _names.Players[player.Id]
            : null).ToList();
        if (parts.Any(p => p == null)) return parts.Count == 1 && Expression.LooksLikeFormula(text) ? _values.FormulaCode(text) : Str(text); // (v0.61: a starting value worked out)
        return list ? "[" + string.Join(", ", parts) + "]" : parts.Count == 1 ? parts[0]! : Str(text);
    }

    /// <param name="cardColumn">rank, suit or color when it is a choice of that card column (its ids: CardBuiltIns.ChoiceId)</param>
    private string OptionCode(JsonObject? option, int index, string? cardColumn = null)
    {
        if (option == null) return "None";
        var name = Text(option["name"]) ?? "";
        var args = new List<string> { Str(name) };
        if (Int(option["id"]) is { } id && id != (cardColumn == null ? index + 1 : CardBuiltIns.ChoiceId(cardColumn, name, index))) args.Add($"id={id}");
        foreach (var (key, value) in option)
        {
            if (key is "id" or "name" || value is null || (value is JsonValue v && v.GetValueKind() == JsonValueKind.False)) continue;
            args.Add(key == "formula" && Text(value) is { } formula
                ? $"formula={_values.FormulaCode(formula)}"
                : $"{CodeNames.Safe(CodeNames.Snake(key))}={Literal(value)}");
        }

        return args.Count == 1 ? args[0] : $"Option({string.Join(", ", args)})";
    }

    private string Exceptions(JsonArray exceptions, string? at)
    {
        var pairs = exceptions.Select((e, i) =>
        {
            var exception = e as JsonObject ?? new JsonObject();
            string Part(string key) => at != null && _values.Code.TryGetValue($"{at}/exceptions/{i}/{key}", out var code)
                ? code
                : Text(exception[key]) is { } text ? _values.FormulaCode(text) : Literal(exception[key]);
            return $"{Part("when")}: {Part("value")}";
        });
        return "{" + string.Join(", ", pairs) + "}";
    }

    /// <summary>Who sees a variable: left out for everyone (the default), nobody, or a list of who.</summary>
    private string? SeenBy(JsonObject visibility)
    {
        var audiences = (visibility["audiences"] as JsonArray ?? new JsonArray()).Select(Int).ToList();
        var players = (visibility["playerIds"] as JsonArray ?? new JsonArray()).Select(Int).ToList();
        var teams = (visibility["teamIds"] as JsonArray ?? new JsonArray()).Select(Int).ToList();
        if (audiences.Count == 1 && audiences[0] == (int)AudienceEnum.All && players.Count == 0 && teams.Count == 0) return null;
        if (audiences.Count == 0 && players.Count == 0 && teams.Count == 0) return "nobody";

        var consistent = audiences.All(a => a != null) && players.All(p => p is { } id && _names.Players.ContainsKey(id)) &&
                         teams.All(t => t is { } id && _names.Teams.ContainsKey(id)) &&
                         audiences.Contains((int)AudienceEnum.SpecificPlayers) == players.Count > 0 &&
                         audiences.Contains((int)AudienceEnum.SpecificTeams) == teams.Count > 0 &&
                         audiences.Distinct().Count() == audiences.Count &&
                         audiences.Where(a => a is not ((int)AudienceEnum.SpecificPlayers or (int)AudienceEnum.SpecificTeams))
                             .SequenceEqual(audiences.Where(a => a is not ((int)AudienceEnum.SpecificPlayers or (int)AudienceEnum.SpecificTeams)).OrderBy(a => a));
        if (!consistent)
            return $"Visibility({string.Join(", ", Keywords(visibility, typeof(Visibility), null, includeDefaults: true))})";

        var who = audiences.Where(a => a is not ((int)AudienceEnum.SpecificPlayers or (int)AudienceEnum.SpecificTeams))
            .Select(a => a == (int)AudienceEnum.All ? "everyone" : Member(typeof(AudienceEnum), a!.Value))
            .Concat(players.Select(p => _names.Players[p!.Value]))
            .Concat(teams.Select(t => _names.Teams[t!.Value])).ToList();
        return who.Count == 1 && (audiences.Count == 1 || players.Count + teams.Count == 0) && !(players.Count + teams.Count == 1)
            ? who[0]
            : "[" + string.Join(", ", who) + "]";
    }

    // ---------------------------------------------------------------- tables and functions

    private void Tables()
    {
        if (_file["tables"] is not JsonArray tables || tables.Count == 0) return;
        Section("Tables");
        foreach (var (table, t) in Indexed(tables))
        {
            var at = $"/tables/{t}";
            Mark(at);
            var name = Text(table["name"]) ?? "";
            var identifier = _names.Tables.GetValueOrDefault(name.Trim()) ?? GameNames.Identifier(name);
            var args = new List<string>();
            if (identifier != name.Trim()) args.Add($"name={Str(name)}");
            if (table["key"] is JsonValue key) args.Add($"key={Literal(key)}");
            var columns = table["columns"] as JsonArray ?? new JsonArray();
            args.Add("columns={" + string.Join(", ", Indexed(columns).Select(c =>
            {
                var (column, i) = c;
                var parts = new List<string> { Str(Text(column["type"]) ?? "number") };
                foreach (var (property, value) in column)
                {
                    if (property is "name" or "type" || value is null || (value is JsonValue v && v.GetValueKind() == JsonValueKind.False)) continue;
                    parts.Add(_values.Code.TryGetValue($"{at}/columns/{i}/{property}", out var code)
                        ? $"{CodeNames.Safe(CodeNames.Snake(property))}={code}"
                        : $"{CodeNames.Safe(CodeNames.Snake(property))}={Literal(value)}");
                }

                return $"{Str(Text(column["name"]) ?? "")}: {(parts.Count == 1 ? parts[0] : $"Column({string.Join(", ", parts)})")}";
            })) + "}");
            if (Int(table["id"]) is { } id && (id != t + 1 || _options.AllIds)) args.Add($"id={id}");
            args.AddRange(Keywords(table, typeof(Engine.Tables.GameTable), at, "id", "name", "key", "columns", "rows"));
            var rows = table["rows"] as JsonArray ?? new JsonArray();
            Line($"{identifier} = Table({string.Join(", ", args)}, rows=[");
            foreach (var (row, r) in Indexed(rows))
            {
                var cells = row.Where(p => !(p.Key == "id" && Int(p.Value) == r + 1)).Select(p =>
                    $"{Str(p.Key)}: {(_values.Code.TryGetValue($"{at}/rows/{r}/{Names.GameWalker.Escape(p.Key)}", out var code) ? code : Literal(p.Value))}");
                Line($"    {{{string.Join(", ", cells)}}},");
            }

            Line("])");
        }
    }

    private void Functions()
    {
        if (_file["functions"] is not JsonArray functions || functions.Count == 0) return;
        Section("The game's own functions (a question asked in formulas: it never changes the game)");
        foreach (var (function, f) in Indexed(functions))
        {
            var at = $"/functions/{f}";
            var extras = new List<string>();
            if (Int(function["id"]) is { } id && (id != f + 1 || _options.AllIds)) extras.Add($"id={id}");
            extras.AddRange(Keywords(function, typeof(Expressions.GameFunction), at, "id", "name", "description", "inputs", "with", "formula"));
            Mark(at);
            if (extras.Count > 0) Line($"@function({string.Join(", ", extras)})");
            var inputs = (function["inputs"] as JsonArray ?? new JsonArray()).OfType<JsonObject>()
                .Select(i => $"{CodeNames.Safe((Text(i["name"]) ?? "x").Trim())}: {TypeCode(Text(i["type"]) ?? "number")}");
            Line($"def {CodeNames.Safe((Text(function["name"]) ?? "f").Trim())}({string.Join(", ", inputs)}):");
            if (Text(function["description"]) is { Length: > 0 } description) Line($"    {Str(description)}");
            foreach (var (with, w) in Indexed(function["with"]))
                Line($"    {CodeNames.Safe((Text(with["name"]) ?? "x").Trim())} = {_values.Code.GetValueOrDefault($"{at}/with/{w}/formula") ?? Literal(with["formula"])}");
            Line($"    return {_values.Code.GetValueOrDefault($"{at}/formula") ?? Literal(function["formula"])}");
            Blank();
        }
    }

    /// <summary>A function input's type: Card for "card", a text in quotes for more words ("list of card").</summary>
    internal static string TypeCode(string type)
    {
        var trimmed = type.Trim();
        return CodeNames.IsIdentifier(trimmed) && trimmed.All(char.IsLetter)
            ? char.ToUpperInvariant(trimmed[0]) + trimmed[1..]
            : Str(trimmed);
    }

    // ---------------------------------------------------------------- buttons

    private void Buttons()
    {
        if (_file["manualTriggers"] is not JsonArray buttons || buttons.Count == 0) return;
        Section("Player actions: buttons and card clicks (made once; rules start from them with @when)");
        foreach (var (button, b) in Indexed(buttons))
        {
            var at = $"/manualTriggers/{b}";
            Mark(at);
            var id = Int(button["id"]) ?? 0;
            var name = Text(button["name"]) ?? "";
            var identifier = _names.Buttons.GetValueOrDefault(id) ?? GameNames.Identifier(name);
            var args = new List<string>();
            if (button["description"] is JsonValue) args.Add(_values.Code.GetValueOrDefault($"{at}/description") ?? Literal(button["description"]));
            if (!GameNames.Derivable(name, identifier)) args.Add($"name={_values.Code.GetValueOrDefault($"{at}/name") ?? Str(name)}");
            if (id != -(b + 1) || _options.AllIds) args.Add($"id={id}");
            if (button["visibleTo"] is JsonArray { Count: > 0 }) args.Add($"shown_to={_values.Code.GetValueOrDefault($"{at}/visibleTo") ?? Literal(button["visibleTo"])}");
            args.AddRange(Keywords(button, typeof(ManualTrigger), at, "id", "name", "description", "visibleTo", "keys", "picks", "available"));
            if (button["keys"] is JsonArray { Count: > 0 } keys) args.Add($"keys={KeysCode(keys, $"{at}/keys")}");
            if (button["picks"] is JsonArray { Count: > 0 } picks)
            {
                var lines = Indexed(picks).Select(p => "        " + PickCode(p.Item, $"{at}/picks/{p.Index}") + ",");
                args.Add("picks=[\n" + string.Join("\n", lines) + "\n    ]");
            }

            Line($"{identifier} = PlayerAction({string.Join(",\n    ", args)})");
        }
    }

    /// <summary>v0.62: "Space", ["Space", "Enter"], or with the cells each key taps {"Up": Up_arrow, "Left": Left_arrow}.</summary>
    private string KeysCode(JsonArray keys, string at)
    {
        var all = Indexed(keys).Select(k => (
            Key: _values.Code.GetValueOrDefault($"{at}/{k.Index}/key") ?? Str(Text(k.Item["key"]) ?? ""),
            Taps: k.Item["taps"] is JsonArray { Count: > 0 } taps ? _values.Code.GetValueOrDefault($"{at}/{k.Index}/taps") ?? Literal(taps) : null)).ToList();
        if (all.Any(k => k.Taps != null)) return "{" + string.Join(", ", all.Select(k => $"{k.Key}: {k.Taps ?? "None"}")) + "}";
        return all.Count == 1 ? all[0].Key : $"[{string.Join(", ", all.Select(k => k.Key))}]";
    }

    private string PickCode(JsonObject pick, string at)
    {
        var args = new List<string> { _values.Code.GetValueOrDefault($"{at}/variable") ?? Literal(pick["variable"]) };
        if (pick["from"] is JsonArray { Count: > 0 }) args.Add($"from_cells={_values.Code.GetValueOrDefault($"{at}/from") ?? Literal(pick["from"])}");
        args.AddRange(Keywords(pick, typeof(CardPick), at, "variable", "from"));
        return $"Pick({string.Join(", ", args)})";
    }

    // ---------------------------------------------------------------- rules

    private void Rules()
    {
        if (_file["rules"] is not JsonArray rules || rules.Count == 0) return;
        Section("Rules: each starts from its @when");
        foreach (var (rule, r) in Indexed(rules))
        {
            Blank();
            var at = $"/rules/{r}";
            Mark(at);
            if (Text(rule["each"]) is { } each)
            {
                var table = _values.Code.GetValueOrDefault($"{at}/each") ?? Str(each);
                Line(Text(rule["as"]) is { Length: > 0 } named ? $"@for_each({table}, as_={Str(named)})" : $"@for_each({table})");
            }

            var heads = Triggers(rule, at);
            var finish = Bool(rule["finishFirst"]) ? "finish_first=True" : null;
            if (heads.Count == 0) Line($"@when({finish})");
            for (var i = 0; i < heads.Count; i++)
                Line(i == 0 && finish != null ? $"@when({heads[i]}, {finish})" : $"@when({heads[i]})");

            var name = r < _game.Rules.Count ? _names.Rules.GetValueOrDefault(_game.Rules[r]) ?? $"rule_{r + 1}" : $"rule_{r + 1}";
            Line($"def {name}():");
            Body(rule, at, 1, isInner: false);
        }
    }

    /// <summary>The rule's own lines: its description, its other settings, then its list.</summary>
    private void Body(JsonObject rule, string at, int depth, bool isInner)
    {
        var pad = new string(' ', depth * 4);
        var before = _out.Length;
        if (rule["description"] is JsonValue description && (Text(description)?.Length ?? 1) > 0)
            Line(pad + (_values.Code.GetValueOrDefault($"{at}/description") ?? Literal(description)));
        if (isInner && Bool(rule["finishFirst"])) Line(pad + "finish_first()");
        var skip = new List<string> { "triggers", "actions", "description", "finishFirst", "each", "as", "name", "otherwise", "rules" };
        var extras = Keywords(rule, typeof(Rule), at, skip.ToArray());
        if (!isInner && Bool(rule["otherwise"])) extras.Add("otherwise=True");
        if (extras.Count > 0) Line($"{pad}rule({string.Join(", ", extras)})");
        Items(rule["actions"] as JsonArray, at, depth);
        if (_out.Length == before) Line(pad + "pass");
    }

    private void Items(JsonArray? items, string at, int depth)
    {
        var pad = new string(' ', depth * 4);
        JsonObject? previous = null;
        foreach (var (item, i) in Indexed(items))
        {
            var itemAt = $"{at}/actions/{i}";
            Mark(itemAt);
            if (item["rule"] is JsonObject inner)
            {
                var innerAt = $"{itemAt}/rule";
                var heads = Triggers(inner, innerAt);
                var otherwise = Bool(inner["otherwise"]);
                var condition = heads.Count == 1 && IsPlainCondition(inner) ? heads[0] : null;
                var chained = previous?["rule"] is JsonObject;
                string head;
                if (otherwise && chained)
                    head = condition != null ? $"elif {condition}:" : heads.Count == 0 ? "else:" : $"elif when({string.Join(", ", heads)}):";
                else if (otherwise)
                    head = $"if otherwise({string.Join(", ", heads)}):";
                else
                    head = condition != null ? $"if {condition}:" : $"if when({string.Join(", ", heads)}):";
                Line(pad + head);
                Body(inner, innerAt, depth + 1, isInner: true);
            }
            else if (item["actions"] is JsonArray list)
            {
                var row = Text(item["as"]) is { Length: > 0 } named ? CodeNames.Safe(named.Trim()) : "row";
                var table = _values.Code.GetValueOrDefault($"{itemAt}/each") ?? Literal(item["each"]);
                var where = Text(item["where"]) is { Length: > 0 }
                    ? $".where(lambda {row}: {_values.Code.GetValueOrDefault($"{itemAt}/where") ?? Literal(item["where"])})"
                    : "";
                var together = Bool(item["atOnce"]);
                var (inside, deep) = (pad, depth);
                if (together && where.Length > 0 && Text(item["each"]) is not { Length: > 0 })
                {
                    // A condition on a part without rows is an if around it
                    Line($"{pad}if {_values.Code.GetValueOrDefault($"{itemAt}/where") ?? Literal(item["where"])}:");
                    (inside, deep) = (pad + "    ", depth + 1);
                }

                Line(Text(item["each"]) is { Length: > 0 } || !together
                    ? $"{inside}for {row} in {(together ? $"{CodeReader.AtTheSameTime}({table}{where})" : $"{table}{where}")}:"
                    : $"{inside}with {CodeReader.AtTheSameTime}():");
                var before = _out.Length;
                var extras = Keywords(item, typeof(Models.Global.Classes.Action), itemAt, "id", "parameters", "each", "as", "rule", "actions", "where", "atOnce");
                if (extras.Count > 0) Line($"{inside}    block({string.Join(", ", extras)})");
                Items(list, itemAt, deep + 1);
                if (_out.Length == before) Line(inside + "    pass");
            }
            else
            {
                Line(pad + Step(item, itemAt));
            }

            previous = item;
        }
    }

    /// <summary>A rule's single trigger is the condition trigger with its condition only (it can be an if).</summary>
    private static bool IsPlainCondition(JsonObject rule) =>
        rule["triggers"] is JsonArray { Count: 1 } triggers && triggers[0] is JsonObject trigger &&
        Int(trigger["id"]) == (int)TriggerEnum.Condition &&
        (trigger["parameters"] as JsonArray ?? new JsonArray()).Count == 1;

    private List<string> Triggers(JsonObject rule, string at)
    {
        var heads = new List<string>();
        foreach (var (trigger, t) in Indexed(rule["triggers"]))
        {
            var triggerAt = $"{at}/triggers/{t}";
            if (_values.Code.TryGetValue($"{triggerAt}/id", out var button))
            {
                heads.Add(button);
                continue;
            }

            var id = Int(trigger["id"]);
            var definition = id is { } known ? EngineRegistry.GetTrigger(known)?.Definition : null;
            if (definition == null)
            {
                heads.Add(Fallback("trigger", trigger));
                continue;
            }

            if (definition.Id == (int)TriggerEnum.Condition && Element(trigger, definition, triggerAt) is { } parts &&
                parts.Positional.Count == 1)
            {
                heads.Add(string.Join(", ", parts.Positional.Concat(parts.Keywords)));
                continue;
            }

            if (Element(trigger, definition, triggerAt) is not { } settings)
            {
                heads.Add(Fallback("trigger", trigger));
                continue;
            }

            var all = settings.Positional.Concat(settings.Keywords).ToList();
            heads.Add(all.Count == 0 ? CodeNames.Of(definition) : $"{CodeNames.Of(definition)}({string.Join(", ", all)})");
        }

        return heads;
    }

    private string Step(JsonObject step, string at)
    {
        var id = Int(step["id"]);
        var definition = id is { } known ? EngineRegistry.GetAction(known)?.Definition : null;
        if (definition == null || Element(step, definition, at) is not { } parts) return Fallback("step", step);
        if (Assignment(step, definition, at) is { } assignment) return assignment;
        return $"{CodeNames.Of(definition)}({string.Join(", ", parts.Positional.Concat(parts.Keywords))})";
    }

    /// <summary>
    /// A step's or trigger's settings as code: the required ones first and in the catalog's order (one setting from
    /// each required group, its first), the others by name. Null when a setting is not the element's or is there twice.
    /// </summary>
    private (List<string> Positional, List<string> Keywords)? Element(JsonObject element, ElementDefinition definition, string at)
    {
        var settings = (element["parameters"] as JsonArray ?? new JsonArray()).Select((s, i) => (Setting: s as JsonObject, Index: i)).ToList();
        if (settings.Any(s => s.Setting == null)) return null;
        var byId = new Dictionary<int, (JsonObject Setting, int Index)>();
        foreach (var (setting, index) in settings)
        {
            if (Int(setting!["id"]) is not { } pid || definition.Parameters.All(p => p.Id != pid) || !byId.TryAdd(pid, (setting, index))) return null;
            if (setting["value"] is null) return null;
        }

        string Value(ParameterDefinition parameter)
        {
            var (setting, index) = byId[parameter.Id];
            var pointer = $"{at}/parameters/{index}/value";
            var value = setting["value"];
            // a value that stands for a word (count 0 = all)
            if ((Text(value) ?? (value is JsonValue ? value.ToJsonString() : null)) is { } raw && parameter.CodeWords.TryGetValue(raw.Trim(), out var word))
                return word;
            if (_values.Code.TryGetValue(pointer, out var code)) return code;
            if (parameter.Options.Count > 0 && Text(value) is { } text)
            {
                if (parameter.Type == ParameterTypeEnum.MultiSelect)
                {
                    var parts = text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                        .Select(part => parameter.Options.FirstOrDefault(o => Convert.ToString(o.Value, CultureInfo.InvariantCulture) == part)).ToList();
                    if (parts.All(o => o != null)) return "[" + string.Join(", ", parts.Select(o => CodeNames.Of(o!))) + "]";
                }
                else if (parameter.Options.FirstOrDefault(o => Convert.ToString(o.Value, CultureInfo.InvariantCulture) == text.Trim()) is { } option &&
                         text == text.Trim())
                {
                    return CodeNames.Of(option);
                }
            }

            return Literal(value);
        }

        // A setting that says what the engine does anyway (its Default) is left out
        bool IsDefault(ParameterDefinition parameter) =>
            parameter.Default != null && Text(byId[parameter.Id].Setting["value"]) is { } text && text == parameter.Default;

        var positional = new List<string>();
        var used = new HashSet<int>();
        foreach (var group in definition.Required)
        {
            if (group.Length == 0) break;
            var first = group[0];
            if (!byId.ContainsKey(first) || group.Skip(1).Any(byId.ContainsKey)) break;
            var parameter = definition.Parameters.First(p => p.Id == first);
            // several cells in a one-cell setting stay named: unnamed, they go to its several-cells alternative
            var written = Value(parameter);
            if (written.StartsWith('[') && written.Contains(',') && parameter.Type != ParameterTypeEnum.Positions && group.Length > 1) break;
            positional.Add(written);
            used.Add(first);
        }

        // a step with no required setting gives its first one without its name when it also comes first in the step,
        // so the print keeps the step's order: show_message("Hi", title=...), pause(2), end_game(title=..., text=...)
        if (definition.Required.All(g => g.Length == 0) && CodeNames.Unnamed(definition) == 1 &&
            definition.Parameters[0] is var main && byId.ContainsKey(main.Id) && !IsDefault(main) &&
            byId.Values.All(other => other.Index >= byId[main.Id].Index || IsDefault(definition.Parameters.First(p => p.Id == Int(other.Setting["id"])))))
        {
            positional.Add(Value(main));
            used.Add(main.Id);
        }

        // v0.63: one field of several settings: the things picked, which win as they do in play, else its choice
        var fields = new Dictionary<int, (int Index, string Code)>();
        foreach (var parameter in definition.Fields.Where(p => p.Field != null))
        {
            var given = parameter.Field!.Settings.Where(id => byId.ContainsKey(id) && !(Text(byId[id].Setting["value"]) is { } text && text.Trim().Length == 0)).ToList();
            if (given.Count == 0) continue;
            var lists = given.Where(id => id != parameter.Id).ToList();
            if (lists.Count == 0)
            {
                if (IsDefault(parameter)) continue;
                var choice = Value(parameter);
                if (CodeNames.Option(parameter, choice) == null) return null; // (a choice there isn't: the step is kept as it is)
                fields[parameter.Id] = (byId[parameter.Id].Index, choice);
                continue;
            }

            // A team is written by its name; whatever else stands among the teams can't be told from a player: kept as it is
            if (lists.Any(id => !definition.Parameters.First(p => p.Id == id).TakesTeams && !_values.NamesTeams(Text(byId[id].Setting["value"])))) return null;
            var picked = lists.SelectMany(id => _values.Lists.GetValueOrDefault($"{at}/parameters/{byId[id].Index}/value") ??
                                                new List<string> { Value(definition.Parameters.First(p => p.Id == id)) }).ToList();
            fields[parameter.Id] = (byId[lists[0]].Index, picked.Count > 1 || CodeNames.Option(parameter, picked[0]) != null ? $"[{string.Join(", ", picked)}]" : picked[0]);
        }

        var keywords = definition.Fields.Where(p => p.Field != null ? fields.ContainsKey(p.Id) : byId.ContainsKey(p.Id) && !used.Contains(p.Id) && !IsDefault(p))
            .OrderBy(p => p.Field != null ? fields[p.Id].Index : byId[p.Id].Index)
            .Select(p => $"{CodeNames.Of(p)}={(p.Field != null ? fields[p.Id].Code : Value(p))}").ToList();
        return (positional, keywords);
    }

    /// <summary>
    /// Set Variable and Add To Variable as an assignment (game.X = v, South.X += 1, all_players.X = 0) when the
    /// step has only a variable, a value and at most one owner. Null for every other shape.
    /// </summary>
    private string? Assignment(JsonObject step, ElementDefinition definition, string at)
    {
        var op = definition.Id switch
        {
            (int)ActionEnum.SetVariable => "=",
            (int)ActionEnum.ChangeVariable => "+=",
            _ => null,
        };
        if (op == null) return null;
        var settings = (step["parameters"] as JsonArray ?? new JsonArray()).OfType<JsonObject>().ToList();
        string? Key(JsonObject s) => definition.Parameters.FirstOrDefault(p => p.Id == Int(s["id"]))?.Key;
        var keys = settings.Select(Key).ToList();
        if (keys.Any(k => k is not ("variable" or "value" or "players" or "teams")) || !keys.Contains("variable") ||
            (!keys.Contains("value") && op != "+=") || (keys.Contains("players") && keys.Contains("teams")))
            return null;

        string? Code(string key) => settings.Select((s, i) => (s, i)).Where(x => Key(x.s) == key)
            .Select(x => _values.Code.GetValueOrDefault($"{at}/parameters/{x.i}/value")).FirstOrDefault();
        var variableCode = Code("variable");
        var variableId = settings.Where(s => Key(s) == "variable").Select(s => Int(s["value"]) ?? (int.TryParse(Text(s["value"]), out var v) ? v : null)).FirstOrDefault();
        var variable = _variables.FirstOrDefault(v => v.Id == variableId);
        // Add To Variable with no value adds its default (1)
        var value = Code("value") ?? settings.Where(s => Key(s) == "value").Select(s => Literal(s["value"])).FirstOrDefault()
            ?? definition.Parameters.First(p => p.Key == "value").Default ?? "1";
        if (variableCode == null || variable == null || value.Contains('\n')) return null;
        var name = GameNames.Identifier(variable.Name);

        switch (variable.Scope)
        {
            case VariableScopeEnum.Game when !keys.Contains("players") && !keys.Contains("teams"):
                return $"game.{name} {op} {value}";
            case VariableScopeEnum.Player when keys.Contains("players"):
            case VariableScopeEnum.Team when keys.Contains("teams"):
            {
                var owner = Code(variable.Scope == VariableScopeEnum.Player ? "players" : "teams");
                if (owner == null || !System.Text.RegularExpressions.Regex.IsMatch(owner, @"^[A-Za-z_]\w*(\.[A-Za-z_]\w*)*$")) return null;
                return $"{owner}.{name} {op} {value}";
            }
            case VariableScopeEnum.Player when !keys.Contains("teams"):
                return $"all_players.{name} {op} {value}";
            case VariableScopeEnum.Team when !keys.Contains("players"):
                return $"all_teams.{name} {op} {value}";
            default:
                return null;
        }
    }

    // ---------------------------------------------------------------- checks, pictures, ways to play

    /// <summary>The warnings the maker marked as safe (v0.53), kept by their words.</summary>
    private void SafeMarks()
    {
        if (!_options.SafeMarks || _file["safeChecks"] is not JsonArray marks || marks.Count == 0) return;
        Section("Warnings marked as safe (by their words)");
        Mark("/safeChecks");
        Line($"marked_safe({Literal(marks)})");
    }

    private void Checks()
    {
        if (_file["tests"] is not JsonArray tests || tests.Count == 0) return;
        Section("Checks Simulate runs after every move");
        foreach (var (test, i) in Indexed(tests))
        {
            var at = $"/tests/{i}";
            Mark(at);
            var kind = Member(typeof(Simulation.GameTestKindEnum), Int(test["kind"]) ?? 0);
            var formula = _values.Code.GetValueOrDefault($"{at}/formula") ?? Literal(test["formula"]);
            var args = new List<string>();
            if (Text(test["name"]) is { } name)
            {
                args.Add(Str(name));
                args.Add(formula);
            }
            else
            {
                args.Add($"formula={formula}");
            }

            if (Text(test["each"]) is not null) args.Add($"each={_values.Code.GetValueOrDefault($"{at}/each") ?? Literal(test["each"])}");
            args.AddRange(Keywords(test, typeof(Simulation.GameTest), at, "kind", "formula", "name", "each"));
            Line($"{kind}({string.Join(", ", args)})");
        }
    }

    /// <summary>v0.57: what an AI that sees no pictures may still read and change: what is behind the cards, whether their names show, and whether they have a back.</summary>
    private static bool PictureSetting(string key, JsonNode value) =>
        key is "behind" or "backBehind" or "showName" || key == "back" && Text(value) == Appearance.BehindCard.Nothing;

    private void Pictures()
    {
        if (_file["pictures"] is not JsonObject pictures) return;
        var args = new List<string>();
        foreach (var (key, value) in pictures)
            if (value is not null && !(value is JsonObject { Count: 0 }) && (_options.Pictures || PictureSetting(key, value)))
                args.Add($"{CodeNames.Safe(CodeNames.Snake(key))}={Literal(value)}");
        if (args.Count == 0 && !_options.Pictures) return;
        Section(_options.Pictures ? "The game's own pictures" : "How the cards are drawn");
        Line($"pictures({string.Join(", ", args)})");
    }

    /// <summary>
    /// v0.57: the game's own files (what they are; their bytes are never in a game). An AI changing the game reads their
    /// names in a comment, because it can name one in a rule or the look but not make one.
    /// </summary>
    private void Files()
    {
        if (_file["files"] is not JsonObject { Count: > 0 } files) return;
        Section("The game's own files");
        if (_options.Pictures) Line($"files({Literal(files)})");
        else
            foreach (var (id, file) in _game.Files ?? new())
                Line($"# {id}: {file.Kind}{(file.Name is { Length: > 0 } name && Engine.Files.GameFiles.IdOf(name) != id ? $" ({name})" : "")}{(file.HasFile ? "" : ", not added yet")}");
    }

    /// <summary>v0.59: the game's own effects: effects({"fireball": {...}}), one line each.</summary>
    private void Effects()
    {
        if (_file["effects"] is not JsonObject { Count: > 0 } effects) return;
        Section("The game's own effects (effect= on a step)");
        Line("effects({");
        foreach (var (id, effect) in effects)
        {
            var at = $"/effects/{Names.GameWalker.Escape(id)}";
            Mark(at);
            Line(effect is not JsonObject own ? $"    {Str(id)}: {Literal(effect)},"
                : $"    {Str(id)}: {{{string.Join(", ", own.Where(s => s.Value != null).Select(s => $"{Str(s.Key)}: {_values.Code.GetValueOrDefault($"{at}/{s.Key}") ?? Literal(s.Value)}"))}}},");
        }

        Line("})");
    }

    private void WaysToPlay()
    {
        if (!_options.WaysToPlay || _file["variants"] is not JsonArray variants || variants.Count == 0) return;
        Section("Other ways to play");
        foreach (var variant in variants.OfType<JsonObject>())
        {
            var args = new List<string> { Literal(variant["name"]) };
            if (variant["description"] is JsonValue description) args.Add(Literal(description));
            foreach (var (key, value) in variant)
                if (key is not ("name" or "description") && value is not null)
                    args.Add($"{CodeNames.Safe(CodeNames.Snake(key))}={Literal(value)}");
            Line($"way_to_play({string.Join(", ", args)})");
        }
    }

    // ---------------------------------------------------------------- the generic rule: the property's name, defaults left out

    private static readonly Dictionary<Type, JsonObject?> Defaults = new();

    private static JsonObject? DefaultOf(Type type)
    {
        lock (Defaults)
        {
            if (Defaults.TryGetValue(type, out var known)) return known;
            JsonObject? made = null;
            try
            {
                if (type.GetConstructor(Type.EmptyTypes) != null)
                    made = JsonSerializer.SerializeToNode(Activator.CreateInstance(type), type, Web) as JsonObject;
            }
            catch (Exception)
            {
                made = null;
            }

            Defaults[type] = made;
            return made;
        }
    }

    /// <summary>The C# property behind a file's property name (its JSON name, case aside).</summary>
    internal static PropertyInfo? Property(Type type, string jsonName) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance).FirstOrDefault(p =>
            string.Equals(p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? p.Name, jsonName, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The object's properties as code keywords (name=value), each in snake_case, left out when it has the class's
    /// default (or is null and the class has none). A place the walker wrote is its code; an enum is its member's name.
    /// </summary>
    private List<string> Keywords(JsonObject holder, Type type, string? at, params string[] skip) =>
        Keywords(holder, type, at, false, skip);

    private List<string> Keywords(JsonObject holder, Type type, string? at, bool includeDefaults, params string[] skip)
    {
        var defaults = includeDefaults ? null : DefaultOf(type);
        var result = new List<string>();
        foreach (var (key, value) in holder)
        {
            if (skip.Contains(key, StringComparer.OrdinalIgnoreCase)) continue;
            var property = Property(type, key);
            if (property?.GetCustomAttribute<JsonIgnoreAttribute>() is { Condition: JsonIgnoreCondition.Always }) continue;
            if (!includeDefaults)
            {
                if (defaults != null && defaults.ContainsKey(key) ? JsonNode.DeepEquals(defaults[key], value) : value is null) continue;
                // an empty text where the class has none: the same "nothing" (an empty Shown when is always shown)
                if (Text(value) == "" && (defaults == null || !defaults.ContainsKey(key) || defaults[key] is null || Text(defaults[key]) == "")) continue;
                if (value is null && defaults == null) continue;
                if (property != null && !property.CanWrite) continue;
            }

            var pointer = at == null ? null : $"{at}/{Names.GameWalker.Escape(key)}";
            string code;
            if (pointer != null && _values.Code.TryGetValue(pointer, out var walked)) code = walked;
            else code = Typed(value, property?.PropertyType);
            result.Add($"{CodeNames.Safe(CodeNames.Snake(key))}={code}");
        }

        return result;
    }

    /// <summary>A value of a known type: an enum by its member's name, a list of them likewise, else a literal.</summary>
    private static string Typed(JsonNode? value, Type? type)
    {
        var plain = type == null ? null : Nullable.GetUnderlyingType(type) ?? type;
        if (plain is { IsEnum: true } && Int(value) is { } number) return Member(plain, number);
        var item = plain?.IsGenericType == true && typeof(IEnumerable).IsAssignableFrom(plain) ? plain.GetGenericArguments()[0] : null;
        if (item is { IsEnum: true } && value is JsonArray list && list.All(x => Int(x) != null))
            return "[" + string.Join(", ", list.Select(x => Member(item, Int(x)!.Value))) + "]";
        return Literal(value);
    }

    internal static string Member(Type type, int value) =>
        Enum.IsDefined(type, value) ? CodeNames.Of((Enum)Enum.ToObject(type, value)) : value.ToString(CultureInfo.InvariantCulture);

    // ---------------------------------------------------------------- Python's writing

    /// <summary>A JSON value as a Python literal: "text", 3, True, None, [ ], {"key": value}.</summary>
    internal static string Literal(JsonNode? node) => node switch
    {
        null => "None",
        JsonArray list => "[" + string.Join(", ", list.Select(Literal)) + "]",
        JsonObject map => "{" + string.Join(", ", map.Select(p => $"{Str(p.Key)}: {Literal(p.Value)}")) + "}",
        JsonValue value => value.GetValueKind() switch
        {
            JsonValueKind.String => Str(value.GetValue<string>()),
            JsonValueKind.True => "True",
            JsonValueKind.False => "False",
            JsonValueKind.Null => "None",
            _ => value.ToJsonString(),
        },
        _ => "None",
    };

    /// <summary>A text in double quotes, Python's escapes where needed.</summary>
    internal static string Str(string text) => "\"" + Escape(text, inFString: false) + "\"";

    internal static string Escape(string text, bool inFString)
    {
        var result = new StringBuilder(text.Length + 8);
        foreach (var c in text)
        {
            switch (c)
            {
                case '\\': result.Append("\\\\"); break;
                case '"': result.Append("\\\""); break;
                case '\n': result.Append("\\n"); break;
                case '\r': result.Append("\\r"); break;
                case '\t': result.Append("\\t"); break;
                case '{' when inFString: result.Append("{{"); break;
                case '}' when inFString: result.Append("}}"); break;
                default:
                    if (c < ' ') result.Append($"\\x{(int)c:x2}");
                    else result.Append(c);
                    break;
            }
        }

        return result.ToString();
    }

    /// <summary>Python inside an f-string's { }: its texts in single quotes where they have none.</summary>
    internal static string SingleQuoted(string python)
    {
        var result = new StringBuilder();
        for (var i = 0; i < python.Length; i++)
        {
            if (python[i] != '"')
            {
                result.Append(python[i]);
                continue;
            }

            var end = python.IndexOf('"', i + 1);
            if (end < 0)
            {
                result.Append(python[i..]);
                break;
            }

            var inner = python[(i + 1)..end];
            result.Append(inner.Contains('\'') ? $"\"{inner}\"" : $"'{inner}'");
            i = end;
        }

        return result.ToString();
    }

    /// <summary>formula("...") or message("..."): a text kept as it is.</summary>
    internal static string Fallback(string kind, string text) => $"{kind}({Str(text)})";

    /// <summary>step(id, {setting: value}) or trigger(...): a step or trigger the engine does not know, kept as it is.</summary>
    private static string Fallback(string kind, JsonObject element)
    {
        var settings = (element["parameters"] as JsonArray ?? new JsonArray()).OfType<JsonObject>()
            .Select(s => $"{Literal(s["id"])}: {Literal(s["value"])}");
        var others = element.Where(p => p.Key is not ("id" or "parameters")).Select(p => $"{CodeNames.Safe(CodeNames.Snake(p.Key))}={Literal(p.Value)}");
        return $"{kind}({string.Join(", ", new[] { Literal(element["id"]), "{" + string.Join(", ", settings) + "}" }.Concat(others))})";
    }

    // ---------------------------------------------------------------- JSON helpers

    internal static int? Int(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.Number && value.TryGetValue<int>(out var number) ? number
        : node is JsonValue v2 && v2.GetValueKind() == JsonValueKind.Number && v2.TryGetValue<double>(out var d) && d == Math.Floor(d) && Math.Abs(d) < int.MaxValue ? (int)d
        : null;

    internal static string? Text(JsonNode? node) =>
        node is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;

    internal static bool Bool(JsonNode? node) => node is JsonValue value && value.GetValueKind() == JsonValueKind.True;

    internal static IEnumerable<(JsonObject Item, int Index)> Indexed(JsonNode? list) =>
        (list as JsonArray ?? new JsonArray()).Select((item, i) => (item as JsonObject, i)).Where(x => x.Item1 != null).Select(x => (x.Item1!, x.i));
}

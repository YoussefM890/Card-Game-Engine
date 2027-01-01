using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Names;
using Card_Game_Engine.Engine.Variants;
using Card_Game_Engine.Models.CreateGame.Classes;

namespace Card_Game_Engine.Engine.Code;

/// <summary>What laying code over a game gave. With problems there is no file.</summary>
/// <param name="File">The whole game file: a new game, the game changed, or the game with the way to play added or corrected.</param>
/// <param name="Notes">What a person (or the AI) should look at: a way to play the change touched, a formula that works out a cell number.</param>
public sealed record CodeChangeResult(JsonObject? File, List<CodeProblem> Problems, List<string> Notes)
{
    public bool Ok => File != null && Problems.Count == 0;

    /// <summary>"game" (a whole file), "change" (the game itself) or "way" (a way to play).</summary>
    public string Kind { get; init; } = "change";

    /// <summary>The way to play made or corrected.</summary>
    public string? WayId { get; init; }
}

/// <summary>
/// v0.54, layer 5: an AI's answer in code laid over the game it changes. The answer is one of
/// - a whole game: a file starting with game("Name");
/// - a change: only what changes. A def or a top-level name the game has replaces that thing whole, a new one adds
///   one (a rule at the end, or where @after(rule) / @before(rule) above its @when says); remove(name, ...) takes
///   things out; rename(old, new) is the builder's rename (formulas follow); board(rows=, columns=) resizes the board
///   with the builder's cell moves (numbers in formulas follow), and a cell line places a cell by row and column;
/// - a way to play: way_to_play("Name", "What it is") first, then changes as above. Over a way the game already has,
///   the changes are laid over that way (the AI is shown the game with the way applied).
/// The change is laid over the game's own code, statement by statement, and the whole is read back
/// (<see cref="CodeReader"/>); a way to play's stored changes are worked out by the builder's own diff
/// (<see cref="VariantMerge.Diff"/>). Problems carry the line of the answer; a problem in a part of the game the
/// answer did not send names that part.
/// </summary>
public static class CodeChanges
{
    private static readonly string[] CheckCalls = { "always", "never", "sometimes", "at_end", "measure" };

    /// <summary>One top-level statement of a file: where it is, what it makes (its key), its text.</summary>
    private sealed class Part
    {
        public required string Key { get; init; }
        public required string Group { get; init; }
        public required string Name { get; init; }
        public required string Text { get; set; }
        public required int Line { get; init; }
        public required PyStmt Statement { get; init; }

        /// <summary>From the answer (else from the game).</summary>
        public bool FromAnswer { get; init; }

        /// <summary>Lines put above the answer's text (an id), so its line numbers are told right.</summary>
        public int Added { get; set; }
    }

    // ---------------------------------------------------------------- the one way in

    /// <summary>Lays an answer in code over a game file (null: there is no game yet, the answer must be a whole game).</summary>
    /// <param name="over">Also an answer that starts with game("Name") is laid over the file: the file is only a board so far.</param>
    public static CodeChangeResult Apply(JsonObject? file, string code, bool over = false)
    {
        code = code.Replace("\r\n", "\n").Replace('\r', '\n');
        PyParser parser;
        List<PyStmt> statements;
        try
        {
            parser = new PyParser(code);
            statements = parser.Module();
        }
        catch (CodeProblemException e)
        {
            return Failed(e.Line, e.Message);
        }

        // (a game(...) line without a board changes the game's own settings: what counts for bots, who chooses the seats)
        if (file == null || !over && statements.FirstOrDefault() is PyExprStmt { Value: PyCall { Name: "game" } } &&
            statements.Any(s => s is PyExprStmt { Value: PyCall { Name: "board" } }))
            return WholeGame(file, code);

        var problems = new List<CodeProblem>();
        var notes = new List<string>();

        // ---- a way to play: its line comes first
        PyCall? way = null;
        if (statements.FirstOrDefault() is PyExprStmt { Value: PyCall { Name: "way_to_play" } first })
        {
            way = first;
            statements = statements.Skip(1).ToList();
        }

        foreach (var late in statements.Where(s => s is PyExprStmt { Value: PyCall { Name: "way_to_play" } }))
            problems.Add(new(late.Line, "way_to_play(\"Name\", \"What it is\") goes on the first line, alone: one answer makes or corrects one way to play"));
        statements = statements.Where(s => s is not PyExprStmt { Value: PyCall { Name: "way_to_play" } }).ToList();

        // ---- the game the answer changes
        file = (JsonObject)file.DeepClone();
        var variants = file["variants"] as JsonArray;
        string? wayId = null, wayName = null, wayDescription = null;
        JsonObject work;
        Dictionary<int, int>? places = null; // a way to play on a board of its own: the game's cell, the way's cell
        if (way != null)
        {
            (wayName, wayDescription, wayId) = WayLine(way, problems);
            if (problems.Count > 0) return new(null, problems, notes);
            var game = WithoutWays(file);
            var known = variants?.OfType<JsonObject>().FirstOrDefault(v =>
                string.Equals(v["id"]?.ToString(), wayId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(v["name"]?.ToString(), wayName, StringComparison.OrdinalIgnoreCase));
            if (known != null)
            {
                wayId = known["id"]!.ToString();
                wayDescription ??= known["description"]?.ToString();
                var laid = VariantMerge.Apply(game, known["changes"] as JsonObject ?? new JsonObject());
                if (laid.Game == null) return new(null, laid.Problems.Select(p => new CodeProblem(way.Line, p)).ToList(), notes);
                work = laid.Game;
                places = laid.Places;
            }
            else
            {
                wayId ??= NewWayId(wayName!, variants);
                work = game;
            }
        }
        else work = file; // a change to the game itself: its ways to play follow renames and moves

        // ---- the answer's commands, then its things and rules
        var renames = statements.Where(s => s is PyExprStmt { Value: PyCall { Name: "rename" } }).ToList();
        var removes = statements.Where(s => s is PyExprStmt { Value: PyCall { Name: "remove" } }).ToList();
        var answer = statements.Where(s => !renames.Contains(s) && !removes.Contains(s)).ToList();

        foreach (var rename in renames)
            work = Rename(work, (PyCall)((PyExprStmt)rename).Value, parser, problems, notes) ?? work;
        if (problems.Count > 0) return new(null, problems, notes);

        var answerParts = Parts(code, statements, parser, fromAnswer: true, problems).Where(p => answer.Contains(p.Statement)).ToList();
        var removed = Removed(removes, parser, problems);
        if (problems.Count > 0) return new(null, problems, notes);

        // ---- the board: cells keep their row and column, the answer's cell lines place theirs; numbers follow
        var gone = new HashSet<string>(StringComparer.Ordinal);
        var moved = Move(work, answerParts, removed, gone, way == null, problems, notes);
        if (problems.Count > 0) return new(null, problems, notes);
        if (moved != null)
        {
            work = moved.Value.Game;
            places = places == null ? moved.Value.Places : places.ToDictionary(p => p.Key, p => moved.Value.Places.GetValueOrDefault(p.Value, p.Value));
        }

        // ---- laid over the game's own code
        var game2 = WithoutWays(work);
        Blank(game2, answerParts, removed);
        string gameCode;
        try
        {
            gameCode = CodeWriter.Write(game2, new CodeWriteOptions { AllIds = true, WaysToPlay = false });
        }
        catch (JsonException e)
        {
            return Failed(0, $"the game itself does not load: {e.Message}");
        }

        var gameParser = new PyParser(gameCode);
        var gameParts = Parts(gameCode.Replace("\r\n", "\n"), gameParser.Module(), gameParser, fromAnswer: false, problems);
        var described = new Dictionary<string, string>(StringComparer.Ordinal);
        var merged = Merge(gameParts, answerParts, removed, gone, problems, described);
        if (problems.Count > 0) return new(null, problems, notes);

        var (text, spans) = Compose(merged);
        var read = CodeReader.Read(text);
        if (!read.Ok)
            return new(null, read.Problems.Select(p => Told(p, spans)).Distinct().ToList(), notes);
        var result = read.Game;
        // a rule sent again without its description line keeps the game's: it is what people see in the builder
        foreach (var rule in (result["rules"] as JsonArray ?? new JsonArray()).OfType<JsonObject>())
            if (rule["description"] == null && rule["name"]?.ToString() is { } named && described.TryGetValue(named, out var description))
            {
                rule["description"] = description;
                rule.Remove("name");
            }
        KeepWhatIsTheSame(work, result);
        KeepPictures(work, result);
        KeepModules(work, result);
        // v0.53's marks are the maker's (the AI is not shown them): the game's stay unless the answer gives its own. A
        // mark hides a warning only while its words are the same, so a warning the answer changed shows again
        if (result["safeChecks"] is not JsonArray { Count: > 0 } && work["safeChecks"] is JsonArray { Count: > 0 } marks)
            result["safeChecks"] = marks.DeepClone();

        // ---- the whole file
        if (way == null)
        {
            if (variants is { Count: > 0 }) result["variants"] = work["variants"]?.DeepClone() ?? variants.DeepClone();
            return new(result, new(), notes);
        }

        var diff = VariantMerge.Diff(WithoutWays(file), result, places);
        if (diff.Changes == null) return new(null, diff.Problems.Select(p => new CodeProblem(way.Line, p)).ToList(), notes);
        var made = diff.Game;
        var ways = variants is null ? new JsonArray() : (JsonArray)variants.DeepClone();
        var entry = ways.OfType<JsonObject>().FirstOrDefault(v => v["id"]?.ToString() == wayId);
        if (entry == null)
        {
            entry = new JsonObject { ["id"] = wayId };
            ways.Add(entry);
        }

        entry["name"] = wayName;
        if (wayDescription != null) entry["description"] = wayDescription;
        entry["changes"] = diff.Changes;
        made["variants"] = ways;
        return new(made, new(), notes) { Kind = "way", WayId = wayId };
    }

    /// <summary>
    /// The change, in code, that turns one game into another made from it: what differs, what is new (a new rule with
    /// @after the rule before it), remove(...) for what is gone, board(...) when the board differs. Ways to play left
    /// out. For showing what a way to play changes, and for tests (a way to play rebuilt from code).
    /// </summary>
    public static string Between(JsonObject game, JsonObject other)
    {
        var options = new CodeWriteOptions { WaysToPlay = false };
        var (mine, theirs) = (CodeWriter.Write(WithoutWays(game), options), CodeWriter.Write(WithoutWays(other), options));
        var problems = new List<CodeProblem>();
        List<Part> PartsOf(string code)
        {
            var parser = new PyParser(code);
            return Parts(code, parser.Module(), parser, fromAnswer: true, problems);
        }

        var (before, after) = (PartsOf(mine), PartsOf(theirs));
        var old = before.ToDictionary(p => p.Key, p => p, StringComparer.Ordinal);
        var lines = new List<string>();
        var board = after.FirstOrDefault(p => p.Key == "call:board");
        if (board != null && old.GetValueOrDefault("call:board")?.Text != board.Text) lines.Add(board.Text);

        var gone = before.Where(p => after.All(q => q.Key != p.Key) && p.Group != "other").Select(p => p.Key switch
        {
            var k when k.StartsWith("check:", StringComparison.Ordinal) => JsonSerializer.Serialize(k[6..]),
            var k when k.StartsWith("var:", StringComparison.Ordinal) => p.Name,
            var k when k.StartsWith("shown:", StringComparison.Ordinal) => JsonSerializer.Serialize(k[6..]),
            var k when k.StartsWith("name:", StringComparison.Ordinal) => k[5..],
            _ => null,
        }).OfType<string>().ToList();
        if (gone.Count > 0) lines.Add($"remove({string.Join(", ", gone)})");

        // A new thing goes after the answer's thing of its kind before it: the one before it in the other game is
        // sent again (unchanged) when it is not the answer's already
        string? previousRule = null;
        var previous = new Dictionary<string, Part>(StringComparer.Ordinal);
        var sent = new Dictionary<string, Part>(StringComparer.Ordinal);
        foreach (var part in after)
        {
            var known = old.GetValueOrDefault(part.Key);
            if (part.Key != "call:board" && (known == null || known.Text != part.Text))
            {
                if (known == null && part.Group != "rule" && previous.GetValueOrDefault(part.Group) is { } placeAfter &&
                    sent.GetValueOrDefault(part.Group) != placeAfter)
                    lines.Add(placeAfter.Text);
                lines.Add(known == null && part.Group == "rule" && previousRule != null ? $"@after({previousRule})\n{part.Text}"
                    : part.Key == "call:game" && known != null ? WithoutSettings(known, part) : part.Text);
                sent[part.Group] = part;
            }

            if (part.Group == "rule") previousRule = part.Name;
            previous[part.Group] = part;
        }

        return string.Join("\n\n", lines);
    }

    /// <summary>
    /// The parts of the result the writer prints as it prints the game's own go back to the game's JSON, so only what
    /// the answer changed differs from the game: the reader writes its own form (ids on rules, settings in the
    /// catalog's order, defaults left out, formulas spaced), which would otherwise show as changes nobody made and be
    /// stored in a way to play. Printed the same is the measure, because code is what the AI saw and sent.
    /// </summary>
    internal static void KeepWhatIsTheSame(JsonObject game, JsonObject result)
    {
        Dictionary<string, List<(string Key, string Code)>> theirs, mine;
        try
        {
            theirs = Blocks(game);
            mine = Blocks(result);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException)
        {
            return;
        }

        // what the game keeps empty (no teams, no look chosen, undo off) the reader leaves out: absent is not a change
        foreach (var (key, value) in game.ToList())
            if (value != null && !result.ContainsKey(key) && IsEmpty(value)) result[key] = value.DeepClone();

        foreach (var (key, container) in result.ToList())
        {
            if (container is not (JsonArray or JsonObject) || game[key] is not { } originals) continue;
            var items = mine.GetValueOrDefault(key) ?? new();
            var others = theirs.GetValueOrDefault(key) ?? new();
            JsonNode? Original(string at) => originals is JsonArray list ? int.TryParse(at, out var i) && i < list.Count ? list[i] : null : originals[at];
            void Put(string at, JsonNode? value)
            {
                if (value == null) return; // nothing of the game's there: the result's stays
                if (container is JsonArray list) list[int.Parse(at)] = value;
                else ((JsonObject)container)[at] = value;
            }

            var free = others.ToList();
            foreach (var (at, code) in items)
            {
                var match = free.FindIndex(o => o.Code == code);
                if (match < 0) continue;
                Put(at, Original(free[match].Key)?.DeepClone());
                free.RemoveAt(match);
            }

            // what code prints for neither (a board's unused squares) is the same at the same place; only where code
            // prints item by item (a list printed whole, such as the hand moves, has no item of its own to compare)
            if (items.Count == 0 && others.Count == 0) continue;
            var printed = items.Select(i => i.Key).Concat(others.Select(o => o.Key)).ToHashSet();
            var places = container is JsonArray array
                ? (originals is JsonArray o && o.Count == array.Count ? Enumerable.Range(0, array.Count).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)) : Enumerable.Empty<string>())
                : ((JsonObject)container).Select(p => p.Key).Where(k => originals is JsonObject theirsByKey && theirsByKey.ContainsKey(k)).ToList();
            foreach (var at in places.Where(at => !printed.Contains(at)).ToList()) Put(at, Original(at)?.DeepClone());
        }
    }

    /// <summary>
    /// v0.57: an AI sees no pictures, only what is behind the cards and whether their names show (CodeWriter.PictureSetting). Its pictures(...) line
    /// changes that; the game's pictures, how they fit and its own back stay.
    /// </summary>
    internal static void KeepPictures(JsonObject? game, JsonObject result)
    {
        if (game?["pictures"] is not JsonObject had || had["items"] is not JsonObject { Count: > 0 }) return;
        var said = result["pictures"] as JsonObject;
        if (said?["items"] is JsonObject) return; // an answer with the pictures in it: the whole code of the game
        var kept = (JsonObject)had.DeepClone();
        foreach (var setting in new[] { "behind", "backBehind", "showName" })
        {
            kept.Remove(setting);
            if (said?[setting] is { } now) kept[setting] = now.DeepClone();
        }

        if (CodeWriter.Text(said?["back"]) == Appearance.BehindCard.Nothing) kept["back"] = Appearance.BehindCard.Nothing;
        else if (CodeWriter.Text(kept["back"]) == Appearance.BehindCard.Nothing) kept.Remove("back");
        result["pictures"] = kept;
    }

    /// <summary>
    /// v0.63: what the maker switched on in the builder stays: code doesn't show it, so an answer without it takes nothing
    /// back. The answer adds only what it says beyond what the game uses (that is on by itself).
    /// </summary>
    internal static void KeepModules(JsonObject game, JsonObject result)
    {
        if (game["modules"] is not JsonArray had) return;
        bool Holds(string key) => result[key] is JsonArray { Count: > 0 };
        var known = had.Select(m => m?.ToString() ?? "")
            .Concat(CodeWriter.Implied(Holds("variables"), Holds("teams"), result["permissions"] != null)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var kept = (JsonArray)had.DeepClone();
        foreach (var said in (result["modules"] as JsonArray ?? new JsonArray()).Select(m => m?.ToString() ?? "").Where(known.Add)) kept.Add(said);
        result["modules"] = kept;
    }

    /// <summary>Each top-level part's code (rules, variables, cells...), by the file's key and the part's place in it.</summary>
    private static Dictionary<string, List<(string Key, string Code)>> Blocks(JsonObject file)
    {
        var (code, lines) = CodeWriter.WriteWithLines(file, new CodeWriteOptions { Pictures = false, WaysToPlay = false, SafeMarks = false });
        var all = code.Replace("\r\n", "\n").Split('\n');
        var starts = lines.Where(l => l.Key.Count(c => c == '/') == 2).OrderBy(l => l.Value).ToList();
        var blocks = new Dictionary<string, List<(string, string)>>();
        for (var i = 0; i < starts.Count; i++)
        {
            var first = starts[i].Value - 1;
            var last = i + 1 < starts.Count ? starts[i + 1].Value - 1 : all.Length;
            var text = string.Join("\n", all[first..Math.Max(first, last)].Where(l => l.Trim().Length > 0 && !l.StartsWith("# ")));
            var parts = starts[i].Key.Split('/');
            if (!blocks.TryGetValue(parts[1], out var list)) blocks[parts[1]] = list = new();
            list.Add((parts[2], text));
        }

        return blocks;
    }

    private static bool IsEmpty(JsonNode? node) => node switch
    {
        null => true,
        JsonValue v => v.GetValueKind() is System.Text.Json.JsonValueKind.False or System.Text.Json.JsonValueKind.Null || v.ToString() == "",
        JsonArray a => a.Count == 0,
        JsonObject o => o.All(p => IsEmpty(p.Value)),
        _ => false,
    };

    private static CodeChangeResult Failed(int line, string message) => new(null, new() { new CodeProblem(line, message) }, new());

    /// <summary>The game's line, with what the other one no longer sets written as nothing: a setting left out of a change stays.</summary>
    private static string WithoutSettings(Part known, Part part)
    {
        if (known.Statement is not PyExprStmt { Value: PyCall old } || part.Statement is not PyExprStmt { Value: PyCall now }) return part.Text;
        var gone = old.Keywords.Select(k => k.Name).Where(name => name is not "modules" && now.Keywords.All(k => k.Name != name))
            .Select(name => $"{name}={(name is "allow_undo" or "players_choose_seats" ? "False" : "\"\"")}").ToList();
        return gone.Count == 0 ? part.Text : $"{part.Text.TrimEnd().TrimEnd(')')}, {string.Join(", ", gone)})";
    }

    private static CodeChangeResult WholeGame(JsonObject? file, string code)
    {
        var read = CodeReader.Read(code);
        if (!read.Ok) return new(null, read.Problems, new()) { Kind = "game" };
        var notes = new List<string>();
        // A whole game sent for a game with ways to play: the ways stay, laid over the new game (the checker tells what clashes)
        if (read.Game["variants"] == null && file?["variants"] is JsonArray { Count: > 0 } ways)
        {
            read.Game["variants"] = ways.DeepClone();
            notes.Add("The game's ways to play were kept: each is laid over the new game.");
        }
        // the maker's marks too (the AI is not shown them); a warning whose words changed shows again
        KeepPictures(file, read.Game);
        // v0.57: and its own files, which the AI knows by their names only
        if (read.Game["files"] is not JsonObject { Count: > 0 } && file?["files"] is JsonObject { Count: > 0 } files) read.Game["files"] = files.DeepClone();
        if (read.Game["safeChecks"] is not JsonArray { Count: > 0 } && file?["safeChecks"] is JsonArray { Count: > 0 } marks)
            read.Game["safeChecks"] = marks.DeepClone();
        // and what the game says about itself, which the AI writes beside the code
        foreach (var words in CodeWriter.Words)
            if (read.Game[words] == null && file?[words] is { } said)
                read.Game[words] = said.DeepClone();

        return new(read.Game, new(), notes) { Kind = "game" };
    }

    private static JsonObject WithoutWays(JsonObject file)
    {
        var game = (JsonObject)file.DeepClone();
        game.Remove("variants");
        return game;
    }

    // ---------------------------------------------------------------- the way to play's line

    private static (string? Name, string? Description, string? Id) WayLine(PyCall call, List<CodeProblem> problems)
    {
        string? name = null, description = null, id = null;
        if (call.Args.Count > 0 && call.Args[0] is PyConst { Kind: PyConstKind.Str } n) name = n.Value;
        if (call.Args.Count > 1 && call.Args[1] is PyConst { Kind: PyConstKind.Str } d) description = d.Value;
        foreach (var (key, value) in call.Keywords)
        {
            var text = value is PyConst { Kind: PyConstKind.Str } t ? t.Value : null;
            switch (key)
            {
                case "name": name = text; break;
                case "description": description = text; break;
                case "id": id = text; break;
                default:
                    problems.Add(new(call.Line, $"way_to_play takes its name and what it is: way_to_play(\"For 3 players\", \"Three hands, 17 cards each.\"), not {key}="));
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(name) || call.Args.Count > 2)
            problems.Add(new(call.Line, "way_to_play takes its name and what it is: way_to_play(\"For 3 players\", \"Three hands, 17 cards each.\")"));
        return (name?.Trim(), description, id);
    }

    /// <summary>A way to play's id from its name ("For 3 players" is "for-3-players"), one no other way has.</summary>
    private static string NewWayId(string name, JsonArray? ways)
    {
        var slug = new StringBuilder();
        foreach (var c in name.ToLowerInvariant())
            if (char.IsLetterOrDigit(c)) slug.Append(c);
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        var id = slug.ToString().Trim('-');
        if (id.Length == 0) id = "way";
        var taken = (ways ?? new JsonArray()).OfType<JsonObject>().Select(v => v["id"]?.ToString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unique = id;
        for (var n = 2; taken.Contains(unique); n++) unique = $"{id}-{n}";
        return unique;
    }

    // ---------------------------------------------------------------- what a statement makes

    /// <summary>The top-level statements of a file, each with what it makes and its text (its lines up to the next one).</summary>
    private static List<Part> Parts(string code, List<PyStmt> statements, PyParser parser, bool fromAnswer, List<CodeProblem> problems)
    {
        var lines = code.Split('\n');
        var parts = new List<Part>();
        var starts = statements.Select(FirstLine).ToList();
        for (var i = 0; i < statements.Count; i++)
        {
            var statement = statements[i];
            var end = i + 1 < starts.Count ? starts[i + 1] - 1 : lines.Length;
            var text = string.Join("\n", lines[(starts[i] - 1)..Math.Min(end, lines.Length)]).TrimEnd();
            var key = KeyOf(statement, parser);
            if (key == null) continue; // a note, pass
            var twice = key.Value.Group == "on_card" ? parts.Count(p => p.Group == "on_card" && p.Name == key.Value.Name) : 0;
            parts.Add(new Part
            {
                Key = twice > 0 ? $"{key.Value.Key}#{twice + 1}" : key.Value.Key, Group = key.Value.Group, Name = key.Value.Name, Text = text, Line = starts[i],
                Statement = statement, FromAnswer = fromAnswer,
            });
        }

        return parts;
    }

    private static int FirstLine(PyStmt statement) =>
        statement is PyDef { Decorators.Count: > 0 } def ? Math.Min(def.Line, def.Decorators.Min(d => d.Line)) : statement.Line;

    private static (string Key, string Group, string Name)? KeyOf(PyStmt statement, PyParser parser)
    {
        switch (statement)
        {
            case PyAssign { Target: PyName name, Value: PyCall { Name: { } kind } } when kind is "Player" or "Team" or "Cell" or "Table" or "PlayerAction":
                return ($"name:{name.Id}", kind, name.Id);
            case PyAssign { Target: PyName name }:
                return ($"name:{name.Id}", name.Id, name.Id);
            case PyAssign { Target: PyAttr { Value: PyName { Id: "game" or "player" or "team" or "card" } owner } attr }:
                return ($"var:{attr.Name}", "variable", $"{owner.Id}.{attr.Name}");
            case PyDef def:
                return ($"name:{def.Name}", CodeReader.IsRule(def) ? "rule" : "function", def.Name);
            case PyExprStmt { Value: PyConst { Kind: PyConstKind.Str } }:
            case PyPass:
                return null;
            case PyExprStmt { Value: PyCall { Name: { } call } c } when CheckCalls.Contains(call):
                return ($"check:{(c.Args.FirstOrDefault() is PyConst { Kind: PyConstKind.Str } t ? t.Value : parser.Source(c))}", "check", $"the check \"{(c.Args.FirstOrDefault() as PyConst)?.Value}\"");
            case PyExprStmt { Value: PyCall { Name: "on_card" } shown }:
                return (ShownKey(shown, parser), "on_card", ShownKey(shown, parser)[6..]);
            case PyExprStmt { Value: PyCall { Name: "extra" } e }:
                return ($"extra:{(e.Args.FirstOrDefault() as PyConst)?.Value}", "extra", $"extra(\"{(e.Args.FirstOrDefault() as PyConst)?.Value}\")");
            case PyExprStmt { Value: PyCall { Name: { } call } }:
                return ($"call:{call}", call, $"{call}(...)");
            default:
                return ($"other:{statement.Line}", "other", $"line {statement.Line}");
        }
    }

    /// <summary>
    /// What tells one value on the cards from another: its name, else the card variable it shows (on_card(this.Health) is
    /// "Health"), so an answer that writes Health's line again changes it, also from a variable to a formula named the same.
    /// </summary>
    private static string ShownKey(PyCall call, PyParser parser) => "shown:" + (
        call.Keywords.FirstOrDefault(k => k.Name == "name").Value is PyConst { Kind: PyConstKind.Str } name ? name.Value.Trim()
        : (call.Args.FirstOrDefault() ?? call.Keywords.FirstOrDefault(k => k.Name == "value").Value) switch
        {
            PyAttr { Value: PyName { Id: "this" } } variable => variable.Name.Replace('_', ' '),
            { } value => parser.Source(value),
            // v0.59: a state without a value is known by its look
            null => call.Keywords.FirstOrDefault(k => k.Name == "look").Value is { } look ? parser.Source(look) : "",
        });

    /// <summary>
    /// The part of the game an answer's part stands in for. A value shown twice (a bar and a number, or v0.61 a heart on some
    /// cards and a bar on others): the one with the same look on the same cards, else with the same look, else on the same cards.
    /// Another look on other cards is none of them: a value more.
    /// </summary>
    private static int PlaceOf(List<Part> merged, Part part)
    {
        if (part.Group != "on_card") return merged.FindIndex(p => p.Key == part.Key && !p.FromAnswer);

        static IEnumerable<string> Words(PyNode? said) => said switch
        {
            PyName name => new[] { Names.CloseNames.Fold(name.Id) },
            PyConst { Kind: PyConstKind.Str } text => new[] { Names.CloseNames.Fold(text.Value) },
            PyList list => list.Items.SelectMany(Words),
            PyTuple tuple => tuple.Items.SelectMany(Words),
            _ => Array.Empty<string>(),
        };
        static HashSet<string> Said(Part p, string setting) =>
            p.Statement is PyExprStmt { Value: PyCall c } ? Words(c.Keywords.FirstOrDefault(k => k.Name == setting).Value).ToHashSet() : new();

        var (look, cards) = (Said(part, "look"), Said(part, "cards"));
        var (best, at) = (-1, -1);
        for (var i = 0; i < merged.Count; i++)
        {
            if (merged[i].FromAnswer || merged[i].Group != part.Group || merged[i].Name != part.Name) continue;
            var (itsLook, itsCards) = (Said(merged[i], "look"), Said(merged[i], "cards"));
            var alike = (itsLook.SetEquals(look) ? 2 : 0) + (itsCards.SetEquals(cards) ? 1 : 0);
            if (alike == 0 && cards.Count > 0 && itsCards.Count > 0 && !itsCards.Overlaps(cards)) continue;
            if (alike > best) (best, at) = (alike, i);
        }

        return at;
    }

    // ---------------------------------------------------------------- remove(...)

    /// <summary>The keys remove(...) names: a thing (Battle), a rule (deal), a variable (game.Score), a check ("its text").</summary>
    private static Dictionary<string, int> Removed(List<PyStmt> removes, PyParser parser, List<CodeProblem> problems)
    {
        var keys = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var statement in removes)
        {
            var call = (PyCall)((PyExprStmt)statement).Value;
            if (call.Args.Count == 0 || call.Keywords.Count > 0)
                problems.Add(new(call.Line, "remove takes the names of what goes: remove(Battle, game.Cards_up, deal)"));
            foreach (var arg in call.Args)
            {
                var key = arg switch
                {
                    PyName name => $"name:{name.Id}",
                    PyAttr { Value: PyName { Id: "game" or "player" or "team" or "card" }, Name: var variable } => $"var:{variable}",
                    PyConst { Kind: PyConstKind.Str } text => $"check:{text.Value}", // or a value on the cards (Merge)
                    PyCall { Name: "on_card" } shown => ShownKey(shown, parser),
                    _ => null,
                };
                if (key == null) problems.Add(new(arg.Line, $"remove takes names, not {parser.Source(arg)}: remove(Battle, game.Cards_up, deal)"));
                else keys[key] = arg.Line;
            }
        }

        return keys;
    }

    // ---------------------------------------------------------------- rename(old, new)

    /// <summary>The builder's rename for what formulas name by its name; a cell or rule gets the hidden name code uses.</summary>
    private static JsonObject? Rename(JsonObject work, PyCall call, PyParser parser, List<CodeProblem> problems, List<string> notes)
    {
        const string how = "rename takes the old name and the new one: rename(Cards_Left, Score), rename(game.Phase.Draw, Drawing)";
        if (call.Args.Count != 2 || call.Keywords.Count > 0)
        {
            problems.Add(new(call.Line, how));
            return null;
        }

        static string? Word(PyNode node) => node switch
        {
            PyName n => n.Id,
            PyAttr a => a.Name,
            PyConst { Kind: PyConstKind.Str } s => s.Value,
            _ => null,
        };

        var (oldNode, newNode) = (call.Args[0], call.Args[1]);
        var to = Word(newNode);
        if (to == null || !CodeNames.IsIdentifier(to))
        {
            problems.Add(new(call.Line, $"the new name is one word of letters, digits and _: {how}"));
            return null;
        }

        CreateGame game;
        try
        {
            game = work.Deserialize<CreateGame>(CodeWriter.Web)!;
        }
        catch (JsonException e)
        {
            problems.Add(new(call.Line, $"the game does not load: {e.Message}"));
            return null;
        }

        var names = new GameNames(game, CodeWriter.PrintedSquares(game));
        // A name with spaces stays one with spaces: the person sees "Cards Left", code says Cards_Left
        string Spoken(string old) => old.Contains(' ') ? to.Replace('_', ' ') : to;

        NameChangeResult? Engine(string kind, string from, string? of = null) => NameChanges.Rename(work, kind, from, Spoken(from), of);

        NameChangeResult? done = null;
        switch (oldNode)
        {
            // game.Phase.Draw: a choice of a choice variable
            case PyAttr { Value: PyAttr { Value: PyName { Id: "game" or "player" or "team" or "card" }, Name: var holder }, Name: var choice }:
                var variable = (game.Variables ?? new()).FirstOrDefault(v => GameNames.Identifier(v.Name) == holder);
                var option = variable?.Options.FirstOrDefault(o => GameNames.Identifier(o.Name) == choice || o.Name == choice);
                if (variable == null || option == null) break;
                done = NameChanges.Rename(work, NameKinds.Choice, option.Name, Spoken(option.Name), variable.Name);
                break;
            case PyAttr { Value: PyName { Id: "game" or "player" or "team" or "card" }, Name: var variableName }:
                done = VariableRename(variableName);
                break;
            case PyName { Id: var old }:
                if (VariableRename(old) is { } byVariable)
                {
                    done = byVariable;
                    break;
                }

                if (names.Players.FirstOrDefault(p => p.Value == old) is { Value: not null } player)
                    done = Engine(NameKinds.Player, game.Players.First(p => p.Id == player.Key).Role);
                else if (names.Teams.FirstOrDefault(t => t.Value == old) is { Value: not null } team)
                    done = Engine(NameKinds.Team, game.Teams.First(t => t.Id == team.Key).Name);
                else if (names.Tables.FirstOrDefault(t => t.Value == old) is { Value: not null } table)
                    done = Engine(NameKinds.Table, table.Key);
                else if ((game.Functions ?? new()).FirstOrDefault(f => f.Name.Trim() == old) is { } function)
                    done = Engine(NameKinds.Function, function.Name);
                else if (names.Buttons.FirstOrDefault(b => b.Value == old) is { Value: not null } button)
                {
                    // a button's name is its own setting; rules keep it by its id
                    var buttons = (JsonArray)work["manualTriggers"]!;
                    var entry = buttons.OfType<JsonObject>().First(b => CodeWriter.Int(b["id"]) == button.Key);
                    entry["name"] = Spoken(entry["name"]?.ToString() ?? old);
                    return work;
                }
                else if (names.Cells.FirstOrDefault(c => c.Value == old) is { Value: not null } cell)
                {
                    var grid = work["grid"] as JsonObject ?? (JsonObject)(work["grid"] = new JsonObject());
                    var key = cell.Key.ToString(CultureInfo.InvariantCulture);
                    if (grid[key] is not JsonObject square) grid[key] = square = new JsonObject { ["id"] = cell.Key };
                    square["name"] = to;
                    return work;
                }
                else if (names.Rules.FirstOrDefault(r => r.Value == old) is { Value: not null } rule)
                {
                    var index = game.Rules.IndexOf(rule.Key);
                    ((JsonArray)work["rules"]!)[index]!["name"] = to;
                    return work;
                }

                break;
        }

        NameChangeResult? VariableRename(string identifier)
        {
            var found = (game.Variables ?? new()).FirstOrDefault(v => GameNames.Identifier(v.Name) == identifier || v.Name == identifier);
            if (found != null) return NameChanges.Rename(work, NameKinds.Variable, found.Name, Spoken(found.Name));
            // v0.60: a timer is named on its owner too
            return (game.Timers ?? new()).FirstOrDefault(t => GameNames.Identifier(t.Name) == identifier || t.Name == identifier) is { } timer
                ? NameChanges.Rename(work, NameKinds.Timer, timer.Name, Spoken(timer.Name)) : null;
        }

        if (done == null)
        {
            problems.Add(new(call.Line, $"the game has nothing named {parser.Source(oldNode)}: {how}"));
            return null;
        }

        if (done.Game == null)
        {
            problems.AddRange(done.Problems.Select(p => new CodeProblem(call.Line, p)));
            return null;
        }

        notes.AddRange(done.Unsure);
        return done.Game;
    }

    // ---------------------------------------------------------------- board(...) and cells placed

    /// <summary>
    /// The builder's cell moves, when the answer resizes the board or places a cell of the game elsewhere: every cell
    /// keeps its row and column unless the answer places it, and every number naming a cell follows (formulas,
    /// settings, variables). Null when nothing moves.
    /// </summary>
    private static (JsonObject Game, Dictionary<int, int> Places)? Move(JsonObject work, List<Part> answer, Dictionary<string, int> removed,
        HashSet<string> gone, bool withWays, List<CodeProblem> problems, List<string> notes)
    {
        var oldWidth = CodeWriter.Int(work["width"]) ?? 0;
        var oldHeight = CodeWriter.Int(work["height"]) ?? 0;
        var board = answer.FirstOrDefault(p => p.Key == "call:board");
        var (width, height) = (oldWidth, oldHeight);
        if (board?.Statement is PyExprStmt { Value: PyCall call })
        {
            int? Number(string key, int at) =>
                (call.Keywords.FirstOrDefault(k => k.Name == key).Value ?? (call.Args.Count > at ? call.Args[at] : null)) is PyConst { Kind: PyConstKind.Num } n &&
                int.TryParse(n.Value, out var v) ? v : null;
            height = Number("rows", 0) ?? height;
            width = Number("columns", 1) ?? width;
            if (Math.Max(width, height) > CodeReader.MostSquares) return null; // the reader tells
        }

        CreateGame game;
        try
        {
            game = work.Deserialize<CreateGame>(CodeWriter.Web)!;
        }
        catch (JsonException)
        {
            return null; // the reader tells what is wrong
        }

        var names = new GameNames(game, CodeWriter.PrintedSquares(game));
        var cells = CodeWriter.CellSquares(game).ToHashSet();
        var moves = new Dictionary<int, int>();
        foreach (var part in answer.Where(p => p.Group == "Cell"))
        {
            var number = names.Cells.FirstOrDefault(c => c.Value == part.Name && cells.Contains(c.Key));
            if (number.Value == null) continue; // a new cell
            var placed = (PyCall)((PyAssign)part.Statement).Value;
            int? Place(string key) => placed.Keywords.FirstOrDefault(k => k.Name == key).Value is PyConst { Kind: PyConstKind.Num } n &&
                                      int.TryParse(n.Value, out var v) ? v : null;
            if (Place("row") is not { } row || Place("column") is not { } column) continue; // the reader says what is missing
            if (row < 1 || column < 1 || row > height || column > width) continue; // the reader says it is off the board
            var to = (row - 1) * width + column - 1;
            var same = number.Key / Math.Max(oldWidth, 1) * width + number.Key % Math.Max(oldWidth, 1);
            if (to != same || number.Key % Math.Max(oldWidth, 1) >= width || number.Key / Math.Max(oldWidth, 1) >= height) moves[number.Key] = to;
        }

        if (moves.Count == 0 && width == oldWidth && height == oldHeight) return null;

        // A cell the answer takes out leaves first, so nothing is moved onto it or for it; a cell the answer sends
        // again is moved as one square (its line gives its area), so its old area is in nobody's way
        work = (JsonObject)work.DeepClone();
        var resent = answer.Where(p => p.Group == "Cell").Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        // (the squares its area covered are Not used: no plain cell comes out from under it)
        foreach (var (number, name) in names.Cells)
        {
            if (work["grid"] is not JsonObject grid) break;
            var key = number.ToString(CultureInfo.InvariantCulture);
            var isRemoved = removed.ContainsKey($"name:{name}");
            if (!isRemoved && !resent.Contains(name)) continue;
            var square = grid[key] as JsonObject;
            var last = CodeWriter.Int(square?["mergeTo"]) ?? number;
            var w = Math.Max(oldWidth, 1);
            if (last > number && last % w >= number % w)
                for (var r = number / w; r <= last / w; r++)
                for (var c = number % w; c <= last % w; c++)
                    if (r * w + c != number)
                        grid[(r * w + c).ToString(CultureInfo.InvariantCulture)] = new JsonObject { ["id"] = r * w + c, ["unused"] = true };
            if (isRemoved)
            {
                grid[key] = new JsonObject { ["id"] = number, ["unused"] = true };
                gone.Add($"name:{name}");
            }
            else square?.Remove("mergeTo");
        }

        var result = withWays ? VariantMerge.MoveCells(work, moves, width, height) : CellMoves.Apply(work, moves, width, height);
        if (result.Game == null)
        {
            var line = board?.Line ?? answer.FirstOrDefault(p => p.Group == "Cell")?.Line ?? 1;
            problems.AddRange(result.Problems.Select(p => new CodeProblem(line, p)));
            return null;
        }

        notes.AddRange(result.Unsure);
        return (result.Game, result.Places);
    }

    // ---------------------------------------------------------------- laying the answer over the game's code

    /// <summary>
    /// The rules the answer replaces or takes out lose their steps before the game is written, so a cell or a name
    /// only they used is no problem: the answer's text takes their place.
    /// </summary>
    private static void Blank(JsonObject game, List<Part> answer, Dictionary<string, int> removed)
    {
        if (game["rules"] is not JsonArray rules) return;
        CreateGame typed;
        try
        {
            typed = game.Deserialize<CreateGame>(CodeWriter.Web)!;
        }
        catch (JsonException)
        {
            return;
        }

        var names = new GameNames(typed, CodeWriter.PrintedSquares(typed));
        var replaced = answer.Select(p => p.Key).Concat(removed.Keys).ToHashSet(StringComparer.Ordinal);
        for (var r = 0; r < typed.Rules.Count && r < rules.Count; r++)
        {
            if (!names.Rules.TryGetValue(typed.Rules[r], out var name) || !replaced.Contains($"name:{name}")) continue;
            var blank = new JsonObject { ["name"] = name, ["triggers"] = new JsonArray(), ["actions"] = new JsonArray() };
            if (rules[r]?["id"] is { } id) blank["id"] = id.DeepClone();
            rules[r] = blank;
        }
    }

    private static List<Part> Merge(List<Part> game, List<Part> answer, Dictionary<string, int> removed, HashSet<string> gone,
        List<CodeProblem> problems, Dictionary<string, string> described)
        // described: rules the answer sent again without the description line the game's have (def name: description)
    {
        var merged = game.ToList();
        foreach (var (key, line) in removed)
        {
            var index = merged.FindIndex(p => p.Key == key);
            if (index < 0 && key.StartsWith("check:", StringComparison.Ordinal)) index = merged.FindIndex(p => p.Key == "shown:" + key[6..]);
            if (index < 0 && gone.Contains(key)) continue; // a cell the board's move took out already
            if (index < 0) problems.Add(new(line, $"the game has no {key[(key.IndexOf(':') + 1)..]} to remove"));
            else merged.RemoveAt(index);
        }

        var lastOf = new Dictionary<string, Part>(StringComparer.Ordinal); // the answer's last part of each kind, where it went
        foreach (var part in answer)
        {
            if (part.Group == "other")
            {
                merged.Add(part); // the reader says what it is
                continue;
            }

            if (part.Group == "rule") Unplace(part);
            var at = PlaceOf(merged, part);
            if (at >= 0 && part.Key == "call:game")
            {
                // v0.58: each setting it writes, the others stay: the reader reads both lines, the answer's last
                merged.Insert(at + 1, part);
                continue;
            }

            if (at >= 0)
            {
                CarryId(merged[at], part);
                if (part.Statement is PyDef mine && Doc(mine) == null && merged[at].Statement is PyDef theirs && Doc(theirs) is { } doc)
                    described[mine.Name] = doc;
                merged[at] = part;
                lastOf[part.Group] = part;
                continue;
            }

            if (part.Group == "rule")
            {
                var (index, problem) = RulePlace(merged, part);
                if (problem != null) problems.Add(new(part.Line, problem));
                merged.Insert(index, part);
                continue;
            }

            // a new thing: after the answer's thing before it, else after the last of its kind, else before the rules
            var last = lastOf.TryGetValue(part.Group, out var before) ? merged.IndexOf(before) : merged.FindLastIndex(p => p.Group == part.Group);
            lastOf[part.Group] = part;
            if (last < 0) last = merged.FindIndex(p => p.Group == "rule") - 1;
            if (last < -1) last = merged.Count - 1;
            merged.Insert(last + 1, part);
        }

        // a plain square of the game (no label, no name) under a cell the answer places is part of that cell now
        var areas = answer.Where(p => p.Group == "Cell").Select(p => Area(((PyAssign)p.Statement).Value as PyCall)).OfType<(int, int, int, int)>().ToList();
        merged.RemoveAll(p => !p.FromAnswer && p.Group == "Cell" && System.Text.RegularExpressions.Regex.IsMatch(p.Name, @"^r\d+c\d+$") &&
                              Area(((PyAssign)p.Statement).Value as PyCall) is var (row, column, _, _) &&
                              areas.Any(a => row >= a.Item1 && row < a.Item1 + a.Item3 && column >= a.Item2 && column < a.Item2 + a.Item4));

        // after board(...), a square no cell line takes is Not used, as in a whole file: a plain square (no label, no
        // name) of the game goes, unless a rule or a thing names it
        if (answer.Any(p => p.Key == "call:board"))
        {
            var text = string.Join("\n", merged.Where(p => p.Group != "Cell").Select(p => p.Text));
            merged.RemoveAll(p => !p.FromAnswer && p.Group == "Cell" && System.Text.RegularExpressions.Regex.IsMatch(p.Name, @"^r\d+c\d+$") &&
                                  !System.Text.RegularExpressions.Regex.IsMatch(text, $@"\b{p.Name}\b"));
        }

        return merged;
    }

    /// <summary>A cell line's row, column, height and width (tall, wide).</summary>
    private static (int Row, int Column, int Tall, int Wide)? Area(PyCall? call)
    {
        int? Get(string key) => call?.Keywords.FirstOrDefault(k => k.Name == key).Value is PyConst { Kind: PyConstKind.Num } n &&
                                int.TryParse(n.Value, out var v) ? v : null;
        return Get("row") is { } row && Get("column") is { } column ? (row, column, Get("tall") ?? 1, Get("wide") ?? 1) : null;
    }

    /// <summary>@after(...) and @before(...) say where a rule goes; the reader never sees them (their lines leave the text).</summary>
    private static void Unplace(Part part)
    {
        var lines = part.Text.Split('\n').ToList();
        var kept = new List<string>();
        var dropped = 0;
        foreach (var line in lines)
        {
            var trimmed = line.TrimStart();
            if (kept.All(k => k.TrimStart().StartsWith('@') || k.TrimStart().StartsWith('#') || k.Trim().Length == 0) &&
                (trimmed.StartsWith("@after(", StringComparison.Ordinal) || trimmed.StartsWith("@before(", StringComparison.Ordinal)))
            {
                dropped++;
                if (kept.Count == 0) part.Added--; // a line gone above the rest: the answer's lines are one further down
                continue;
            }

            kept.Add(line);
        }

        if (dropped > 0) part.Text = string.Join("\n", kept);
    }

    /// <summary>Where a new rule goes: after or before the rule its @after / @before names, else at the end.</summary>
    private static (int Index, string? Problem) RulePlace(List<Part> merged, Part part)
    {
        var def = (PyDef)part.Statement;
        var end = merged.FindLastIndex(p => p.Group == "rule") + 1;
        if (end == 0) end = merged.Count;
        foreach (var decorator in def.Decorators)
        {
            if (decorator is not PyCall { Name: "after" or "before" } place) continue;
            var other = place.Args.FirstOrDefault() as PyName;
            var index = other == null ? -1 : merged.FindIndex(p => p.Group == "rule" && p.Name == other.Id);
            if (index < 0)
                return (end, $"@{place.Name}(...) names a rule of the game: @{place.Name}(deal); the game has no rule {(other?.Id ?? "there")}");
            return (place.Name == "after" ? index + 1 : index, null);
        }

        return (end, null);
    }

    private static string? Doc(PyDef rule) => rule.Body.FirstOrDefault() is PyExprStmt { Value: PyConst { Kind: PyConstKind.Str } text } ? text.Value : null;

    /// <summary>A thing the answer writes again without its id keeps the game's id, so a way to play or the rules naming it by id stay right.</summary>
    private static void CarryId(Part game, Part answer)
    {
        PyCall? Call(Part p) => p.Statement switch
        {
            PyAssign { Value: PyCall c } => c,
            PyExprStmt { Value: PyCall { Name: "on_card" } c } => c,
            PyDef d => d.Decorators.OfType<PyCall>().FirstOrDefault(x => x.Name == "function"),
            _ => null,
        };

        if (answer.Group is not ("Player" or "Team" or "Table" or "PlayerAction" or "variable" or "function" or "on_card")) return;
        if (Call(game)?.Keywords.FirstOrDefault(k => k.Name == "id").Value is not { } id) return;
        var call = Call(answer);
        if (call?.Keywords.Any(k => k.Name == "id") == true) return;
        var idText = id is PyUnary { Operand: PyConst minus } ? $"-{minus.Value}" : (id as PyConst)?.Value;
        if (idText == null) return;

        if (call == null)
        {
            if (answer.Statement is not PyDef) return;
            answer.Text = $"@function(id={idText})\n{answer.Text}";
            answer.Added = 1;
            return;
        }

        // the id goes just before the call's last bracket, on the line where that bracket is
        var lines = answer.Text.Split('\n').ToList();
        var at = LastBracket(lines);
        if (at.Line < 0) return;
        var line = lines[at.Line];
        var before = line[..at.Column].TrimEnd();
        // (over several lines the bracket often stands alone: what comes before it is on a line above, comments aside)
        var last = before;
        for (var l = at.Line - 1; last.Length == 0 && l >= 0; l--)
        {
            var hash = CommentStart(lines[l]);
            last = (hash >= 0 ? lines[l][..hash] : lines[l]).TrimEnd();
        }

        var separator = last.EndsWith('(') || last.EndsWith(',') ? "" : ", ";
        lines[at.Line] = before + separator + $"id={idText}" + line[at.Column..];
        answer.Text = string.Join("\n", lines);
    }

    /// <summary>Where the call's closing bracket is in the part's text (line in the text, column).</summary>
    private static (int Line, int Column) LastBracket(List<string> lines)
    {
        // the call ends the assignment: its bracket is the last ")" of the statement's code (comments aside)
        for (var l = lines.Count - 1; l >= 0; l--)
        {
            var text = lines[l];
            var hash = CommentStart(text);
            var code = hash >= 0 ? text[..hash] : text;
            var bracket = code.LastIndexOf(')');
            if (bracket >= 0) return (l, bracket);
        }

        return (-1, -1);
    }

    /// <summary>Where a line's comment starts (a # outside quotes), or -1.</summary>
    private static int CommentStart(string line)
    {
        char? quote = null;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quote != null)
            {
                if (c == '\\') i++;
                else if (c == quote) quote = null;
            }
            else if (c is '"' or '\'') quote = c;
            else if (c == '#') return i;
        }

        return -1;
    }

    private sealed record Span(int From, int To, Part Part);

    private static (string Text, List<Span> Spans) Compose(List<Part> parts)
    {
        var text = new StringBuilder();
        var spans = new List<Span>();
        var line = 1;
        foreach (var part in parts)
        {
            var count = part.Text.Split('\n').Length;
            text.Append(part.Text).Append("\n\n");
            spans.Add(new Span(line, line + count - 1, part));
            line += count + 1;
        }

        return (text.ToString(), spans);
    }

    /// <summary>A problem of the whole told where the answer can act on it: its own line, or the game's part it is about.</summary>
    private static CodeProblem Told(CodeProblem problem, List<Span> spans)
    {
        var span = spans.FirstOrDefault(s => problem.Line >= s.From && problem.Line <= s.To);
        if (span == null) return new CodeProblem(0, problem.Message);
        if (span.Part.FromAnswer)
            return new CodeProblem(Math.Max(span.Part.Line, span.Part.Line + problem.Line - span.From - span.Part.Added), problem.Message);
        return new CodeProblem(0, $"in the game's {span.Part.Name} (not in your answer): {problem.Message}. Send {span.Part.Name} again, changed, or remove it");
    }
}

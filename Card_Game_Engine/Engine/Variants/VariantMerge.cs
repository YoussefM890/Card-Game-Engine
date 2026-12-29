using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Simulation;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.CreateGame.Classes;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Variants;

/// <summary>One other way to play a game: a name and what differs from the game itself.</summary>
public class GameVariant
{
    /// <summary>Short and stable ("3p", "teams"): rooms and links name the variant by it.</summary>
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";
    public string? Description { get; set; }

    /// <summary>What differs: the shape of a game file, holding only the differences (see <see cref="VariantMerge"/>).</summary>
    public JsonObject? Changes { get; set; }
}

/// <param name="Game">The game to play (null with <see cref="Problems"/>).</param>
/// <param name="Problems">Why there is no game: an unknown variant, cells that can't move.</param>
/// <param name="Warnings">What a person should look at: the game was changed where the variant changes it too.</param>
public sealed record VariantResult(JsonObject? Game, List<string> Problems, List<string> Warnings)
{
    /// <summary>Where each cell of the game is in the variant (old number, new number), when the variant moves cells.</summary>
    public Dictionary<int, int>? Places { get; init; }
}

/// <param name="Changes">What differs (null with <see cref="Problems"/>).</param>
/// <param name="Game">The game itself, with the ids it was given so the changes can name its parts.</param>
public sealed record VariantDiff(JsonObject? Changes, JsonObject Game, List<string> Problems);

/// <summary>
/// Game variants (v0.43): a variant is saved as its differences from the game, never as a second full game, so a
/// fix to the game reaches every variant. This lays the differences over the game (<see cref="Resolve"/>) and
/// works them out from two games (<see cref="Diff"/>). It knows nothing about cards or rules: it merges JSON, so
/// a new part of a game file is covered the day it is added.
///
/// The differences ("changes") have the shape of a game file:
/// - a plain value or a plain list replaces the game's ("name", a rule's "actions", "startingDeck");
/// - an object is merged field by field ("board", "grid" and each of its cells, "permissions"); null removes a field;
/// - the lists whose parts have an id (<see cref="Lists"/>: players, teams, variables, buttons, rules and their
///   inner rules, permission lines, tests, tables and their rows) are merged part by part: a part with a known id is merged field by
///   field, { "id": 4, "remove": true } takes one out, and a part with a new id is added, at the end or after
///   the part named by "after" ("after": "start" puts it first). "rulesOrder": [3, 1, 2] gives a whole new order;
/// - "cells" with "width" and "height" moves cells first (<see cref="CellMoves"/>): every rule of the game that
///   names a moved cell follows, so a variant on another board repeats none of them.
/// A changed part may carry "was", a short print of the game's part when the variant was made: when the game's
/// part has changed since, or is gone, the result says so (<see cref="VariantResult.Warnings"/>). A part the
/// variant adds may carry "was": "new": when the game has since got a part of its own with that id, the result
/// says that too.
/// </summary>
public static class VariantMerge
{
    /// <summary>The lists merged part by part, with what one part is called. A rule's inner rules are "rules" too.</summary>
    private static readonly Dictionary<string, string> Lists = new()
    {
        ["players"] = "player", ["teams"] = "team", ["variables"] = "variable", ["manualTriggers"] = "button",
        ["rules"] = "rule", ["tests"] = "test", ["permissions.entries"] = "permission line",
        // v0.45: a variant changes one table, and one row of it ("3 players" takes a seat's row out)
        ["tables"] = "table", ["tables.rows"] = "row",
        // v0.47: a variant changes one of the game's own functions
        ["functions"] = "function",
        // v0.55: a variant changes one value shown on the cards
        ["cardShows"] = "value on the cards",
        // v0.60: a variant changes one of the game's timers (a quick game: 10 seconds a turn)
        ["timers"] = "timer",
    };

    /// <summary>The lists whose parts get an id when they have none (the others always had one).</summary>
    private static readonly string[] NeedIds = { "tests", "permissions.entries", "functions", "cardShows", "timers" };

    private const string Remove = "remove", After = "after", Was = "was", Start = "start", Order = "Order";

    /// <summary>The "was" of a part the variant adds: the game had no such part when the variant was made.</summary>
    private const string New = "new";

    // ------------------------------------------------------------------ laying a variant over the game

    /// <summary>The game a room plays: the file's own game, or with one of its variants laid over it.</summary>
    public static VariantResult Resolve(JsonObject file, string? variantId)
    {
        var game = (JsonObject)file.DeepClone();
        RuleFormat.Upgrade(game); // v0.52: an older file (and its ways to play) in the one-list shape
        var variants = game["variants"] as JsonArray;
        game.Remove("variants");
        if (string.IsNullOrWhiteSpace(variantId)) return new(game, new(), new());

        var variant = variants?.OfType<JsonObject>().FirstOrDefault(v => v["id"]?.ToString() == variantId);
        if (variant == null) return new(null, new() { $"This game has no variant \"{variantId}\"." }, new());
        return Apply(game, variant["changes"] as JsonObject ?? new JsonObject());
    }

    /// <summary>The game with these differences laid over it. The game given is not changed.</summary>
    public static VariantResult Apply(JsonObject game, JsonObject changes)
    {
        var warnings = new List<string>();
        game = (JsonObject)game.DeepClone();
        RuleFormat.Upgrade(game);
        changes = (JsonObject)changes.DeepClone();

        // Cells move only when the variant says so ("cells": {} is enough for a new size alone). A width or height
        // without it is a plain value: the variant then spells its board and rules out itself.
        Dictionary<int, int>? places = null;
        if (changes["cells"] is JsonObject)
        {
            var moved = CellMoves.Apply(game, Moves(changes["cells"]), Int(changes["width"]), Int(changes["height"]));
            if (moved.Game == null) return new(null, moved.Problems, warnings);
            game = moved.Game;
            warnings.AddRange(moved.Unsure);
            places = moved.Places;
            foreach (var key in new[] { "cells", "width", "height" }) changes.Remove(key);
        }

        // No cell moved: each is where it was (the builder follows the cells of the game from here on)
        places ??= CellMoves.Apply(game, new Dictionary<int, int>()).Places;
        Merge(game, changes, "", warnings);
        RuleFormat.Upgrade(game); // v0.52: a part the variant adds in an older shape reads as the game does
        return new(game, new(), warnings) { Places = places };
    }

    private static Dictionary<int, int> Moves(JsonNode? cells) =>
        (cells as JsonObject ?? new JsonObject())
        .Where(c => int.TryParse(c.Key, out _) && Int(c.Value) != null)
        .ToDictionary(c => int.Parse(c.Key, CultureInfo.InvariantCulture), c => Int(c.Value)!.Value);

    private static string Path(string path, string key) => path is "" or "rules" && key == "rules" ? key : path == "" ? key : $"{path}.{key}";

    private static void Merge(JsonObject target, JsonObject changes, string path, List<string> warnings)
    {
        var orders = new List<(string Key, JsonArray Ids)>();
        JsonArray? innerChanges = null;
        foreach (var (key, value) in changes.ToList())
        {
            // v0.52: a rule's "rules" in a change are its inner rules by id, wherever they sit in its list
            if (path == "rules" && key == "rules" && value is JsonArray inner)
            {
                innerChanges = inner;
                continue;
            }

            var here = Path(path, key);
            if (key.EndsWith(Order) && Lists.ContainsKey(Path(path, key[..^Order.Length])) && value is JsonArray ids)
                orders.Add((key[..^Order.Length], ids));
            else if (value == null)
                target.Remove(key);
            else if (path == "rules" && key == "actions" && value is JsonArray items && target[key] is JsonArray theirs)
                target[key] = ItemsWithInnerRules(items, theirs, warnings);
            else if (Lists.TryGetValue(here, out var part) && value is JsonArray parts)
                MergeList(target, key, parts, here, part, warnings);
            else if (value is JsonObject fields && target[key] is JsonObject existing)
            {
                Merge(existing, fields, here, warnings);
                if (path == "grid") UseDescribedCell(existing, fields);
            }
            else
                target[key] = value.DeepClone();
        }

        foreach (var (key, ids) in orders)
        {
            if (target[key] is not JsonArray list) continue;
            var rest = list.ToList();
            list.Clear();
            foreach (var id in ids)
                if (rest.FirstOrDefault(p => SameId(p, id)) is { } named)
                {
                    rest.Remove(named);
                    list.Add(named);
                }

            foreach (var other in rest) list.Add(other);
        }

        if (innerChanges != null) MergeInnerRules(target, innerChanges, warnings);
    }

    /// <summary>
    /// v0.52: a rule's list given whole by a variant. An inner rule in it that names only its id (or its id and some
    /// fields) is the game's inner rule with that id, with those fields merged in: so a variant that changes a rule's
    /// actions keeps the game's inner rules (their cells moved with the board) without copying them.
    /// </summary>
    private static JsonArray ItemsWithInnerRules(JsonArray items, JsonArray theirs, List<string> warnings)
    {
        JsonObject? Theirs(JsonNode? id, JsonArray list)
        {
            foreach (var item in list.OfType<JsonObject>())
            {
                if (item["rule"] is JsonObject inner && SameId(inner, id)) return inner;
                if (item["rule"] == null && item["actions"] is JsonArray block && Theirs(id, block) is { } found) return found;
            }

            return null;
        }

        JsonArray Fill(JsonArray list)
        {
            var result = new JsonArray();
            foreach (var node in list)
            {
                var copy = node?.DeepClone();
                if (copy is JsonObject item && item["rule"] is JsonObject inner && inner["id"] is { } id && Theirs(id, theirs) is { } game)
                {
                    var merged = (JsonObject)game.DeepClone();
                    inner.Remove("id");
                    Merge(merged, inner, "rules", warnings);
                    item["rule"] = merged;
                }
                else if (copy is JsonObject block && block["rule"] == null && block["actions"] is JsonArray blockItems)
                    block["actions"] = Fill(blockItems);

                result.Add(copy);
            }

            return result;
        }

        return Fill(items);
    }

    /// <summary>
    /// v0.52: changes to a rule's inner rules by id: each is found in the rule's list (inside its blocks too) and merged
    /// field by field, or taken out ("remove"); a new one goes at the end of the list.
    /// </summary>
    private static void MergeInnerRules(JsonObject rule, JsonArray changes, List<string> warnings)
    {
        if (rule["actions"] is not JsonArray items) rule["actions"] = items = new JsonArray();

        (JsonArray List, JsonObject Item)? Find(JsonArray list, JsonNode? id)
        {
            foreach (var item in list.OfType<JsonObject>())
            {
                if (item["rule"] is JsonObject inner && SameId(inner, id)) return (list, item);
                if (item["rule"] == null && item["actions"] is JsonArray block && Find(block, id) is { } found) return found;
            }

            return null;
        }

        foreach (var change in changes.OfType<JsonObject>())
        {
            var found = Find(items, change["id"]);
            if (IsTrue(change[Remove]))
            {
                if (found is { } gone) gone.List.Remove(gone.Item);
                continue;
            }

            if (found is { } at && at.Item["rule"] is JsonObject existing)
            {
                var fields = (JsonObject)change.DeepClone();
                fields.Remove(Was);
                fields.Remove(After);
                Merge(existing, fields, "rules", warnings);
                continue;
            }

            var added = (JsonObject)change.DeepClone();
            foreach (var key in new[] { Was, After, Remove }) added.Remove(key);
            items.Add(new JsonObject { ["rule"] = added });
        }
    }

    /// <summary>What only a cell in use has: a variant that gives a cell one of these means to use it.</summary>
    private static readonly string[] UsedCellFields = { "label", "layout", "lastCard", "take", "reorder", "outline", "shownWhen", "mergeTo", "visibility", "visibleTo", "visibleToTeams" };

    /// <summary>
    /// v0.46: a cell the variant describes (a label, a layout, who sees it) without a word on "unused" is a cell
    /// it uses, even where the game marks it not used: nobody labels a cell to leave it empty, and the "unused"
    /// it would keep comes from a part of the game the variant never names (a grouped "0-6" in the AI's copy).
    /// </summary>
    private static void UseDescribedCell(JsonObject cell, JsonObject changes)
    {
        if (changes.ContainsKey("unused") || cell["unused"]?.GetValueKind() != JsonValueKind.True) return;
        if (UsedCellFields.Any(f => changes[f] is not null)) cell["unused"] = false; // null takes a field away: not a description
    }

    private static void MergeList(JsonObject holder, string key, JsonArray changes, string path, string part, List<string> warnings)
    {
        if (holder[key] is not JsonArray list) holder[key] = list = new JsonArray();
        // v0.46: an empty list takes every part away (the app never writes one for "no change": it leaves the list
        // out). Opus wrote "entries": [] to drop a game's permission lines, and they all stayed.
        if (changes.Count == 0)
        {
            list.Clear();
            return;
        }

        foreach (var change in changes.OfType<JsonObject>())
        {
            var id = change["id"];
            var index = IndexOf(list, id);
            var existing = index >= 0 ? list[index] as JsonObject : null;
            var was = change[Was]?.ToString();

            if (existing == null && (IsTrue(change[Remove]) || was is not (null or New)))
            {
                warnings.Add($"A variant changes {part} {id?.ToJsonString()}, which the game no longer has: that change was left out.");
                continue;
            }

            if (IsTrue(change[Remove]))
            {
                list.RemoveAt(index);
                continue;
            }

            var fields = (JsonObject)change.DeepClone();
            var after = fields[After];
            fields.Remove(After);
            fields.Remove(Was);
            if (existing != null)
            {
                if (was == New)
                    warnings.Add($"The game now has its own {Named(part, existing)}, under the number of one this variant added: in the variant the two became one. Check that the variant still does what it should.");
                else if (was != null && was != Print(existing, path) && was != Print(existing, path, asWritten: true))
                    warnings.Add($"The game's {Named(part, existing)} was changed after a variant changed it too: check that the variant still does what it should.");
                Merge(existing, fields, path, warnings);
                continue;
            }

            var at = after == null ? list.Count
                : after.ToString() == Start ? 0
                : IndexOf(list, after) is var found and >= 0 ? found + 1
                : list.Count;
            list.Insert(at, fields);
        }
    }

    // ------------------------------------------------------------------ working the differences out

    /// <summary>
    /// What differs between a game and another full game made from it, so that <see cref="Apply"/> gives that
    /// other game back. Parts are matched by id: rules, permission lines and tests are given ids first where they
    /// have none (the game comes back with them, and must be saved with them).
    /// </summary>
    /// <param name="cells">The cells that moved between the two boards (old number, new number).</param>
    public static VariantDiff Diff(JsonObject game, JsonObject other, IReadOnlyDictionary<int, int>? cells = null)
    {
        game = (JsonObject)game.DeepClone();
        other = (JsonObject)other.DeepClone();
        game.Remove("variants");
        other.Remove("variants");
        RuleFormat.Upgrade(game);
        RuleFormat.Upgrade(other);
        EnsureIds(game);
        EnsureIds(other, game);

        var changes = new JsonObject();
        var from = game;
        var (width, height) = (Int(other["width"]), Int(other["height"]));
        // A cell that only keeps its row and column needs no line in the list
        var (oldWidth, newWidth) = (Int(game["width"]) ?? 1, width ?? 1);
        cells = (cells ?? new Dictionary<int, int>())
            .Where(c => c.Value != c.Key / Math.Max(oldWidth, 1) * newWidth + c.Key % Math.Max(oldWidth, 1))
            .ToDictionary(c => c.Key, c => c.Value);
        if (cells.Count > 0 || width != Int(game["width"]) || height != Int(game["height"]))
        {
            // When the game's cells can't follow (a rule of the game names a cell the variant dropped), the
            // variant spells its board and rules out instead: bigger, and still right.
            var moved = CellMoves.Apply(game, cells, width, height);
            if (moved.Game != null)
            {
                from = moved.Game;
                var map = new JsonObject();
                foreach (var (old, now) in cells.OrderBy(c => c.Key)) map[old.ToString(CultureInfo.InvariantCulture)] = now;
                changes["cells"] = map;
                if (width != Int(game["width"])) changes["width"] = width;
                if (height != Int(game["height"])) changes["height"] = height;
            }
        }

        var found = Differences(from, other, "");
        foreach (var (key, value) in found.ToList())
        {
            found.Remove(key); // a value has one holder at a time
            changes[key] = value;
        }

        return new(changes, game, new());
    }

    private static JsonObject Differences(JsonObject from, JsonObject to, string path)
    {
        var changes = new JsonObject();
        foreach (var (key, value) in from)
            if (value != null && to[key] == null)
                changes[key] = null;

        foreach (var (key, value) in to)
        {
            if (value == null) continue;
            var here = Path(path, key);
            var old = from[key];
            if (old == null)
                changes[key] = value.DeepClone();
            else if (path == "rules" && key == "actions" && old is JsonArray oldItems && value is JsonArray items)
                RuleListDifferences(oldItems, items, changes);
            else if (Lists.ContainsKey(here) && old is JsonArray oldParts && value is JsonArray parts)
            {
                var (list, order) = ListDifferences(oldParts, parts, here);
                if (list.Count > 0) changes[key] = list;
                if (order != null) changes[key + Order] = order;
            }
            else if (old is JsonObject oldFields && value is JsonObject fields)
            {
                if (Differences(oldFields, fields, here) is { Count: > 0 } inner) changes[key] = inner;
            }
            else if (!Same(old, value))
                changes[key] = value.DeepClone();
        }

        return changes;
    }

    /// <summary>
    /// v0.52: what differs in a rule's list. The list itself is written only when its order or its steps differ, with
    /// each inner rule the game already has named by its id alone (a new one in full); what changed inside an inner
    /// rule the game has is written apart, under "rules" by id, as before inner rules sat in the list.
    /// </summary>
    private static void RuleListDifferences(JsonArray from, JsonArray to, JsonObject changes)
    {
        var old = new List<JsonObject>();
        void Collect(JsonArray list)
        {
            foreach (var item in list.OfType<JsonObject>())
                if (item["rule"] is JsonObject inner) old.Add(inner);
                else if (item["actions"] is JsonArray block) Collect(block);
        }

        Collect(from);
        JsonObject? Old(JsonNode? id) => id == null ? null : old.FirstOrDefault(r => SameId(r, id));

        var inner = new JsonArray();
        JsonArray Skeleton(JsonArray list, bool all)
        {
            var result = new JsonArray();
            foreach (var node in list)
            {
                var copy = node?.DeepClone();
                if (copy is JsonObject item && item["rule"] is JsonObject rule && (all || Old(rule["id"]) != null))
                {
                    if (!all && Old(rule["id"]) is { } was && Differences(was, rule, "rules") is { Count: > 0 } fields)
                    {
                        var change = new JsonObject { ["id"] = rule["id"]?.DeepClone(), [Was] = Print(was, "rules") };
                        foreach (var (key, value) in fields.ToList())
                        {
                            fields.Remove(key);
                            change[key] = value;
                        }

                        inner.Add(change);
                    }

                    item["rule"] = new JsonObject { ["id"] = rule["id"]?.DeepClone() };
                }
                else if (copy is JsonObject block && block["rule"] == null && block["actions"] is JsonArray blockItems)
                    block["actions"] = Skeleton(blockItems, all);

                result.Add(copy);
            }

            return result;
        }

        var before = Skeleton(from, true);
        var after = Skeleton(to, false);
        if (!Same(before, after)) changes["actions"] = after;
        if (inner.Count > 0) changes["rules"] = inner;
    }

    private static (JsonArray Changes, JsonArray? Order) ListDifferences(JsonArray from, JsonArray to, string path)
    {
        var changes = new JsonArray();
        var order = from.Where(p => IndexOf(to, p?["id"]) >= 0).Select(p => p!["id"]!.ToJsonString()).ToList();
        foreach (var gone in from.Where(p => IndexOf(to, p?["id"]) < 0))
            changes.Add(new JsonObject { ["id"] = gone?["id"]?.DeepClone(), [Remove] = true });

        JsonNode? previous = null;
        foreach (var part in to.OfType<JsonObject>())
        {
            var id = part["id"];
            if (IndexOf(from, id) is var index and >= 0 && from[index] is JsonObject old)
            {
                if (Differences(old, part, path) is { Count: > 0 } fields)
                {
                    var change = new JsonObject { ["id"] = id?.DeepClone(), [Was] = Print(old, path) };
                    foreach (var (key, value) in fields.ToList())
                    {
                        fields.Remove(key);
                        change[key] = value;
                    }

                    changes.Add(change);
                }
            }
            else
            {
                var added = (JsonObject)part.DeepClone();
                added[Was] = New;
                var at = previous == null ? 0 : order.IndexOf(previous.ToJsonString()) + 1;
                if (at < order.Count) added[After] = previous == null ? Start : previous.DeepClone();
                order.Insert(at, id?.ToJsonString() ?? "");
                changes.Add(added);
            }

            previous = id;
        }

        var wanted = to.Select(p => p?["id"]?.ToJsonString() ?? "").ToList();
        return (changes, order.SequenceEqual(wanted) ? null : new JsonArray(to.Select(p => p?["id"]?.DeepClone()).ToArray()));
    }

    // ------------------------------------------------------------------ moving the game's own cells

    /// <summary>
    /// Moves cells of the game itself in a file with variants (<see cref="CellMoves.Apply"/>), and keeps every
    /// variant right: a variant on the game's own board gets the same move, a variant on a board of its own stays
    /// exactly as it was. Each variant's differences are worked out again against the moved game, so none of them
    /// names an old cell number. What a variant already had to be checked for is handed on in Unsure.
    /// </summary>
    public static CellMoveResult MoveCells(JsonObject file, IReadOnlyDictionary<int, int> moves, int? width = null, int? height = null) =>
        MoveCells(file, new CellPlan { Moves = moves, Width = width, Height = height });

    /// <summary>The same for any change to the board (v0.54).</summary>
    public static CellMoveResult MoveCells(JsonObject file, CellPlan plan)
    {
        var game = (JsonObject)file.DeepClone();
        var variants = (game["variants"] as JsonArray)?.OfType<JsonObject>().ToList() ?? new();
        game.Remove("variants");
        EnsureIds(game);
        var moved = CellMoves.Apply(game, plan);
        if (moved.Game == null) return moved;

        var unsure = moved.Unsure.ToList();
        var kept = new JsonArray();
        foreach (var variant in variants)
        {
            var copy = (JsonObject)variant.DeepClone();
            kept.Add(copy);
            var name = $"Variant \"{(variant["name"] ?? variant["id"])?.ToString()}\"";
            var before = Apply(game, variant["changes"] as JsonObject ?? new JsonObject());
            if (before.Game == null) continue; // it could not be laid over the game before either: the checker says so
            unsure.AddRange(before.Warnings.Select(w => $"{name}: {w}"));

            var target = before.Game;
            var cells = new Dictionary<int, int>();
            var ownBoard = Int(target["width"]) != Int(game["width"]) || Int(target["height"]) != Int(game["height"])
                           || before.Places!.Any(p => p.Key != p.Value);
            var followed = ownBoard ? null : CellMoves.Apply(target, plan);
            if (followed?.Game != null)
            {
                target = followed.Game;
                unsure.AddRange(followed.Unsure.Except(moved.Unsure).Select(u => $"{name}: {u}"));
            }
            else
            {
                // Its board stays: where each cell of the moved game is on it
                foreach (var (old, now) in moved.Places)
                    if (before.Places!.TryGetValue(old, out var there))
                        cells[now] = there;
                if (!ownBoard) unsure.Add($"{name}: its cells could not follow this move, so it keeps its board as it was.");
            }

            copy["changes"] = Diff(moved.Game, target, cells).Changes;
        }

        if (kept.Count > 0) moved.Game["variants"] = kept;
        return moved with { Unsure = unsure.Distinct().ToList() };
    }

    // ------------------------------------------------------------------ ids and helpers

    /// <summary>
    /// Gives every rule (inner rules included), permission line and test an id where it has none: the next free
    /// number of its list. With <paramref name="madeFrom"/> (the game this one was made from), a part without an
    /// id first takes the id of that game's part with the same description or name, when exactly one has it: so
    /// a full game written apart from its base (by a script, by an AI) still pairs up with it. Rules are first
    /// paired level by level, same description in the same order under the same parent. Numbers that game
    /// uses are never given to another part. Returns whether anything was given an id.
    /// </summary>
    public static bool EnsureIds(JsonObject game, JsonObject? madeFrom = null)
    {
        RuleFormat.Upgrade(game);
        if (madeFrom != null) RuleFormat.Upgrade(madeFrom);
        var changed = false;

        IEnumerable<JsonObject> Rules(IEnumerable<JsonObject> list) => list.SelectMany(r => new[] { r }.Concat(Rules(InnerOf(r))));
        IEnumerable<JsonObject> Top(JsonNode? list) => (list as JsonArray ?? new JsonArray()).OfType<JsonObject>();

        static string? NameOf(JsonObject part) =>
            (part["description"] ?? part["name"])?.ToString() is { Length: > 0 } name ? name : null;

        void Number(List<JsonObject> parts, List<JsonObject> theirs)
        {
            // An id met a second time (a part copied by hand) is not an id: that part gets a new one
            var used = new HashSet<int>();
            foreach (var part in parts.Where(p => Int(p["id"]) is { } id && !used.Add(id)))
            {
                part.Remove("id");
                changed = true;
            }

            foreach (var part in parts.Where(p => Int(p["id"]) == null && NameOf(p) != null))
            {
                var name = NameOf(part);
                var same = theirs.Where(t => NameOf(t) == name && Int(t["id"]) != null).ToList();
                if (same.Count != 1 || parts.Count(p => NameOf(p) == name) != 1 || !used.Add(Int(same[0]["id"])!.Value)) continue;
                part["id"] = Int(same[0]["id"]);
                changed = true;
            }

            var next = parts.Concat(theirs).Select(p => Int(p["id"]) ?? 0).DefaultIfEmpty(0).Max() + 1;
            foreach (var part in parts.Where(p => Int(p["id"]) == null))
            {
                part["id"] = next++;
                changed = true;
            }
        }

        // v0.44: first pair rules up level by level. Among the rules of one parent, those with the same
        // description (or none) pair up in their order when both games have as many of them: a game written
        // apart (by an AI) repeats "Next player" under every seat's rule, and four rules of that name are not
        // four new rules. What is left is paired by a name that is the only one in the whole game, as before.
        var taken = Rules(Top(game["rules"])).Select(r => Int(r["id"])).OfType<int>().ToHashSet();
        void PairSiblings(IEnumerable<JsonObject> mine, IEnumerable<JsonObject> theirs)
        {
            var my = mine.ToList();
            var their = theirs.ToList();
            foreach (var group in my.GroupBy(p => NameOf(p) ?? "").Select(g => g.ToList()))
            {
                var name = NameOf(group[0]) ?? "";
                var same = their.Where(t => (NameOf(t) ?? "") == name).ToList();
                if (same.Count != group.Count || group.Any(p => Int(p["id"]) != null) || same.Any(t => Int(t["id"]) == null)) continue;
                // (never a number another rule of this game already carries)
                if (same.Any(t => taken.Contains(Int(t["id"])!.Value))) continue;
                for (var i = 0; i < group.Count; i++)
                {
                    group[i]["id"] = Int(same[i]["id"]);
                    taken.Add(Int(same[i]["id"])!.Value);
                }
                changed = true;
            }
            foreach (var part in my)
            {
                var pair = Int(part["id"]) is { } id ? their.FirstOrDefault(t => Int(t["id"]) == id) : null;
                if (pair != null) PairSiblings(InnerOf(part), InnerOf(pair));
            }
        }
        if (madeFrom != null) PairSiblings(Top(game["rules"]), Top(madeFrom["rules"]));

        Number(Rules(Top(game["rules"])).ToList(), Rules(Top(madeFrom?["rules"])).ToList());
        foreach (var path in NeedIds)
            Number(At(game, path).OfType<JsonObject>().ToList(), At(madeFrom, path).OfType<JsonObject>().ToList());

        // Tables and their rows (v0.45)
        var tables = At(game, "tables").OfType<JsonObject>().ToList();
        var theirTables = At(madeFrom, "tables").OfType<JsonObject>().ToList();
        Number(tables, theirTables);
        foreach (var table in tables)
            Number(At(table, "rows").OfType<JsonObject>().ToList(),
                At(theirTables.FirstOrDefault(t => Int(t["id"]) == Int(table["id"])), "rows").OfType<JsonObject>().ToList());
        return changed;
    }

    private static JsonArray At(JsonObject? game, string path)
    {
        JsonNode? node = game;
        foreach (var key in path.Split('.')) node = (node as JsonObject)?[key];
        return node as JsonArray ?? new JsonArray();
    }

    private static string Named(string part, JsonObject item)
    {
        var name = (item["description"] ?? item["name"] ?? item["role"])?.ToString();
        return string.IsNullOrWhiteSpace(name) ? $"{part} {item["id"]?.ToJsonString()}" : $"{part} \"{name}\"";
    }

    private static int IndexOf(JsonArray list, JsonNode? id)
    {
        if (id == null) return -1;
        for (var i = 0; i < list.Count; i++)
            if (SameId(list[i], id))
                return i;
        return -1;
    }

    private static JsonArray WithoutInnerRules(JsonArray items)
    {
        var result = new JsonArray();
        foreach (var item in items)
        {
            if (item is JsonObject o && o["rule"] != null) continue;
            var copy = item?.DeepClone();
            if (copy is JsonObject block && block["actions"] is JsonArray inner) block["actions"] = WithoutInnerRules(inner);
            result.Add(copy);
        }

        return result;
    }

    /// <summary>v0.52: a rule's inner rules, in order, from its list (inside its blocks too).</summary>
    private static IEnumerable<JsonObject> InnerOf(JsonObject rule)
    {
        IEnumerable<JsonObject> Walk(JsonNode? items)
        {
            foreach (var item in (items as JsonArray ?? new JsonArray()).OfType<JsonObject>())
            {
                if (item["rule"] is JsonObject inner) yield return inner;
                else if (item["actions"] is JsonArray block)
                    foreach (var deeper in Walk(block))
                        yield return deeper;
            }
        }

        return Walk(rule["actions"]);
    }

    private static bool SameId(JsonNode? part, JsonNode? id) => part?["id"] is { } own && id != null && own.ToJsonString() == id.ToJsonString();

    private static bool IsTrue(JsonNode? node) => node is JsonValue value && value.GetValueKind() == JsonValueKind.True;

    private static int? Int(JsonNode? node) => node is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

    /// <summary>Whether two values say the same; a field that is null and a field that is missing are the same.</summary>
    public static bool Same(JsonNode? a, JsonNode? b) => Canonical(a) == Canonical(b);

    /// <summary>What the engine reads each part of a list as: a part's print is taken from that reading.</summary>
    private static readonly Dictionary<string, Type> Reads = new()
    {
        ["players"] = typeof(Player), ["teams"] = typeof(Team), ["variables"] = typeof(VariableDefinition),
        ["manualTriggers"] = typeof(ManualTrigger), ["rules"] = typeof(Rule), ["tests"] = typeof(GameTest),
        ["permissions.entries"] = typeof(MovePermission),
        ["tables"] = typeof(Card_Game_Engine.Engine.Tables.GameTable), ["tables.rows"] = typeof(Card_Game_Engine.Engine.Tables.TableRow),
        ["functions"] = typeof(Card_Game_Engine.Engine.Expressions.GameFunction),
        ["cardShows"] = typeof(Card_Game_Engine.Engine.CardShows.CardShow),
        ["timers"] = typeof(Card_Game_Engine.Engine.Timers.TimerDefinition),
    };

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// A short print of a part as it is now, without its inner rules (they have prints of their own). It is taken
    /// from the part as the engine reads it, with every empty field left out, so the same part prints the same
    /// whether it comes from a file, from the builder or from a room: only a real change gives another print.
    /// The order a step's parameters are written in is no change either (v0.44: the builder, a file and the AI
    /// chat write them in different orders). <paramref name="asWritten"/> is the print as it was made before
    /// that, order included: a variant saved then still matches the game it was saved with.
    /// </summary>
    private static string Print(JsonObject part, string path, bool asWritten = false)
    {
        var own = (JsonObject)part.DeepClone();
        if (Reads.TryGetValue(path, out var type))
        {
            try
            {
                if (JsonSerializer.SerializeToNode(own.Deserialize(type, Web), type, Web) is JsonObject read) own = read;
            }
            catch (JsonException)
            {
                // A part the engine can't read is printed as it is written
            }
        }

        own.Remove("rules");
        // v0.52: inner rules sit in the rule's list now; they still have prints of their own
        if (own["actions"] is JsonArray items) own["actions"] = WithoutInnerRules(items);
        if (path == "tables") own.Remove("rows"); // a table's rows have prints of their own, like inner rules
        own.Remove("id");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Canonical(own, true, !asWritten))))[..8].ToLowerInvariant();
    }

    /// <param name="plain">Leave out every empty field too (false, 0, "", an empty list): a field left at nothing
    /// and a field that isn't written are the same part.</param>
    /// <param name="anyOrder">A step's "parameters" are read by their id, so their order means nothing: they are
    /// written by id here.</param>
    private static string Canonical(JsonNode? node, bool plain = false, bool anyOrder = true, string? key = null)
    {
        switch (node)
        {
            case null:
                return "null";
            case JsonObject fields:
                return "{" + string.Join(",", fields.Where(f => f.Value != null && !(plain && Empty(f.Value)))
                    .OrderBy(f => f.Key, StringComparer.Ordinal)
                    .Select(f => JsonSerializer.Serialize(f.Key) + ":" + Canonical(f.Value, plain, anyOrder, f.Key))) + "}";
            case JsonArray list:
                IEnumerable<JsonNode?> items = list;
                if (anyOrder && key == "parameters" && list.All(item => item is JsonObject o && o["id"] != null))
                    items = list.OrderBy(item => item!["id"]!.ToJsonString(), StringComparer.Ordinal);
                return "[" + string.Join(",", items.Select(item => Canonical(item, plain, anyOrder))) + "]";
            default:
                return node.ToJsonString();
        }
    }

    private static bool Empty(JsonNode node) => node switch
    {
        JsonObject fields => fields.All(f => f.Value == null || Empty(f.Value)),
        JsonArray list => list.Count == 0,
        _ => node.ToJsonString() is "false" or "0" or "\"\"",
    };
}

using System.Text.Json.Nodes;

namespace Card_Game_Engine.Models.Global.Classes;

/// <summary>
/// v0.52: an older game file read into the one-list shape, on the JSON itself, for the parts of the app that read a
/// game as JSON (names, rename, Go to, variants, cell moves). The C# side does the same when a rule is read
/// (<see cref="Rule.OnDeserialized"/>), so both agree on where every item is:
/// - a rule's separate "rules" (inner rules) go to the end of its "actions", each as {"rule": ...};
/// - an action or inner rule with "each" becomes a block holding it: {"each": "Seats", "actions": [...]}.
/// A file already in the new shape is left as it is.
/// </summary>
public static class RuleFormat
{
    /// <summary>The game file in the new shape, changed in place; true when anything changed (it was an older file).</summary>
    public static bool Upgrade(JsonObject? game)
    {
        if (game == null) return false;
        var old = false;
        if (game["rules"] is JsonArray rules)
            foreach (var rule in rules.OfType<JsonObject>())
                old |= UpgradeRule(rule);

        // A way to play of an older file: its rule changes read the same way. A change that gives a rule's list of
        // actions gave only its actions then, and the rule kept its inner rules: they stay, at the end (by their id:
        // the way to play fills them in from the game). The same for a change to an inner rule, at every depth.
        if (game["variants"] is JsonArray variants)
            foreach (var variant in variants.OfType<JsonObject>())
                if (variant["changes"] is JsonObject changes && changes["rules"] is JsonArray changed)
                    foreach (var change in changed.OfType<JsonObject>())
                        UpgradeChange(change, Find(game["rules"] as JsonArray, change["id"], inner: false), ref old);

        return old;
    }

    private static void UpgradeChange(JsonObject change, JsonObject? baseRule, ref bool old)
    {
        // A rule the way to play adds is a whole rule: read as the game's rules are
        if (baseRule == null)
        {
            old |= UpgradeRule(change);
            return;
        }

        // An empty list of inner rules took every one of them out then (a list a way to play writes empty)
        if (change["rules"] is JsonArray { Count: 0 })
        {
            old = true;
            var gone = new JsonArray();
            foreach (var inner in InnerRules(baseRule["actions"] as JsonArray))
                if (inner["id"] is { } id)
                    gone.Add(new JsonObject { ["id"] = id.DeepClone(), ["remove"] = true });
            if (gone.Count > 0) change["rules"] = gone;
            else change.Remove("rules");
        }

        if (change["actions"] is JsonArray actions)
        {
            var upgraded = UpgradeItems(actions, ref old);
            if (old && !upgraded.Any(IsNotStep) && baseRule?["actions"] is JsonArray baseItems)
                foreach (var item in baseItems.OfType<JsonObject>().Where(IsNotStep))
                    upgraded.Add(item["rule"] is JsonObject inner && inner["id"] is { } id
                        ? new JsonObject { ["rule"] = new JsonObject { ["id"] = id.DeepClone() } }
                        : item.DeepClone());
            change["actions"] = upgraded;
        }

        if (change["rules"] is JsonArray innerChanges)
            foreach (var innerChange in innerChanges.OfType<JsonObject>())
                UpgradeChange(innerChange, Find(baseRule?["actions"] as JsonArray, innerChange["id"], inner: true), ref old);
    }

    private static IEnumerable<JsonObject> InnerRules(JsonArray? list)
    {
        foreach (var item in (list ?? new JsonArray()).OfType<JsonObject>())
            if (item["rule"] is JsonObject rule) yield return rule;
            else if (item["actions"] is JsonArray block)
                foreach (var inner in InnerRules(block))
                    yield return inner;
    }

    /// <summary>A rule by its id: among the game's rules, or (inner) among the inner rules of a list, blocks too.</summary>
    private static JsonObject? Find(JsonArray? list, JsonNode? id, bool inner)
    {
        if (list == null || id == null) return null;
        foreach (var item in list.OfType<JsonObject>())
        {
            if (!inner)
            {
                if (item["id"]?.ToJsonString() == id.ToJsonString()) return item;
                continue;
            }

            if (item["rule"] is JsonObject rule && rule["id"]?.ToJsonString() == id.ToJsonString()) return rule;
            if (item["rule"] == null && Find(item["actions"] as JsonArray, id, true) is { } found) return found;
        }

        return null;
    }

    private static bool IsNotStep(JsonNode? item) => item is JsonObject o && (o["rule"] is JsonObject || o["actions"] is JsonArray);

    private static bool UpgradeRule(JsonObject rule)
    {
        var old = false;
        var items = rule["actions"] as JsonArray ?? new JsonArray();
        var list = UpgradeItems(items, ref old);
        if (rule["rules"] is JsonArray inner)
        {
            old = true;
            rule.Remove("rules");
            var wrapped = new JsonArray();
            foreach (var innerRule in inner.OfType<JsonObject>())
                wrapped.Add(new JsonObject { ["rule"] = innerRule.DeepClone() });
            foreach (var item in UpgradeItems(wrapped, ref old)) list.Add(item?.DeepClone());
        }

        // A rule named by its id alone (a way to play's change) gets no list it didn't give: it would empty the game's
        if (rule["actions"] != null || list.Count > 0) rule["actions"] = list;
        return old;
    }

    private static JsonArray UpgradeItems(JsonArray items, ref bool old)
    {
        var result = new JsonArray();
        foreach (var node in items)
        {
            if (node is not JsonObject item)
            {
                result.Add(node?.DeepClone());
                continue;
            }

            var copy = (JsonObject)item.DeepClone();
            if (copy["rule"] is JsonObject inner)
            {
                old |= UpgradeRule(inner);
                if (TakeEach(inner) is { } each)
                {
                    old = true;
                    result.Add(new JsonObject { ["each"] = each, ["actions"] = new JsonArray(copy) });
                    continue;
                }
            }
            else if (copy["actions"] is JsonArray blockItems)
            {
                copy["actions"] = UpgradeItems(blockItems, ref old);
            }
            else if (TakeEach(copy) is { } each)
            {
                old = true;
                result.Add(new JsonObject { ["each"] = each, ["actions"] = new JsonArray(copy) });
                continue;
            }

            result.Add(copy);
        }

        return result;
    }

    private static string? TakeEach(JsonObject part)
    {
        var each = part["each"] is JsonValue value && value.TryGetValue<string>(out var name) && !string.IsNullOrWhiteSpace(name) ? name : null;
        if (each != null) part.Remove("each");
        return each;
    }
}

using System.Globalization;
using System.Text.Json.Nodes;
using Card_Game_Engine.Engine.CardShows;
using Card_Game_Engine.Engine.Timers;

namespace Card_Game_Engine.Engine.Code;

/// <summary>v0.60: a timer in code, made on its owner as a variable is: game.Turn_Clock = Timer(30), player.Time_Bank = Timer(300).</summary>
public sealed partial class CodeReader
{
    internal const string TimerWord = "Timer";

    private readonly JsonArray _timerList = new();
    private readonly List<(string Name, string Identifier, int Id, bool Each)> _timers = new();

    internal static bool IsTimer(PyStmt statement) =>
        statement is PyAssign { Target: PyAttr { Value: PyName { Id: "game" or "player" or "team" or "card" } }, Op: "=", Value: PyCall { Name: TimerWord } };

    private void ReadTimer(string owner, string identifier, PyCall call, int line)
    {
        const string how = "a timer is the game's (game.Turn_Clock = Timer(30)) or one each player has (player.Time_Bank = Timer(300))";
        if (owner is not ("game" or "player")) throw Refuse(line, how);
        if (call.Args.Count > 1) throw Refuse(call.Args[1], "Timer takes how many seconds it runs, then its settings by name: Timer(30, place=middle, look=hourglass)");
        var timer = new JsonObject();
        var name = identifier;
        var id = _timerList.Count + 1;
        var each = owner == "player";
        if (call.Args.Count == 1) Later(timer, "time", call.Args[0], asText: true);
        foreach (var (key, value) in call.Keywords)
        {
            if (value is PyConst { Kind: PyConstKind.None } && key != "last_sound") continue;
            var setting = CodeNames.Camel(key);
            switch (setting)
            {
                case "name":
                    name = Text(value, "a timer's name");
                    break;
                case "id":
                    id = Int(value, "id");
                    break;
                case "time" or "seconds":
                    Later(timer, "time", value, asText: true);
                    break;
                case "each":
                    each |= Bool(value);
                    break;
                case "place":
                    var place = ShowWord(value) ?? throw Refuse(value, $"place= is one of: {Places}");
                    timer[setting] = TimerPlaces.All.FirstOrDefault(p => CardShowNames.InCode(p) == CardShowNames.InCode(place.Trim().ToLowerInvariant())) ??
                                     (value is PyName ? throw Refuse(value, $"place= has no \"{place}\": it is one of {Places}, or cell=Deck for a cell of the board") : place);
                    break;
                case "cell":
                    Later(timer, setting, value, asText: false);
                    break;
                case "look":
                    var look = ShowWord(value);
                    timer[setting] = look != null && TimerLooks.Find(look) is { } known ? known
                        : value is PyConst { Kind: PyConstKind.Str } kept ? kept.Value
                        : throw Refuse(value, $"look= has no \"{Source(value)}\" for a timer: {string.Join(", ", TimerLooks.All.Select(l => CardShowNames.InCode(l.Id)))}");
                    break;
                case "shape" or "icon":
                    timer[setting] = ShowName(setting, key, value);
                    break;
                case "colors" when value is PyConst { Kind: PyConstKind.Str } color: // one color, full or empty
                    timer[setting] = new JsonArray(color.Value, color.Value, color.Value);
                    break;
                case "lastSound":
                    timer[setting] = Text(NameOrNone(value), key);
                    break;
                default:
                    Keyword(timer, typeof(TimerDefinition), key, value, "Timer(...)");
                    break;
            }
        }

        if (!timer.ContainsKey("time") && !_pending.ContainsKey(timer)) throw Refuse(line, $"say how many seconds it runs: {owner}.{identifier} = Timer(30)");
        if (timer.ContainsKey("cell") && !timer.ContainsKey("place")) timer["place"] = TimerPlaces.Cell;
        if (_timers.Any(t => t.Identifier == identifier) || _variables.Any(v => v.Identifier == identifier && CodeNames.Of(v.Scope) == owner))
            throw Refuse(line, $"{owner}.{identifier} is made twice");
        timer["id"] = id = _ids.Take("timer", id, HasId(call));
        timer["name"] = name;
        if (each) timer["each"] = true;
        _timerList.Add(Ordered(timer, "id", "name", "time", "each"));
        _timers.Add((name, identifier, id, each));
    }

    private static string Places => string.Join(", ", TimerPlaces.All.Select(CardShowNames.InCode));

    private static string InCode((string Name, string Identifier, int Id, bool Each) timer) => $"{(timer.Each ? "player" : "game")}.{timer.Identifier}";

    /// <summary>The timer a step, a question or a trigger names: game.Turn_Clock, player.Time_Bank, or its name in quotes.</summary>
    private string TimerId(PyNode node)
    {
        var named = node switch
        {
            PyAttr { Value: PyName } attr => attr.Name,
            PyName name => name.Id,
            PyConst { Kind: PyConstKind.Str } text => text.Value.Trim(),
            PyConst { Kind: PyConstKind.Num } number => number.Value,
            _ => throw Refuse(node, $"a timer made at the top goes here ({MadeTimers}), not {Source(node)}"),
        };
        var found = _timers.FirstOrDefault(t => string.Equals(t.Identifier, named, StringComparison.OrdinalIgnoreCase) || string.Equals(t.Name, named, StringComparison.OrdinalIgnoreCase) ||
                                                node is PyConst { Kind: PyConstKind.Num } && t.Id.ToString(CultureInfo.InvariantCulture) == named);
        if (found.Name == null)
            throw Refuse(node, _timers.Count == 0 ? $"{Source(node)} is no timer: make one at the top (game.{GameNames.Identifier(named)} = Timer(30))"
                : $"{Source(node)} is no timer of the game: {MadeTimers}");
        if (node is PyAttr { Value: PyName owner } && owner.Id is not ("game" or "player"))
            throw Refuse(node, $"the timer is named {InCode(found)}, and whose it is goes in its own setting: start_timer({InCode(found)}, player={owner.Id})");
        return found.Id.ToString(CultureInfo.InvariantCulture);
    }

    private string MadeTimers => string.Join(", ", _timers.Select(InCode).DefaultIfEmpty("none yet"));

    /// <summary>A rule that sets a timer as if it were a variable: what to write instead (null: it is none).</summary>
    private string? NotAVariable(string name) =>
        _timers.FirstOrDefault(t => t.Identifier == name || t.Name == name) is { Name: not null } timer
            ? $"{name} is a timer: start it with start_timer({InCode(timer)}, player=game.Turn), change it with change_timer({InCode(timer)}, pause), read it with {InCode(timer)}.left"
            : null;
}

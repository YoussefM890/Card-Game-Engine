using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Checks;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;
using Card_Game_Engine.Models.Global.Enums;

namespace Card_Game_Engine.Engine.Running;

/// <summary>
/// Notices whether a try (<see cref="Rehearsal"/>) looked at anything its player can't see (v0.56): the value or the name
/// of a card face down to them, a card variable hidden from players, a variable not shown to them. What came out may then
/// hang on it, so it isn't told; which looks came before the first such one hangs only on what they do see, so that
/// nothing is told gives nothing away either.
/// Every read of a value goes through VariableStore.Get, CardColumns.Stored, CardValueTable or the few places that ask a
/// card's name or number themselves; <b>a new way to read one must say so here</b>. How many cards a cell holds and where
/// a card lies isn't watched: everybody sees that.
/// </summary>
public sealed partial class SecretWatch : IDisposable
{
    /// <summary>The one watching on this thread (a try runs on one thread from start to end). Null nearly always.</summary>
    [ThreadStatic] private static SecretWatch? _now;

    private readonly Room _room;
    private readonly int _player;
    private readonly SecretWatch? _before;

    /// <summary>Values this player can't read but knows (variable id, owner).</summary>
    private readonly HashSet<(int, int)> _known;

    /// <param name="known">What they know already; what they learn is added (null: nothing yet).</param>
    public SecretWatch(Room room, int player, HashSet<(int, int)>? known = null)
    {
        (_room, _player, _before, _known) = (room, player, _now, known ?? new());
        _now = this;
    }

    public static SecretWatch? Now => _now is { Off: false } ? _now : null;

    /// <summary>What is read now is no news to this player.</summary>
    public bool Off { get; set; }

    /// <summary>Something this player can't see was looked at.</summary>
    public bool Seen { get; private set; }

    /// <summary>
    /// v0.59: of the rules an action sets off only those that looked at something secret themselves count (else also every one
    /// after the first that did: which move is seen first hangs on them all).
    /// </summary>
    public bool RuleByRule { get; init; }

    /// <summary>v0.59: only these values count, whoever may read them (variable, owner), and nothing else.</summary>
    public IReadOnlySet<(int, int)>? Only { get; init; }

    /// <summary>What runs now hangs on something secret looked at before.</summary>
    public void See() => Seen = true;

    /// <summary>
    /// The rules were asked in order which of them an action sets off. What waits since the first secret look is marked
    /// (QueuedAction.Secret); what waits before that runs as it would anyway, so what this asking looked at is forgotten.
    /// <paramref name="before"/>: whether something secret was seen before it. That stays: the action itself, or the
    /// condition of the next step, looked at it, so everything from there on may hang on it.
    /// </summary>
    public void Asked(bool before) => Seen = before;

    /// <summary>A card's rank, suit, name or a value of it is read.</summary>
    public void Card(Card card) => Card(card.Id);

    /// <summary>A card variable of a card is read: hidden from players, it is a secret on a card face up too.</summary>
    public void Card(Card card, VariableDefinition def)
    {
        if (Only == null && !_room.Columns.ShownToPlayers(def)) Seen = true;
        Card(card.Id);
    }

    private void Card(int id)
    {
        if (Seen || Only != null) return;
        foreach (var cell in _room.Grid)
        {
            var place = cell.Cards.FindIndex(c => c.Id == id);
            if (place < 0) continue;
            // Of a pile only the top card shows, and what shows through it
            Seen = !_room.CanSee(cell.Cards[place], cell, _player) || (place > 0 && place >= _room.ShownPlaces(cell, _player));
            return;
        }
    }

    /// <summary>The try sets a value itself: until something secret is seen, only from what this player knows.</summary>
    public void Written(int id, int owner)
    {
        if (!Seen) _known.Add((id, owner));
    }

    /// <summary>
    /// What this player is shown that they may do says that this condition holds, and with it what the values are that it
    /// names: "game.Phase = Playing and not me.Drew" tells both. Only parts that name one value count.
    /// </summary>
    public void Knows(string? condition)
    {
        if (string.IsNullOrWhiteSpace(condition) || GameChecker.Split(condition, "or").Count > 1) return;
        foreach (var part in GameChecker.Split(condition, "and"))
        {
            if (OneValue().Match(part) is not { Success: true } match) continue;
            var (mine, name, value) = (match.Groups[2].Value == "me", match.Groups[3].Value, match.Groups[4].Value.Trim());
            var def = _room.Variables.FirstOrDefault(v => Names.OneName.SameWords(v.Name, name) &&
                v.Scope == (mine ? VariableScopeEnum.Player : VariableScopeEnum.Game));
            // (that a number or a choice is not this one doesn't say which it is)
            if (def == null || (match.Groups[1].Success && def.Type != VariableTypeEnum.Boolean)) continue;
            var one = def.Type switch
            {
                VariableTypeEnum.Boolean => value.Length == 0 || value.ToLowerInvariant() is "yes" or "no" or "true" or "false",
                VariableTypeEnum.Enum => def.Options.Any(o => Names.OneName.SameWords(o.Name, value)),
                VariableTypeEnum.Number => int.TryParse(value, out _),
                _ => false,
            };
            if (one) _known.Add((def.Id, mine ? _player : VariableStore.GameOwner));
        }
    }

    [GeneratedRegex(@"^(not\s+)?(game|me)\.([\p{L}_][\p{L}\p{N}_]*)\s*(?:=\s*([\p{L}\p{N}_ -]+))?$")]
    private static partial Regex OneValue();

    /// <summary>A variable's value is read.</summary>
    public void Variable(int id, int owner)
    {
        if (Only != null)
        {
            Seen |= Only.Contains((id, owner));
            return;
        }

        if (Seen || _known.Contains((id, owner)) || _room.GetVariable(id) is not { } def) return;
        if (def.Scope == VariableScopeEnum.Card)
        {
            if (!_room.Columns.ShownToPlayers(def)) Seen = true;
            Card(owner);
            return;
        }

        if (!_room.SeesVariable(def, owner, _player)) Seen = true;
        // Players read how many cards a Cards variable holds, not which
        else if (def.Type == VariableTypeEnum.Cards)
            foreach (var card in CardLists.Read(_room.VariableValues.Peek(id, owner))) Card(card.CardId);
    }

    public void Dispose() => _now = _before;
}

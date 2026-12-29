using Card_Game_Engine.Engine.Cells;
using Card_Game_Engine.Engine.Expressions;
using Card_Game_Engine.Engine.Picks;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Engine.Variables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Effects;

/// <summary>
/// Something on the table an effect comes from or goes to: a card where it lies, a cell, a player, or a value of the game.
/// Told: a viewer who doesn't see the card may know which one it is (a condition didn't choose it).
/// </summary>
public sealed record EffectOn
{
    public int? CardId { get; init; }
    public int? Cell { get; init; }
    public int? Player { get; init; }

    /// <summary>The value outside the cards that changes (with <see cref="Player"/>: theirs), so the effect lands on it.</summary>
    public int? Variable { get; init; }

    /// <summary>The words over it; TextOf: only those who may read this value (and see the card, when it is one's) get them.</summary>
    public string? Text { get; init; }
    public (VariableDefinition Def, int Owner)? TextOf { get; init; }

    /// <summary>The words may say which card it is (a {formula} on a card in front): only who gets its face gets them.</summary>
    public bool TextWithFace { get; init; }

    public bool Told { get; init; } = true;

    /// <summary>The card's place in its cell and who saw its face, as the effect played.</summary>
    public int Place { get; init; } = -1;
    public HashSet<int> SeenBy { get; init; } = new();
    public bool SeenBySpectators { get; init; }

    /// <summary>A card in front: its face, for those who see the card and those the rule shows it to.</summary>
    public CardTransfer? Face { get; init; }
    public HashSet<int> FaceFor { get; init; } = new();
    public bool FaceForSpectators { get; init; }

    public static EffectOn Of(Card card, int cell, Room room, bool told)
    {
        var (lies, place) = (room.Grid[cell], room.Grid[cell].Cards.IndexOf(card));
        var on = new EffectOn { CardId = card.Id, Cell = cell, Place = place, Told = told };
        var (players, spectators) = room.ShownTo(card, lies, place);
        return on with { SeenBy = players, SeenBySpectators = spectators };
    }
}

/// <summary>The effect of one step as the engine played it (server side only; <see cref="View"/> is what one viewer gets).</summary>
public sealed record PlayedEffect(string Kind, EffectOn? From, List<EffectOn> Targets, string Ends, string? Color, string? Sound, double Slower)
{
    /// <summary>
    /// The effect for one viewer (null = a spectator). A card is told by where it lies (<paramref name="lay"/>: its cell and
    /// place before the step), never which one it is; one they can't see that a condition chose only by its cell. Null: they see nothing of it.
    /// </summary>
    public EffectView? View(Room room, int? viewer, Func<EffectOn, (int Cell, int Place)> lay)
    {
        EffectSpot Spot(EffectOn on)
        {
            var sees = on.CardId == null || (viewer is { } p ? on.SeenBy.Contains(p) : on.SeenBySpectators);
            var text = on.TextOf is { } value && !(sees && room.SeesVariable(value.Def, value.Owner, viewer)) ? null : on.Text;
            if (on.CardId == null) return new EffectSpot(on.Cell, null, on.Player, on.Variable, text);
            var face = sees || (viewer is { } v ? on.FaceFor.Contains(v) : on.FaceForSpectators) ? on.Face : null;
            if (on.TextWithFace && face == null) text = null;
            var (cell, place) = lay(on);
            // (by its layout: how many cards the cell held then isn't known any more, a later step may have emptied it)
            var layout = room.Grid[cell].Layout;
            // (under a pile's top card: only for who saw it there, through what lies on it)
            var shown = place >= 0 && (place < CellLayouts.ShownCount(layout) || sees && place == on.Place);
            return new EffectSpot(cell, shown && (sees || on.Told || face != null) ? place : null, null, null, text, face);
        }

        // Several cards told only by their cell are one spot; its words when they are the same for all of them
        // (a value of the game this viewer can't read is nowhere on their screen: nothing plays there)
        var targets = Targets.Where(on => on.Player != null || on.Variable is not { } id || room.GetVariable(id) is { } value && room.SeesVariable(value, VariableStore.GameOwner, viewer))
            .Select(Spot).GroupBy(s => s.Place == null && s.Cell != null && Kind != EffectCatalog.InFront ? (object)s.Cell : new object(), (_, same) =>
        {
            var all = same.ToList();
            return all.All(s => s.Text == all[0].Text) ? all[0] : all[0] with { Text = null };
        }).ToList();
        if (targets.Count == 0 && Targets.Count > 0) return null;
        return new EffectView(Kind, From == null ? null : Spot(From) with { Text = null }, targets, Ends, Color, Sound, Slower);
    }
}

/// <summary>A spot as the browser finds it: a card by its cell and place (0 = top), a cell, a player's plate, a value.</summary>
/// <param name="Card">A card in front: its face, for a viewer who gets to see it.</param>
public sealed record EffectSpot(int? Cell, int? Place, int? Player, int? Variable, string? Text,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] CardTransfer? Card = null);

/// <summary>What one viewer's board plays: which effect, from where to where, how it ends, its color, sound and speed (null: as usual).</summary>
public sealed record EffectView(string Kind, EffectSpot? From, List<EffectSpot> Targets, string Ends, string? Color, string? Sound, double Slower);

/// <summary>Reads settings that take cards, cells or players (From, Targets).</summary>
public static class EffectSpots
{
    public static List<EffectOn> Read(string? text, ExpressionContext formulas, int? me, string label)
    {
        var room = formulas.Room;
        var found = new List<EffectOn>();
        foreach (var part in PickCells.Parts(text ?? ""))
        {
            // (worked out once, whatever it turns out to name: it may ask chance)
            var values = new Lazy<List<ExprValue>>(() => Expression.EvaluateMany(part, formulas).ToList());
            if (Players(part, formulas, values) is { } players)
            {
                found.AddRange(players.Select(p => new EffectOn { Player = p }));
                continue;
            }

            var (numbers, cards) = (new List<int>(), new List<Card>());
            if (int.TryParse(part, out var written)) numbers.Add(written);
            else PickCells.Read(part, () => values.Value, label, false, numbers, cards);
            var told = IsTold(part, null);
            foreach (var number in numbers)
            {
                if (CardLists.IsNumber(number)) cards.AddRange(formulas.CardsAt(number, label));
                else if (number >= 0 && number < room.Grid.Count) found.Add(new EffectOn { Cell = number });
                else throw new ArgumentException($"{label}: \"{part}\" is not a card, a cell or a player.");
            }

            found.AddRange(cards.Select(card => (card, cell: CardLists.CellOf(card.Id, room.Grid))).Where(x => x.cell >= 0)
                .Select(x => EffectOn.Of(x.card, x.cell, room, told)));
        }

        return found.DistinctBy(on => (on.CardId, on.CardId == null ? on.Cell : null, on.Player)).ToList();
    }

    /// <summary>
    /// The cards were named (a cell, a variable, the card played), not looked for: which ones they are tells nothing of what
    /// they are.
    /// </summary>
    public static bool IsTold(string? at, string? which) => string.IsNullOrWhiteSpace(which) && at?.Contains('(') != true;

    /// <summary>The players a part names (me, a name, an id, a formula that gives players); null: it names something else.</summary>
    private static List<int>? Players(string part, ExpressionContext formulas, Lazy<List<ExprValue>> values)
    {
        if (string.Equals(part, "me", StringComparison.OrdinalIgnoreCase)) return formulas.Me is { } me ? new() { me } : new();
        if (TableCells.PlayerOf(part, formulas.Room.Players) is { } named) return new() { named.Id };
        if (int.TryParse(part, out _)) return null;
        try
        {
            var players = new List<int>();
            foreach (var value in values.Value)
            {
                if (value.Kind is ValueKind.Card or ValueKind.Cell or ValueKind.List) return null;
                foreach (var one in value.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (TableCells.PlayerOf(one, formulas.Room.Players) is not { } player) return null;
                    players.Add(player.Id);
                }
            }

            return players;
        }
        catch (Exception e) when (e is ArgumentException or ExpressionException)
        {
            return null; // (said by whoever reads it as cards)
        }
    }
}

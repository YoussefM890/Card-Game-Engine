using System.Text.RegularExpressions;
using Card_Game_Engine.Engine.Permissions;
using Card_Game_Engine.Engine.Tables;
using Card_Game_Engine.Models.Global.Classes;

namespace Card_Game_Engine.Engine.Cells;

/// <summary>
/// v0.55: the cells players do something with themselves: they may take a card there or put one down (move permissions),
/// pick from it for a player action, or put its cards in order. Every other cell is only the rules' (a discard pile
/// they fill), and draws no outline while it is empty, because there is nothing to do there. It is about the whole
/// game, not this moment: conditions are left out, so an outline never comes and goes with the turn.
/// </summary>
public static class PlayerCells
{
    /// <summary>The cells, or null when it can't be told for sure: then every cell counts, and keeps its outline.</summary>
    public static HashSet<int>? Of(Room room)
    {
        if (!MovePermissionEngine.IsOn(room)) return null; // every hand move is free
        var used = room.Grid.Where(cell => cell.Reorder).Select(cell => cell.Id).ToHashSet();

        foreach (var direction in new[] { PermissionDirectionEnum.TakeFrom, PermissionDirectionEnum.DropOnto })
        {
            var may = room.Permissions.DenyByDefault ? new HashSet<int>() : Every(room);
            foreach (var line in room.Permissions.Entries.Where(line => line.Covers(direction))) // the lowest line wins
            {
                if (line.Effect == PermissionEffectEnum.Allow)
                {
                    if (Named(room, line.Cells) is not { } cells) return null;
                    may.UnionWith(cells);
                }
                else if (line.ForEveryone && string.IsNullOrWhiteSpace(line.When) && line.Cells.Texts.Count == 0)
                {
                    may.ExceptWith(Named(room, line.Cells)!);
                }
            }

            used.UnionWith(may);
        }

        foreach (var pick in room.ManualTriggers.SelectMany(action => action.Picks ?? new()))
        {
            if (Named(room, pick.From) is not { } cells) return null;
            used.UnionWith(cells);
        }

        return used;
    }

    private static HashSet<int> Every(Room room) => room.Grid.Select(cell => cell.Id).ToHashSet();

    /// <summary>Every cell a list may ever name; an empty one names them all.</summary>
    private static HashSet<int>? Named(Room room, RefList list)
    {
        if (!RefLists.Names(list)) return Every(room);
        var cells = list.ToHashSet();
        foreach (var text in list.Texts)
        {
            if (OfColumn(room, text) is not { } more) return null;
            cells.UnionWith(more);
        }

        return cells;
    }

    private static readonly Regex Path = new(@"^[\p{L}\p{N}_]+(\.[\p{L}\p{N}_]+)+$");

    /// <summary>"game.Giver.Offer": whoever the giver is, it is a cell of the column Offer. Null: not a column of plain cells.</summary>
    private static List<int>? OfColumn(Room room, string text)
    {
        if (!Path.IsMatch(text.Trim())) return null;
        var name = text.Trim()[(text.Trim().LastIndexOf('.') + 1)..];
        if (room.Variables.Any(v => string.Equals(v.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase))) return null;

        var cells = new List<int>();
        var found = false;
        foreach (var table in room.Tables.All)
        {
            if (table.Column(name) is not { Kind: ColumnTypeEnum.Cell or ColumnTypeEnum.Cells } column) continue;
            found = true;
            for (var row = 0; row < table.Rows.Count; row++)
            {
                if (table.CellText(row, column) is not { } written) continue;
                foreach (var part in TableCells.Parts(column, written))
                {
                    if (TableCells.WholeNumber(part) is not { } cell) return null;
                    cells.Add(cell);
                }
            }
        }

        return found ? cells : null;
    }
}

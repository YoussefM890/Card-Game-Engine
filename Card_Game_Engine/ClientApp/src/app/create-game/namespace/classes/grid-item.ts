import {VisibilityEnum} from "../enums/visibility.enum";

export class GridItem {
  id: number;
  visibility: VisibilityEnum;
  visibleTo: number[];
  /** Teams whose members see this cell (Specific visibility). */
  visibleToTeams?: number[];
  /** A short name shown on the cell, e.g. "Draw pile". */
  label?: string | null;
  /** The game doesn't use this cell: hidden on the board, never a place to move cards to. */
  unused?: boolean;
  /** Area: this cell is merged over the rectangle to this cell (its bottom-right corner). */
  mergeTo?: number | null;
  /** Layout: how its cards are drawn (pile when left out). */
  layout?: string | null;
  /** Take: "any" lets players take any card (top card when left out). */
  take?: string | null;
}

/** A cell entry that says nothing beyond the defaults (visible to all, no label...): the grid can drop it. */
export function isPlainCell(cell: GridItem): boolean {
  return !cell.label && !cell.unused && cell.mergeTo == null && !cell.layout && !cell.take &&
    (cell.visibility === undefined || cell.visibility === 2) && !cell.visibleTo?.length && !cell.visibleToTeams?.length;
}

/** The settings a cell keeps when its visibility is repainted. */
export function cellSettings(cell: GridItem | undefined): Partial<GridItem> {
  if (!cell) return {};
  const keep: Partial<GridItem> = {};
  if (cell.label) keep.label = cell.label;
  if (cell.unused) keep.unused = true;
  if (cell.mergeTo != null) keep.mergeTo = cell.mergeTo;
  if (cell.layout) keep.layout = cell.layout;
  if (cell.take) keep.take = cell.take;
  return keep;
}

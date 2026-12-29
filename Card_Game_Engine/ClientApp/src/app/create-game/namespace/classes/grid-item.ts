import {VisibilityEnum} from "../enums/visibility.enum";

export class GridItem {
  id: number;
  /** Who sees the cell's cards. Left out = never painted: everyone sees it, and the builder shows no colour. */
  visibility?: VisibilityEnum;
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
  /** The last card of a scatter (v0.61): "anywhere" in the cell; left out = in the middle. */
  lastCard?: string | null;
  /** Take: "any" lets players take any card (top card when left out). */
  take?: string | null;
  /** Reorder (v0.39): the players who see the cards may drag them into their own order. */
  reorder?: boolean | null;
  /** Outline when empty (v0.55): "always" or "never"; left out = automatic (only cells players use themselves). */
  outline?: string | null;
  /** Shown (v0.59): a formula; the cell is on a player's table only while it is true. Left out = always. */
  shownWhen?: string | null;
}

/** A cell entry that says nothing (never painted, no label, not merged...): the grid can drop it. */
export function isPlainCell(cell: GridItem): boolean {
  return !cell.label && !cell.unused && cell.mergeTo == null && !cell.layout && !cell.lastCard && !cell.take && !cell.reorder && !cell.outline && !cell.shownWhen &&
    cell.visibility == null && !cell.visibleTo?.length && !cell.visibleToTeams?.length;
}

/** A cell entry for a tool to fill in: no visibility of its own (see GridItem.visibility). */
export function newCell(id: number): GridItem {
  return {id, visibleTo: [], visibleToTeams: []};
}

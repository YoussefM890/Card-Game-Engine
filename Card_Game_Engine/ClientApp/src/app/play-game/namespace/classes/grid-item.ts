import {Card} from "./card";

/** Where a cell is drawn on the (possibly rotated) board: 1-based row and column, and how many it spans. */
export interface CellArea {
  row: number;
  col: number;
  rows: number;
  cols: number;
}

export class GridItem {
  id: number
  topCard?: Card
  /** Layouts that show several cards: the cards from the top down (null for a pile). */
  cards?: Card[] | null
  /** How many cards the cell holds. */
  count?: number
  label?: string | null
  /** The game doesn't use this cell: it is left blank. */
  unused?: boolean
  /** Merged cells: the board columns and rows the cell covers (as the server sends them, before rotation). */
  spanColumns?: number
  spanRows?: number
  /** A square covered by this merged cell: not drawn. */
  coveredBy?: number | null
  /** Layout name (scatter, fan, row, grid, cascade); null = pile. */
  layout?: string | null
  /** "any": players may take any card of this cell. */
  take?: string | null
  /** Where the board draws it (worked out after rotating the board for the viewer). */
  area?: CellArea
}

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
  /** v0.61: of a pile, the cards that show through the ones on them, which have nothing behind them, from the top down (null: none). */
  under?: Card[] | null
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
  /** v0.61: "anywhere" when the last card of a scatter lies anywhere (each card then says where); null = in the middle. */
  lastCard?: string | null
  /** "any": players may take any card of this cell. */
  take?: string | null
  /** v0.39: this viewer may drag the cell's cards into their own order (sent by the server). */
  canReorder?: boolean
  /** v0.55: while it holds no card, neither its outline nor its name is drawn. */
  quiet?: boolean
  /** v0.59: this viewer's table doesn't show the cell now; its place stays empty (sent by the server). */
  hidden?: boolean
  /** v0.39, Fill the table: this viewer's board draws its cards bigger (the game's board.biggerCards, sent by the server). */
  mine?: boolean
  /** v0.42: the one player who sees this cell's cards while the others don't (a hand); the table puts their plate beside it. */
  ownerId?: number | null
  /** Where the board draws it (worked out after rotating the board for the viewer). */
  area?: CellArea
}

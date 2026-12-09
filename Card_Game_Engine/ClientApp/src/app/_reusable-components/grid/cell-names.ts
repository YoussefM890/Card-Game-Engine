import {GridItem} from "../../play-game/namespace/classes/grid-item";
import {nameFontSize} from "../card/card-visuals";

/*
 * The names of the table's cells (v0.37). A name is never cut and never under cards:
 * - an empty cell shows it in its middle, as large as fits one square;
 * - a cell that holds cards shows it on a strip outside the cell: over a cell on the board's top edge, beside a
 *   cell on its left or right edge (turned, like that seat's cards; a corner reads straight, over or under),
 *   under every other cell.
 * Cells with the same name next to each other (a hand made of one cell per card) show it once, across all of them.
 * Looks only: nothing here changes what a click does.
 */

/** Where a name is drawn, relative to its cell (or group of cells). */
export type NamePlace = 'inside' | 'below' | 'above' | 'left' | 'right';

export interface TableName {
  key: string;
  text: string;
  /** The grid lines of the cell or group ("2 / span 1"). */
  row: string;
  col: string;
  place: NamePlace;
  /** The text's size, in units of the cell or group it belongs to. */
  font: string;
}

/** A cell, or a run of same-named cells, as a rectangle of board squares (1-based). */
interface NameBox {
  text: string;
  row: number;
  col: number;
  rows: number;
  cols: number;
  cells: GridItem[];
}

/** The largest an empty cell's name is drawn, in hundredths of one square's width, and its limits in px. */
const INSIDE_MAX = 22;
const INSIDE_MIN_PX = 7, INSIDE_MAX_PX = 17;
/** A strip's text: as large as fits its cell's side, between these sizes (px). */
const STRIP_MIN = 9.5, STRIP_MAX = 12.5;
/** About how wide a letter is, as a share of the text's size. */
const LETTER = 0.6;

const holdsCards = (cell: GridItem) => !!cell.topCard || (cell.count ?? 0) > 0 || (cell.cards?.length ?? 0) > 0;
const isSquare = (cell: GridItem) => cell.area!.rows === 1 && cell.area!.cols === 1;

/** One box per named cell; same-named single squares in a row (else in a column) share one. */
function boxes(grid: GridItem[]): NameBox[] {
  const named = grid.filter(cell => !cell.unused && cell.coveredBy == null && cell.area && cell.label?.trim());
  const out: NameBox[] = [];
  const box = (cell: GridItem): NameBox => ({
    text: cell.label!.trim(), row: cell.area!.row, col: cell.area!.col, rows: cell.area!.rows, cols: cell.area!.cols, cells: [cell],
  });
  out.push(...named.filter(cell => !isSquare(cell)).map(box));

  let singles = named.filter(isSquare).map(box);
  for (const across of [true, false]) {
    const line = (b: NameBox) => across ? b.row : b.col;
    const place = (b: NameBox) => across ? b.col : b.row;
    singles.sort((a, b) => line(a) - line(b) || place(a) - place(b));
    const left: NameBox[] = [];
    let run: NameBox[] = [];
    const close = () => {
      if (run.length > 1) {
        const first = run[0];
        out.push({
          text: first.text, row: first.row, col: first.col, rows: across ? 1 : run.length, cols: across ? run.length : 1,
          cells: run.flatMap(b => b.cells),
        });
      } else {
        left.push(...run);
      }
      run = [];
    };
    for (const single of singles) {
      const last = run[run.length - 1];
      if (last && (line(last) !== line(single) || place(last) + 1 !== place(single) || last.text !== single.text)) close();
      run.push(single);
    }
    close();
    singles = left;
  }
  out.push(...singles);
  return out;
}

/**
 * The names to draw on a table of this size, for the cells as they are now. With `holding`, as if every cell held
 * cards: where a name may ever be drawn outside its cell (the board keeps room for it, so it doesn't jump).
 */
export function tableNames(grid: GridItem[] | null, rows: number, cols: number, holding = false): TableName[] {
  return boxes(grid ?? []).map(box => {
    const row = `${box.row} / span ${box.rows}`, col = `${box.col} / span ${box.cols}`;
    const key = `${box.row}:${box.col}:${box.rows}:${box.cols}`;
    if (!holding && !box.cells.some(holdsCards)) {
      // As on a card that shows its name: the largest size at which it fits one square, here up to a limit
      const size = Math.min(nameFontSize(box.text), INSIDE_MAX);
      const fits = (size / box.cols).toFixed(2);
      return {key, text: box.text, row, col, place: 'inside', font: `clamp(${INSIDE_MIN_PX}px, ${fits}cqw, ${INSIDE_MAX_PX}px)`};
    }
    // Which edge of the board the cell lies on. A cell standing along a side (a side seat's hand) is named beside
    // it; a corner is named over or under it, where the text reads straight.
    const onTop = box.row === 1, onBottom = box.row + box.rows - 1 === rows;
    const onLeft = box.col === 1, onRight = box.col + box.cols - 1 === cols;
    const side: NamePlace | null = onLeft === onRight ? null : onLeft ? 'left' : 'right';
    let place: NamePlace = 'below';
    if (side && box.rows > box.cols) place = side;
    else if (onTop && !onBottom) place = 'above';
    else if (side && !onBottom) place = side;
    // The strip runs along the cell's side: the text shrinks to fit it before it wraps
    const unit = place === 'left' || place === 'right' ? 'cqh' : 'cqw';
    const fits = (100 / (LETTER * Math.max(box.text.length, 1))).toFixed(2);
    return {key, text: box.text, row, col, place, font: `clamp(${STRIP_MIN}px, ${fits}${unit}, ${STRIP_MAX}px)`};
  });
}

/**
 * Which rows (0-based) may show a name on a strip under them, with the player's choice of names (v0.39): only
 * those rows keep the gap for it. "empty" draws names inside empty cells only, "off" none.
 */
export function rowsWithNamesUnder(grid: GridItem[] | null, rows: number, cols: number, choice: string): boolean[] {
  const under = Array(rows).fill(false);
  if (choice === 'off' || choice === 'empty') return under;
  for (const name of tableNames(grid, rows, cols, true)) {
    if (name.place !== 'below') continue;
    const [start, span] = name.row.split('/ span').map(n => parseInt(n, 10));
    under[start + span - 2] = true;
  }
  return under;
}

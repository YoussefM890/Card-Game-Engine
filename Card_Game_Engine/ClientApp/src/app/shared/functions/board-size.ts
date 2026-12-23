/*
 * How big the table's rows, columns and cards are on screen (v0.39). Pure functions, so the play page and the
 * checks size a board the same way. Looks only: nothing here changes the rules.
 *
 * - Before v0.39 every square was card-shaped (3 wide, 4 high) and every row had a 22 px gap under it for cell
 *   names. Now a row has that gap only when a name may be drawn under it (every game).
 * - Fill the table (the game's `board.fill`): the board uses the table's whole width and height. Rows and columns
 *   get room from what they hold (the viewer's own bigger cards more, nothing less), and every card on the table
 *   has one size, as on a real table; a cell only gives its cards room to spread. The cells the game's
 *   `biggerCards` names (the viewer's own hand, by default) fit their own, bigger space instead.
 */

/**
 * The game's board settings, as in its JSON (`board`). Fill the table is on unless the game says `fill: false`
 * (v0.42; before, it was off unless the game said true); the other fields missing = the defaults.
 */
export interface BoardSettings {
  fill?: boolean | null;
  /** With fill: whose cells show bigger cards on each screen: only yours (default), your group's, or none. */
  biggerCards?: 'mine' | 'group' | 'none' | null;
  bestHeld?: 'any' | 'upright' | 'side' | null;
}

/** Keeps only the fields CGE knows, with known values; null when everything is as before. */
export function normalizeBoard(value: any): BoardSettings | null {
  if (!value || typeof value !== 'object') return null;
  const fill = value.fill !== false;
  const biggerCards = ['group', 'none'].includes(value.biggerCards) ? value.biggerCards : null;
  const bestHeld = ['upright', 'side'].includes(value.bestHeld) ? value.bestHeld : null;
  if (fill && !biggerCards && !bestHeld) return null;
  return {fill, biggerCards, bestHeld};
}

/** Gaps between columns, between rows, and under a row whose cells may show a name there (px). */
export const COL_GAP = 8;
export const ROW_GAP = 8;
export const NAME_GAP = 22;
/** A gap that holds a name keeps at least a line of the largest name text (12.5 px * 1.15) and its 5 px margin, however small the board. */
export const NAME_MIN_GAP = 20;
/** The largest square, in px of width (as before v0.39). */
const MAX_SQUARE = 150;
/**
 * With fill: a square is at most twice as wide as it is high, and at most twice as high as wide (v0.42; before, at
 * least card-shaped, which left an upright phone's height unused and its hands tiny).
 */
const MIN_ASPECT = 1 / 2;
const MAX_ASPECT = 2;
/**
 * Low squares (a phone on its side, where the height is what is short) may be up to three times as wide as high:
 * the width is spare there and the hands lying across need it. From SMALL_SQUARE down to half of it.
 */
const MAX_ASPECT_LOW = 3;
/** Below this square height (px), the gaps shrink with it (a phone). */
const SMALL_SQUARE = 60;
/** With fill, the room of a row or column compared with a plain one: across bigger cards, and with nothing in it. */
export const BIGGER_ROOM = 1.7;
export const EMPTY_ROOM = 0.35;

/**
 * Does a cell spanning these squares hold its cards upright (a row along its width) or sideways? Decided from the
 * board, never from the screen, so a cell looks the same on every screen: a square counts as 3 wide by 4 high
 * (card-shaped, as before v0.39).
 */
export function isAcross(cols: number, rows: number): boolean {
  return cols * 3 > rows * 4;
}

/** What the sizing needs to know of a cell, as this viewer's board places it (1-based rows and columns). */
export interface SizedCell {
  area?: { row: number, col: number, rows: number, cols: number };
  /** The game draws this cell's cards bigger on this viewer's screen (its `biggerCards`, worked out by the server). */
  mine?: boolean;
  unused?: boolean;
  coveredBy?: number | null;
  layout?: string | null;
  cards?: unknown[] | null;
}

/**
 * What the rows and columns hold, as this viewer sees the board (with fill): a row or column across which a
 * bigger-cards cell lies gets more room, one with nothing in it (only Not used squares) less.
 */
export interface TrackContent {
  biggerRows: boolean[];
  biggerCols: boolean[];
  emptyRows: boolean[];
  emptyCols: boolean[];
}

export function trackContent(grid: SizedCell[], rows: number, cols: number): TrackContent {
  const content: TrackContent = {
    biggerRows: Array(rows).fill(false), biggerCols: Array(cols).fill(false),
    emptyRows: Array(rows).fill(true), emptyCols: Array(cols).fill(true),
  };
  for (const cell of grid) {
    const a = cell.area;
    if (!a || cell.coveredBy != null || cell.unused) continue;
    for (let r = a.row; r < a.row + a.rows; r++) content.emptyRows[r - 1] = false;
    for (let c = a.col; c < a.col + a.cols; c++) content.emptyCols[c - 1] = false;
    if (!cell.mine) continue;
    // A hand lies along its long side: the rows (or columns) across it get the room for bigger cards
    if (isAcross(a.cols, a.rows)) {
      for (let r = a.row; r < a.row + a.rows; r++) content.biggerRows[r - 1] = true;
    } else {
      for (let c = a.col; c < a.col + a.cols; c++) content.biggerCols[c - 1] = true;
    }
  }
  return content;
}

export interface BoardTracks {
  /** Each column's and row's size in px, and the gap under each row but the last. */
  columns: number[];
  rows: number[];
  rowGaps: number[];
  /** The gap between columns (px). */
  colGap: number;
  width: number;
  height: number;
  /** One plain square, in px: the size a single card (a pile) keeps without fill. */
  unitWidth: number;
  unitHeight: number;
  /** With fill: the table's one card size, a card's height in px (tableCardHeight); else none. */
  cardHeight?: number | null;
}

/** The board part of the way (0 to 1) from one size to another, for a board that glides there. */
export function tracksBetween(from: BoardTracks, to: BoardTracks, part: number): BoardTracks {
  const mid = (a: number, b: number) => a + (b - a) * part;
  const each = (a: number[], b: number[]) => b.map((size, i) => mid(a[i] ?? size, size));
  return {
    columns: each(from.columns, to.columns), rows: each(from.rows, to.rows), rowGaps: each(from.rowGaps, to.rowGaps),
    colGap: mid(from.colGap, to.colGap), width: mid(from.width, to.width), height: mid(from.height, to.height),
    unitWidth: mid(from.unitWidth, to.unitWidth), unitHeight: mid(from.unitHeight, to.unitHeight),
    cardHeight: from.cardHeight && to.cardHeight ? mid(from.cardHeight, to.cardHeight) : to.cardHeight,
  };
}

/**
 * The sizes of a board's tracks in a space of `width` x `height` px. `gapUnder[i]`: row i may show a name under
 * it (it gets the name gap instead of the plain one). `content`: what the tracks hold (with fill).
 */
export function boardTracks(cols: number, rows: number, board: BoardSettings | null | undefined,
                            gapUnder: boolean[], width: number, height: number,
                            content: TrackContent | null = null): BoardTracks {
  const tracks = sizeTracks(cols, rows, board, gapUnder, width, height, 1, content);
  // A small board (a phone) has small gaps too: they shrink with the squares, down to a few px
  if (tracks.unitHeight >= SMALL_SQUARE) return tracks;
  return sizeTracks(cols, rows, board, gapUnder, width, height, Math.max(0.3, tracks.unitHeight / SMALL_SQUARE), content);
}

function sizeTracks(cols: number, rows: number, board: BoardSettings | null | undefined, gapUnder: boolean[],
                    width: number, height: number, gapScale: number, content: TrackContent | null): BoardTracks {
  const fill = board?.fill === true;
  const colGap = COL_GAP * gapScale;
  const rowGaps = Array.from({length: Math.max(0, rows - 1)},
    (_, i) => gapUnder[i] ? Math.max(NAME_MIN_GAP, NAME_GAP * gapScale) : ROW_GAP * gapScale);
  const freeW = Math.max(1, width - colGap * Math.max(0, cols - 1));
  const freeH = Math.max(1, height - rowGaps.reduce((a, b) => a + b, 0));
  const room = (bigger: boolean[] | undefined, empty: boolean[] | undefined) => (i: number) =>
    !fill || !content ? 1 : bigger?.[i] ? BIGGER_ROOM : empty?.[i] ? EMPTY_ROOM : 1;
  const colWeights = Array.from({length: cols}, (_, i) => room(content?.biggerCols, content?.emptyCols)(i));
  const rowWeights = Array.from({length: rows}, (_, i) => room(content?.biggerRows, content?.emptyRows)(i));
  const sumW = colWeights.reduce((a, b) => a + b, 0);
  const sumH = rowWeights.reduce((a, b) => a + b, 0);

  let unitW: number, unitH: number;
  if (!fill) {
    // Card-shaped squares, as before: as big as fits both ways
    unitW = Math.max(1, Math.min(freeW / sumW, (freeH / sumH) * 3 / 4, MAX_SQUARE));
    unitH = unitW * 4 / 3;
  } else {
    unitH = freeH / sumH;
    unitW = freeW / sumW;
    // A square: between twice as high as wide and twice as wide as high (the rest stays empty table)
    const low = Math.min(1, Math.max(0, (SMALL_SQUARE - unitH) / (SMALL_SQUARE / 2)));
    const maxAspect = MAX_ASPECT + (MAX_ASPECT_LOW - MAX_ASPECT) * low;
    if (unitW > unitH * maxAspect) unitW = unitH * maxAspect;
    if (unitW < unitH * MIN_ASPECT) unitH = unitW / MIN_ASPECT;
  }
  const columns = colWeights.map(w => unitW * w);
  const rowsPx = rowWeights.map(w => unitH * w);
  return {
    columns, rows: rowsPx, rowGaps, colGap,
    width: columns.reduce((a, b) => a + b, 0) + colGap * Math.max(0, cols - 1),
    height: rowsPx.reduce((a, b) => a + b, 0) + rowGaps.reduce((a, b) => a + b, 0),
    unitWidth: unitW, unitHeight: unitH,
  };
}

/** A cell's rectangle in px on a board of these tracks. */
export function cellRect(t: BoardTracks, a: { row: number, col: number, rows: number, cols: number }): { width: number, height: number } {
  let width = t.colGap * (a.cols - 1), height = 0;
  for (let c = a.col - 1; c < a.col - 1 + a.cols; c++) width += t.columns[c] ?? 0;
  for (let r = a.row - 1; r < a.row - 1 + a.rows; r++) {
    height += t.rows[r] ?? 0;
    if (r < a.row - 2 + a.rows) height += t.rowGaps[r] ?? 0;
  }
  return {width, height};
}

/**
 * With fill: one card size for every cell of the table (a real table's cards are all the same size; a spot only
 * gives them room to spread or overlap), except the bigger-cards cells, which fit their own space. It is the
 * biggest card that fits the tightest cell: a card's height in px.
 */
export function tableCardHeight(t: BoardTracks, grid: SizedCell[]): number {
  let best = Infinity;
  for (const cell of grid) {
    const a = cell.area;
    if (!a || cell.coveredBy != null || cell.unused || cell.mine) continue;
    const {width, height} = cellRect(t, a);
    let fits: number;
    if (cell.layout === 'fan' || cell.layout === 'row') {
      // Fans and rows lie along their long side (as the board decides): the short side holds the card
      const across = isAcross(a.cols, a.rows);
      const short = across ? height : width, long = across ? width : height;
      fits = Math.min(short, long * 4 / 3) * (cell.layout === 'fan' ? 0.82 : 0.92);
    } else {
      fits = Math.min(height, width * 4 / 3) * (cell.cards ? 0.92 : 1);
    }
    if (fits > 0) best = Math.min(best, fits);
  }
  return Number.isFinite(best) ? best : t.unitHeight;
}

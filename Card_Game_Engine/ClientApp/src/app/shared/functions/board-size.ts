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
 * - Gaps (v0.61, the game's `gapWidth` and `gapHeight`): how far apart the cells stand, in the numbers of the usual
 *   gap (8). Every gap of the board gets smaller or bigger in the same way, on every screen. Below the usual gap the
 *   squares get a card's shape again (else a stretched square would leave space around its card all the same), so at
 *   0 the cells of one card really touch.
 * - The free space (v0.61, the game's `freeSpace`, on unless it says false): a filled table whose gaps are smaller than usual
 *   would leave the rest of the table empty. Then only the cells whose cards can touch stay together (staysTogether); the
 *   others lie where the usual gaps put them, and what stays together moves toward its middle (openLines).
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
  /** How far apart the columns and the rows stand (0 to MOST_GAP); missing = USUAL_GAP. */
  gapWidth?: number | null;
  gapHeight?: number | null;
  /** With fill and gaps smaller than usual: hands and empty squares use the rest of the table (missing = true). */
  freeSpace?: boolean | null;
}

/** The gaps a board is drawn with: between columns (width) and between rows (height). */
export interface Gaps {
  width: number;
  height: number;
}

export const USUAL_GAP = 8;
export const MOST_GAP = 24;
/** The gaps the Board page offers with one click. */
export const GAP_SIZES = [{name: 'Small', gap: 2}, {name: 'Medium', gap: USUAL_GAP}, {name: 'Big', gap: 16}];
/** Up to here the cells count as standing close: no name fits between them, and what marks a cell stays inside it. */
const CLOSE_GAP = 2;

const gapIn = (value: unknown) => typeof value === 'number' && Number.isFinite(value) ? Math.max(0, Math.min(MOST_GAP, value)) : null;

export function gapsOf(board: BoardSettings | null | undefined): Gaps {
  return {width: gapIn(board?.gapWidth) ?? USUAL_GAP, height: gapIn(board?.gapHeight) ?? USUAL_GAP};
}

export const standsClose = (gap: number) => gap <= CLOSE_GAP;

export function hasSmallGaps(board: BoardSettings | null | undefined): boolean {
  const gaps = gapsOf(board);
  return Math.min(gaps.width, gaps.height) < USUAL_GAP;
}

/** Whether a filled board of these settings gives its free space away: its gaps are smaller than usual, and the game allows it. */
export const usesFreeSpace = (board: BoardSettings | null | undefined) => board?.freeSpace !== false && hasSmallGaps(board);

/** The settings as a seat sees the board: turned a quarter, its columns are rows, and so are the gaps. */
export function turnedBoard<T extends BoardSettings | null | undefined>(board: T, quarterTurns: number): T {
  return board && quarterTurns % 2 ? {...board, gapWidth: board.gapHeight, gapHeight: board.gapWidth} : board;
}

/** Keeps only the fields CGE knows, with known values; null when everything is as before. */
export function normalizeBoard(value: any): BoardSettings | null {
  if (!value || typeof value !== 'object') return null;
  const fill = value.fill !== false;
  const biggerCards = ['group', 'none'].includes(value.biggerCards) ? value.biggerCards : null;
  const bestHeld = ['upright', 'side'].includes(value.bestHeld) ? value.bestHeld : null;
  // The usual gap is not written: such a game is the file it always was
  const gaps = Object.fromEntries((['gapWidth', 'gapHeight'] as const).map(key => [key, gapIn(value[key])])
    .filter(([, gap]) => gap !== null && gap !== USUAL_GAP));
  const tight = value.freeSpace === false;
  if (fill && !biggerCards && !bestHeld && !tight && !Object.keys(gaps).length) return null;
  return {fill, biggerCards, bestHeld, ...gaps, ...(tight ? {freeSpace: false} : {})};
}

/** What a gap under a row whose cells may show a name there has more than a plain one (px): the usual one is 22 px. */
const NAME_MORE = 14;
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
/** The shape of a card, and of a square that is not stretched: 3 wide, 4 high. */
const CARD_ASPECT = 3 / 4;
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

/** Where a cell lies on the board, as this viewer sees it: 1-based, with the squares it spans. */
interface Area { row: number, col: number, rows: number, cols: number }

/** Which side of the table a cell lies on: how far off the middle its row and its column are, of the whole board. */
export function offMiddle(a: Area, rows: number, cols: number): { row: number, col: number } {
  return {row: (a.row - 1 + a.rows / 2 - rows / 2) / rows, col: (a.col - 1 + a.cols / 2 - cols / 2) / cols};
}

/**
 * Whether this cell's cards lie across it (upright) or down it (sideways). A single square has no long side: there a hand lies
 * as its player holds it, upright at the top and the bottom of the table, and sideways only at its sides (v0.63).
 */
export function liesAcross(a: Area, rows: number, cols: number): boolean {
  if (a.rows > 1 || a.cols > 1) return isAcross(a.cols, a.rows);
  const off = offMiddle(a, rows, cols);
  return Math.abs(off.row) >= Math.abs(off.col);
}

/** What the sizing needs to know of a cell, as this viewer's board places it (1-based rows and columns). */
export interface SizedCell {
  area?: Area;
  /** The game draws this cell's cards bigger on this viewer's screen (its `biggerCards`, worked out by the server). */
  mine?: boolean;
  unused?: boolean;
  coveredBy?: number | null;
  layout?: string | null;
  cards?: unknown[] | null;
  id?: number;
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
    if (liesAcross(a, rows, cols)) {
      for (let r = a.row; r < a.row + a.rows; r++) content.biggerRows[r - 1] = true;
    } else {
      for (let c = a.col; c < a.col + a.cols; c++) content.biggerCols[c - 1] = true;
    }
  }
  return content;
}

/** The lines between the columns and between the rows (line i lies behind track i): true where the two sides stay together. */
export interface Together {
  cols: boolean[];
  rows: boolean[];
}

/** A cell that shows its cards as one card, or on one heap: beside another one like it the two make one picture. */
const isOnePlace = (cell: SizedCell | null) => !!cell && (!cell.layout || cell.layout === 'pile' || cell.layout === 'scatter');

/** The cell on each square of the board (null: a square not used). */
function cellsAt(grid: SizedCell[], rows: number, cols: number): (SizedCell | null)[][] {
  const at: (SizedCell | null)[][] = Array.from({length: rows}, () => Array(cols).fill(null));
  for (const cell of grid) {
    const a = cell.area;
    if (!a || cell.coveredBy != null || cell.unused) continue;
    for (let r = a.row - 1; r < a.row - 1 + a.rows; r++) for (let c = a.col - 1; c < a.col - 1 + a.cols; c++) if (at[r]) at[r][c] = cell;
  }
  return at;
}

/**
 * Which lines of a board stay together when its gaps are small: those where, in any row (or column), two different cells
 * meet that would touch with cards on both (Pile or Scatter, of any size), and the lines inside such a cell, which would grow
 * away from its neighbour otherwise. All others may open: a cell that spreads its cards, or a square not used, lies there.
 *
 * Only the game's own setup counts (never the cards lying there, nor whether a cell is shown now), so a board never moves
 * because of a turn.
 */
export function staysTogether(grid: SizedCell[], rows: number, cols: number): Together {
  const at = cellsAt(grid, rows, cols);
  const together: Together = {cols: Array(Math.max(0, cols - 1)).fill(false), rows: Array(Math.max(0, rows - 1)).fill(false)};
  const meet = (a: SizedCell | null, b: SizedCell | null, lines: boolean[], line: number, from: 'row' | 'col', size: 'rows' | 'cols') => {
    if (a === b || !isOnePlace(a) || !isOnePlace(b)) return;
    lines[line] = true;
    for (const {area} of [a!, b!]) for (let i = 0; i < area![size] - 1; i++) lines[area![from] - 1 + i] = true;
  };
  for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) {
    if (c + 1 < cols) meet(at[r][c], at[r][c + 1], together.cols, c, 'col', 'cols');
    if (r + 1 < rows) meet(at[r][c], at[r + 1][c], together.rows, r, 'row', 'rows');
  }
  return together;
}

/** What boardTracks needs to give the free space away: what stays together, and where names go under rows at the usual gaps. */
export interface FreeSpace {
  together: Together;
  gapUnder: boolean[];
}

export interface BoardTracks {
  /** Each column's and row's size in px, the gap beside each column and the one under each row but the last. */
  columns: number[];
  rows: number[];
  rowGaps: number[];
  colGaps: number[];
  /** The game's gaps, as they were asked for (gapsOf). */
  gaps: Gaps;
  width: number;
  height: number;
  /** One plain square, in px: the size a single card (a pile) keeps without fill. */
  unitWidth: number;
  unitHeight: number;
  /** With fill: the table's one card size, a card's height in px (tableCardHeight); else none. */
  cardHeight?: number | null;
  /** With fill: the height of a cell that shows one card (pileCardHeight). */
  pileHeight?: number | null;
  /** The rows under which a line opened, far enough for a cell's name, though the game's gaps leave no line for one. */
  openUnder?: boolean[];
  /** The free space is given away and no two cells of this board could touch: its piles need not grow to do so. */
  apart?: boolean;
}

/** The board part of the way (0 to 1) from one size to another, for a board that glides there. */
export function tracksBetween(from: BoardTracks, to: BoardTracks, part: number): BoardTracks {
  const mid = (a: number, b: number) => a + (b - a) * part;
  const each = (a: number[], b: number[]) => b.map((size, i) => mid(a[i] ?? size, size));
  return {
    columns: each(from.columns, to.columns), rows: each(from.rows, to.rows), rowGaps: each(from.rowGaps, to.rowGaps),
    colGaps: each(from.colGaps, to.colGaps), width: mid(from.width, to.width), height: mid(from.height, to.height),
    unitWidth: mid(from.unitWidth, to.unitWidth), unitHeight: mid(from.unitHeight, to.unitHeight),
    cardHeight: from.cardHeight && to.cardHeight ? mid(from.cardHeight, to.cardHeight) : to.cardHeight,
    pileHeight: from.pileHeight && to.pileHeight ? mid(from.pileHeight, to.pileHeight) : to.pileHeight,
    gaps: to.gaps, openUnder: to.openUnder, apart: to.apart,
  };
}

/**
 * The sizes of a board's tracks in a space of `width` x `height` px. `gapUnder[i]`: row i may show a name under
 * it (it gets the name gap instead of the plain one). `content`: what the tracks hold (with fill). `free` (with fill):
 * a board whose gaps are smaller than usual uses the free space (usesFreeSpace).
 */
export function boardTracks(cols: number, rows: number, board: BoardSettings | null | undefined,
                            gapUnder: boolean[], width: number, height: number,
                            content: TrackContent | null = null, free: FreeSpace | null = null): BoardTracks {
  const tight = scaledTracks(cols, rows, board, gapUnder, width, height, content);
  if (!free || board?.fill !== true || !usesFreeSpace(board)) return tight;
  const {width: beside, height: under} = tight.gaps;
  const usual = scaledTracks(cols, rows, {...board, gapWidth: Math.max(beside, USUAL_GAP), gapHeight: Math.max(under, USUAL_GAP)},
    free.gapUnder, width, height, content);
  const across = beside < USUAL_GAP ? openLines(tight.columns, tight.colGaps, usual.columns, usual.colGaps, free.together.cols) : null;
  const down = under < USUAL_GAP ? openLines(tight.rows, tight.rowGaps, usual.rows, usual.rowGaps, free.together.rows) : null;
  return {
    ...tight,
    ...(across ? {columns: across.sizes, colGaps: across.gaps, width: total(across.sizes, across.gaps)} : {}),
    ...(down ? {rows: down.sizes, rowGaps: down.gaps, height: total(down.sizes, down.gaps)} : {}),
    openUnder: Array.from({length: rows}, (_, i) =>
      !!down && !free.together.rows[i] && !!free.gapUnder[i] && down.gaps[i] > NAME_MIN_GAP - 0.5),
    apart: ![...free.together.cols, ...free.together.rows].includes(true),
  };
}

const sum = (numbers: number[]) => numbers.reduce((a, b) => a + b, 0);
const total = (sizes: number[], gaps: number[]) => sum(sizes) + sum(gaps);

/**
 * Gives the space a tight board leaves (compared with the usual gaps, so never more than those use) to the lines that may
 * open: a track that belongs to nothing gets the size and the gaps it has at the usual gaps, and what the tracks that stay
 * together leave of theirs goes half to each side of them (all of it to one side at the board's edge). So everything outside
 * them lies where the usual gaps put it. Null: there is no such space, or no line to give it to.
 */
function openLines(sizes: number[], gaps: number[], usualSizes: number[], usualGaps: number[], together: boolean[]):
  { sizes: number[], gaps: number[] } | null {
  const free = total(usualSizes, usualGaps) - total(sizes, gaps);
  if (free <= 0) return null;
  const moreSize = sizes.map(() => 0), moreGap = gaps.map(() => 0);
  for (let first = 0, last = 0; last < sizes.length; last++) {
    if (last < gaps.length && together[last]) continue;
    const of = (all: number[], lines: number[]) => total(all.slice(first, last + 1), lines.slice(first, last));
    const more = Math.max(0, of(usualSizes, usualGaps) - of(sizes, gaps));
    const sides = [first - 1, last].filter(line => line >= 0 && line < gaps.length);
    if (first === last) moreSize[first] = more;
    else for (const line of sides) moreGap[line] += more / sides.length;
    if (last < gaps.length) moreGap[last] += Math.max(0, usualGaps[last] - gaps[last]);
    first = last + 1;
  }
  const wanted = total(moreSize, moreGap);
  if (!wanted) return null;
  const part = free / wanted;
  return {sizes: sizes.map((size, i) => size + moreSize[i] * part), gaps: gaps.map((gap, i) => gap + moreGap[i] * part)};
}

function scaledTracks(cols: number, rows: number, board: BoardSettings | null | undefined, gapUnder: boolean[],
                      width: number, height: number, content: TrackContent | null): BoardTracks {
  const tracks = sizeTracks(cols, rows, board, gapUnder, width, height, 1, content);
  // A small board (a phone) has small gaps too: they shrink with the squares, down to a few px
  if (tracks.unitHeight >= SMALL_SQUARE) return tracks;
  return sizeTracks(cols, rows, board, gapUnder, width, height, Math.max(0.3, tracks.unitHeight / SMALL_SQUARE), content);
}

function sizeTracks(cols: number, rows: number, board: BoardSettings | null | undefined, gapUnder: boolean[],
                    width: number, height: number, gapScale: number, content: TrackContent | null): BoardTracks {
  const fill = board?.fill === true;
  const gaps = gapsOf(board);
  // (a thin line stays a line: a gap is at least 1 px, if there is one)
  const px = (gap: number) => Math.max(Math.min(1, gap), gap * gapScale);
  const colGaps = Array.from({length: Math.max(0, cols - 1)}, () => px(gaps.width));
  const rowGaps = Array.from({length: Math.max(0, rows - 1)},
    (_, i) => gapUnder[i] ? Math.max(NAME_MIN_GAP, (gaps.height + NAME_MORE) * gapScale) : px(gaps.height));
  const freeW = Math.max(1, width - sum(colGaps));
  const freeH = Math.max(1, height - sum(rowGaps));
  const room = (bigger: boolean[] | undefined, empty: boolean[] | undefined) => (i: number) =>
    !fill || !content ? 1 : bigger?.[i] ? BIGGER_ROOM : empty?.[i] ? EMPTY_ROOM : 1;
  const colWeights = Array.from({length: cols}, (_, i) => room(content?.biggerCols, content?.emptyCols)(i));
  const rowWeights = Array.from({length: rows}, (_, i) => room(content?.biggerRows, content?.emptyRows)(i));
  const sumW = sum(colWeights), sumH = sum(rowWeights);

  let unitW: number, unitH: number;
  if (!fill) {
    // Card-shaped squares, as before: as big as fits both ways
    unitW = Math.max(1, Math.min(freeW / sumW, (freeH / sumH) * CARD_ASPECT, MAX_SQUARE));
    unitH = unitW / CARD_ASPECT;
  } else {
    unitH = freeH / sumH;
    unitW = freeW / sumW;
    // A square: between twice as high as wide and twice as wide as high (the rest stays empty table)
    const low = Math.min(1, Math.max(0, (SMALL_SQUARE - unitH) / (SMALL_SQUARE / 2)));
    // Closer than usual, a square may be stretched less and less, down to a card's shape (v0.61)
    const between = (gap: number, limit: number) => CARD_ASPECT + (limit - CARD_ASPECT) * stretchAt(gap);
    const maxAspect = between(gaps.width, MAX_ASPECT + (MAX_ASPECT_LOW - MAX_ASPECT) * low);
    const minAspect = between(gaps.height, MIN_ASPECT);
    if (unitW > unitH * maxAspect) unitW = unitH * maxAspect;
    if (unitW < unitH * minAspect) unitH = unitW / minAspect;
  }
  const columns = colWeights.map(w => unitW * w);
  const rowsPx = rowWeights.map(w => unitH * w);
  return {
    columns, rows: rowsPx, rowGaps, colGaps, gaps,
    width: total(columns, colGaps), height: total(rowsPx, rowGaps),
    unitWidth: unitW, unitHeight: unitH,
  };
}

/** How much of the usual stretching is left at this gap: all of it from the usual gap on, none where cells stand close. */
function stretchAt(gap: number): number {
  return Math.max(0, Math.min(1, (gap - CLOSE_GAP) / (USUAL_GAP - CLOSE_GAP)));
}

/** A cell's rectangle in px on a board of these tracks. */
export function cellRect(t: BoardTracks, a: { row: number, col: number, rows: number, cols: number }): { width: number, height: number } {
  let width = 0, height = 0;
  for (let c = a.col - 1; c < a.col - 1 + a.cols; c++) {
    width += t.columns[c] ?? 0;
    if (c < a.col - 2 + a.cols) width += t.colGaps[c] ?? 0;
  }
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
      const across = liesAcross(a, t.rows.length, t.columns.length);
      const short = across ? height : width, long = across ? width : height;
      fits = Math.min(short, long * 4 / 3) * (cell.layout === 'fan' ? 0.82 : 0.92);
    } else {
      fits = Math.min(height, width * 4 / 3) * (cell.cards ? 0.92 : 1);
    }
    if (fits > 0) best = Math.min(best, fits);
  }
  return Number.isFinite(best) ? best : t.unitHeight;
}

/**
 * With fill: the height of a cell that shows one card. At the usual gaps it is the table's one card size (`cardHeight`),
 * which a fan or a row may make smaller than a square; where cells stand closer than that, such a cell grows to its
 * whole square, so that it reaches the ones beside it (on a board where none could touch, it stays one card size).
 */
export function pileCardHeight(t: BoardTracks, cardHeight: number): number {
  if (t.apart) return cardHeight;
  const square = Math.max(cardHeight, Math.min(t.unitHeight, t.unitWidth / CARD_ASPECT));
  return cardHeight + (square - cardHeight) * (1 - Math.min(stretchAt(t.gaps.width), stretchAt(t.gaps.height)));
}

/** The outline of a cell that shows one card, as the styles draw it (.sized, .one-size); null: the cell fills its space. */
export function cardOutline(t: BoardTracks, cell: SizedCell): { width: number, height: number } | null {
  const a = cell.area;
  if (!a || cell.cards || ((a.rows > 1 || a.cols > 1) && !t.cardHeight)) return null;
  const space = cellRect(t, a);
  const height = Math.min(space.height, t.pileHeight || t.cardHeight || t.unitHeight);
  return {height, width: Math.min(space.width, height * CARD_ASPECT)};
}

export type Side = 'left' | 'right' | 'top' | 'bottom';

/** On which sides a cell has another one close by, and on which of them the two touch (no gap at all). */
export interface CloseSides {
  close: Set<Side>;
  touches: Set<Side>;
}

/**
 * The cells that stand close to each other, by id (none at the usual gaps). A cell drawn as a card inside a bigger space
 * (a pile across several squares) does not reach its neighbours, so on that side it is close to none; nor are the cells on
 * the two sides of a line that opened.
 */
export function closeCells(t: BoardTracks, grid: SizedCell[], rows: number, cols: number): Map<number, CloseSides> {
  const out = new Map<number, CloseSides>();
  const beside = standsClose(t.gaps.width), under = standsClose(t.gaps.height);
  if (!beside && !under) return out;
  const at = cellsAt(grid, rows, cols);
  const wide = new Set<SizedCell>(), high = new Set<SizedCell>();
  for (const cell of grid) {
    const a = cell.area;
    if (!a || cell.coveredBy != null || cell.unused) continue;
    const drawn = cardOutline(t, cell), space = cellRect(t, a);
    if (!drawn || drawn.width > space.width - 0.6) wide.add(cell);
    if (!drawn || drawn.height > space.height - 0.6) high.add(cell);
  }
  const meet = (a: SizedCell | null, b: SizedCell | null, reach: Set<SizedCell>, gap: number, line: number, of: Side, to: Side) => {
    if (!a || !b || a === b || !reach.has(a) || !reach.has(b) || line > gap + 0.5) return;
    for (const [cell, side] of [[a, of], [b, to]] as const) {
      const sides = out.get(cell.id!) ?? {close: new Set<Side>(), touches: new Set<Side>()};
      out.set(cell.id!, sides);
      sides.close.add(side);
      if (gap === 0) sides.touches.add(side);
    }
  };
  for (let r = 0; r < rows; r++) for (let c = 0; c < cols; c++) {
    if (beside && c + 1 < cols) meet(at[r][c], at[r][c + 1], wide, t.gaps.width, t.colGaps[c], 'right', 'left');
    if (under && r + 1 < rows) meet(at[r][c], at[r + 1][c], high, t.gaps.height, t.rowGaps[r], 'bottom', 'top');
  }
  return out;
}

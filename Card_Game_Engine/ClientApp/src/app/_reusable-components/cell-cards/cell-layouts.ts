/**
 * Layouts: how a cell's cards are drawn (v0.35). Looks only: the server decides which cards a player gets and who
 * may take what; a layout only says where each card sits in the cell's area. Each layout is one function with the
 * same shape, so adding one never touches anything else.
 */

/** Where one card sits, in pixels inside the cell's area: its centre, size and turn. */
export interface CardPlace {
  x: number;
  y: number;
  width: number;
  height: number;
  rotate: number;
}

/** Which way the cards' tops point: towards the middle of the table, as players hold their cards. */
export type Facing = 'up' | 'down' | 'left' | 'right';

/** v0.61: where a card lies in its cell: how far along the room it has there, 0 to 1 from the left and from the top. */
export interface CardSpot {
  x: number;
  y: number;
}

/** What a layout may know about where it sits besides its size. */
export interface LayoutContext {
  /** The size of one square of the board, in px (a merged cell is several squares). */
  unitWidth: number;
  unitHeight: number;
  facing: Facing;
  /**
   * Whether a row or fan runs across the cell (cards upright) or down it (cards sideways), as the board decides
   * (v0.39, board-size.ts `isAcross`), so it is the same on every screen. Missing: by the cell's shape on screen.
   */
  across?: boolean;
  /** The cell is a single square (not merged): a pile there keeps the middle squares' card size. */
  square?: boolean;
  /**
   * v0.39, Fill the table: the table's one card size (a card's height in px): no card is drawn bigger, so every
   * cell's cards are the same size and a bigger cell only gives them more room. Missing: no limit.
   */
  maxCard?: number;
  /**
   * v0.42: the viewer picks cards from this cell (their own hand): a crowded fan or row may wrap into two rows, so
   * a finger can tell the cards apart.
   */
  wrap?: boolean;
  /**
   * v0.61, a scatter whose last card lies anywhere: the spots the server gave its cards, in their order (one without a spot
   * lies where it always would). Missing: the last card lies in the middle.
   */
  spots?: (CardSpot | null | undefined)[];
}

/**
 * Places `count` cards in an area of `width` x `height` px. Index 0 is the top card (the newest); the result has
 * one place per card in the same order. `ids` are the card ids (0 for a face-down card), used by layouts that
 * want a stable look per card.
 */
export type CellLayoutFn = (count: number, width: number, height: number, ids: number[],
                            context: LayoutContext) => CardPlace[];

/** Card shape: 3 wide, 4 high. */
const RATIO = 3 / 4;

/** In a fan or row that overlaps: the least of a card's width that stays visible (room for the corner index). */
const STRIP = 0.24;

/** In two rows: how far down a card the front row starts (the back row's cards show their top half). */
const LAP = 0.5;

/**
 * v0.42, a crowded hand the viewer picks from, laid in two rows instead of one: the older half behind (the tops
 * of its cards show, with their corner index), the newer half in front. Only when one row is crowded (each card
 * shows less than 0.3 of its width), and two rows show clearly more of each card without much smaller cards;
 * else null. `one`: the one-row card width and step; `maxStep`: the widest step, in card widths.
 */
function twoRows(count: number, W: number, H: number, one: { w: number, step: number }, maxStep: number,
                 maxCard?: number): CardPlace[] | null {
  if (count < 6 || one.step >= one.w * 0.3) return null;
  const back = Math.ceil(count / 2), front = count - back;
  let h = Math.min(H * 0.94 / (1 + LAP), maxCard ?? Infinity);
  let w = h * RATIO;
  if (w > W / (1 + STRIP * (back - 1))) {
    w = W / (1 + STRIP * (back - 1));
    h = w / RATIO;
  }
  const step = Math.min(w * maxStep, (W - w) / (back - 1));
  // Strips a finger cannot pick (under 26 px) are worth smaller cards: two rows then win down to 60% of the width.
  if (w < one.w * (one.step < 26 ? 0.6 : 0.85) || step < one.step * 1.4) return null;
  const top = (H - h * (1 + LAP)) / 2 + h / 2;
  const startBack = W / 2 - (step * (back - 1)) / 2, startFront = W / 2 - (step * (front - 1)) / 2;
  return Array.from({length: count}, (_, i) => {
    const k = count - 1 - i; // 0 = the oldest: the back row's left end
    return k < back
      ? {x: startBack + step * k, y: top, width: w, height: h, rotate: 0}
      : {x: startFront + step * (k - back), y: top + h * LAP, width: w, height: h, rotate: 0};
  });
}

/** The biggest upright card that fits a box, a little smaller than the box. */
function fit(width: number, height: number, margin = 0.92, cap = Infinity): { w: number, h: number } {
  const h = Math.min(Math.min(height, width / RATIO) * margin, cap);
  return {w: h * RATIO, h};
}

/**
 * A neat pile. On a single square it keeps the size of a card on a middle square, however big that square is (a
 * corner of the outer ring); a merged cell's pile fills the cell.
 */
const pile: CellLayoutFn = (count, width, height, _ids, context) => {
  const {w, h} = context.square
    ? fit(Math.min(width, context.unitWidth), Math.min(height, context.unitHeight), 1, context.maxCard)
    : fit(width, height, 1, context.maxCard);
  return Array.from({length: count}, () => ({x: width / 2, y: height / 2, width: w, height: h, rotate: 0}));
};

/** A stable number in [-1, 1) from a card id and a salt, so a card keeps its spot between updates. */
function wobble(id: number, salt: number): number {
  let n = (id * 374761393 + salt * 668265263) | 0;
  n = Math.imul(n ^ (n >>> 13), 1274126177);
  n ^= n >>> 16;
  return ((n >>> 0) % 2000) / 1000 - 1;
}

/** v0.61: a card that lies anywhere is turned by this much at most (degrees): so it has room in a single square too. */
const TILT = 6;

/**
 * v0.61: a card of this size at its spot: all of it, turned as it is, inside the area. How far it is turned comes from how
 * far off the middle it lies, so it is the same on a board turned for another seat.
 */
function lying(spot: CardSpot, w: number, h: number, width: number, height: number): CardPlace {
  const rotate = ((((spot.x - 0.5) ** 2 + (spot.y - 0.5) ** 2) * 97 % 1) * 2 - 1) * TILT, turn = Math.abs(rotate) * Math.PI / 180;
  const across = w * Math.cos(turn) + h * Math.sin(turn), down = w * Math.sin(turn) + h * Math.cos(turn);
  return {
    x: width / 2 + (spot.x - 0.5) * Math.max(0, width - across),
    y: height / 2 + (spot.y - 0.5) * Math.max(0, height - down),
    width: w, height: h, rotate,
  };
}

/**
 * A messy pile: each card a little off-centre and turned, the same way every time for the same card. Cards keep
 * the size of a card on one square, so a bigger (merged) area gives them more room to land in, not bigger cards.
 * The top card lies in the middle, nearly straight, so nobody has to guess which card is the last one played; it
 * slides to its own spot when the next card lands on it. v0.61: or it lies anywhere (`spots`), and stays there under the next.
 */
const scatter: CellLayoutFn = (count, width, height, ids, context) => {
  const {w, h} = fit(Math.min(width, context.unitWidth), Math.min(height, context.unitHeight), 0.8, context.maxCard);
  const spreadX = (width - w) / 2;
  const spreadY = (height - h) / 2;
  return ids.slice(0, count).map((id, i) => {
    // Face-down cards have no id: use their place in the pile instead.
    const key = id || 1000 + count - i;
    if (context.spots) return lying(context.spots[i] ?? {x: (wobble(key, 1) + 1) / 2, y: (wobble(key, 2) + 1) / 2}, w, h, width, height);
    if (i === 0) return {x: width / 2, y: height / 2, width: w, height: h, rotate: wobble(key, 3) * 5};
    return {
      x: width / 2 + wobble(key, 1) * spreadX * 0.85,
      y: height / 2 + wobble(key, 2) * spreadY * 0.85,
      width: w, height: h,
      rotate: wobble(key, 3) * 28,
    };
  });
};

/**
 * Places laid out across a wide (W x H) area, turned to run top to bottom in a tall area instead: the cards turn a
 * quarter, their tops towards the middle of the table, like a player sitting at the side holds them.
 */
function sideways(places: CardPlace[], W: number, H: number, facing: Facing): CardPlace[] {
  return facing === 'left'
    ? places.map(p => ({x: p.y, y: W - p.x, width: p.width, height: p.height, rotate: p.rotate - 90}))
    : places.map(p => ({x: H - p.y, y: p.x, width: p.width, height: p.height, rotate: p.rotate + 90}));
}

/**
 * Cards side by side along the longer side, oldest first, overlapping more as they get crowded. In a tall area
 * the row runs top to bottom and its cards lie sideways, tops towards the middle, as a fan's do.
 */
const row: CellLayoutFn = (count, width, height, _ids, context) => {
  const across = context.across ?? width >= height;
  const W = across ? width : height;
  const H = across ? height : width;
  let {w, h} = fit(W, H, 0.92, context.maxCard);
  // Never so wide that a card's visible strip is narrower than its corner index (v0.42)
  if (count > 1 && w > W / (1 + STRIP * (count - 1))) {
    w = W / (1 + STRIP * (count - 1));
    h = w / RATIO;
  }
  const step = count > 1 ? Math.min(w * 1.06, (W - w) / (count - 1)) : 0;
  const start = (W - (w + step * (count - 1))) / 2 + w / 2;
  const places = (context.wrap ? twoRows(count, W, H, {w, step}, 1.06, context.maxCard) : null)
    ?? Array.from({length: count}, (_, i) =>
      ({x: start + step * (count - 1 - i), y: H / 2, width: w, height: h, rotate: 0})); // index 0 (the newest) is last
  return across ? places : sideways(places, W, H, context.facing);
};

/**
 * A hand held in an arc, the cards' tops towards the middle of the table. In a tall area the whole hand turns
 * sideways (a player sitting at the side).
 */
const fan: CellLayoutFn = (count, width, height, _ids, context) => {
  const across = context.across ?? width >= height;
  const W = across ? width : height;
  const H = across ? height : width;
  let {w, h} = fit(W, H, 0.82, context.maxCard);
  const spread = Math.min(30, 4 + count * 3); // degrees from the middle to each end
  const turn = spread * Math.PI / 180;
  // The width an end card takes up once tilted, beside the cards' own: the whole fan stays inside its cell. Never
  // less than 1.2 cards (as before, so a roomy cell looks as it did).
  const reach = Math.max(1.2, Math.cos(turn) + Math.sin(turn) / RATIO);
  // v0.42: the card is also as wide as the cell allows so that each card's visible strip is at least STRIP of its
  // width (the corner index shows): a long hand in a short cell gets smaller cards, not a pile of overlap.
  if (count > 1 && w * (reach + STRIP * (count - 1)) > W) {
    w = W / (reach + STRIP * (count - 1));
    h = w / RATIO;
  }
  const step = count > 1 ? Math.min(w * 0.75, (W - w * reach) / (count - 1)) : 0;
  const start = W / 2 - (step * (count - 1)) / 2;
  // The arc and the tilt lessen when the cell is flat, so the fan's ends don't hang far out under it. A fifth of a
  // card may hang out, as a fan always did where its cell was a little flat (the look of a desktop table stays).
  let calm = 1;
  const hangs = (c: number) => {
    const t = turn * c;
    const bottom = H / 2 + h * 0.04 + h * 0.12 * c + (h / 2) * Math.cos(t) + (w / 2) * Math.sin(t);
    return bottom - H;
  };
  while (calm > 0 && hangs(calm) > h * 0.2) calm = Math.max(0, calm - 0.1);
  const places = (context.wrap ? twoRows(count, W, H, {w, step}, 0.75, context.maxCard) : null)
    ?? Array.from({length: count}, (_, i) => {
      const k = count - 1 - i; // 0 = leftmost (the oldest)
      const t = count > 1 ? (k / (count - 1)) * 2 - 1 : 0; // -1 … 1
      const x = start + step * k;
      const y = H / 2 + (t * t) * h * 0.12 * calm + h * 0.04;
      return {x, y, width: w, height: h, rotate: t * spread * calm};
    });
  if (across) {
    // Seen from across the table: the whole hand turned half round.
    return context.facing === 'down'
      ? places.map(p => ({...p, x: W - p.x, y: H - p.y, rotate: p.rotate + 180}))
      : places;
  }
  return sideways(places, W, H, context.facing);
};

/** Neat rows filling the area, oldest first, with the biggest cards that fit. */
const grid: CellLayoutFn = (count, width, height, _ids, context) => {
  if (count === 0) return [];
  let best = {cols: 1, rows: count, w: 0, h: 0};
  for (let cols = 1; cols <= count; cols++) {
    const rows = Math.ceil(count / cols);
    const {w, h} = fit(width / cols, height / rows, 0.9, context.maxCard);
    if (h > best.h) best = {cols, rows, w, h};
  }
  const cellW = width / best.cols;
  const cellH = height / best.rows;
  return Array.from({length: count}, (_, i) => {
    const k = count - 1 - i;
    return {
      x: cellW * (k % best.cols) + cellW / 2,
      y: cellH * Math.floor(k / best.cols) + cellH / 2,
      width: best.w, height: best.h, rotate: 0,
    };
  });
};

/** A column stepping down, every card's top edge showing, the newest at the bottom (solitaire). */
const cascade: CellLayoutFn = (count, width, height, _ids, context) => {
  const {w, h} = fit(width, height / (count > 1 ? 1.6 : 1), 0.92, context.maxCard);
  const step = count > 1 ? Math.min(h * 0.28, (height - h) / (count - 1)) : 0;
  const top = (height - (h + step * (count - 1))) / 2 + h / 2;
  return Array.from({length: count}, (_, i) => ({
    x: width / 2, y: top + step * (count - 1 - i), width: w, height: h, rotate: 0,
  }));
};

export const CELL_LAYOUTS: Record<string, CellLayoutFn> = {pile, scatter, fan, row, grid, cascade};

/** The layout names a game can use, for pickers (first is the default). */
export const LAYOUT_CHOICES: { value: string, display: string, description: string }[] = [
  {value: 'pile', display: 'Pile', description: 'A neat pile: only the top card shows'},
  {value: 'scatter', display: 'Scatter', description: 'A messy pile: the last card in the middle, the ones before a little off and turned'},
  {value: 'fan', display: 'Fan', description: 'A hand held in an arc'},
  {value: 'row', display: 'Row', description: 'A neat line along the longer side, overlapping when crowded'},
  {value: 'grid', display: 'Grid', description: 'Neat rows filling the area'},
  {value: 'cascade', display: 'Cascade', description: 'A column stepping down (solitaire)'},
];

/** v0.61: where the last card of a scatter lies, for pickers (first is the default). */
export const LAST_CARD_CHOICES: { value: string, display: string, description: string }[] = [
  {value: 'middle', display: 'In the middle', description: 'It lies in the middle, the ones before a little off.'},
  {value: 'anywhere', display: 'Anywhere', description: 'It lands somewhere else each time, all of it inside the cell, and everybody sees it at the same spot. Merge squares to give it more room.'},
];

export function placeCards(layout: string | null | undefined, count: number, width: number, height: number,
                           ids: number[], context?: Partial<LayoutContext>): CardPlace[] {
  const full: LayoutContext = {unitWidth: width, unitHeight: height, facing: 'up', ...context};
  return (CELL_LAYOUTS[layout ?? 'pile'] ?? pile)(count, width, height, ids, full);
}

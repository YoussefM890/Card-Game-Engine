/*
 * v0.58: where the lobby puts each seat: round a table, on the side where that player's hand lies on the game's board.
 * Pure: the board in, rows and columns out (tests/seat-places.test.mjs has every Library game). Everybody in the room
 * sees the same places: the board as it was built, not turned for whoever looks.
 */

/** A square of the board, as the server sends it (not turned). */
export interface BoardSquare {
  id: number;
  /** The one player who sees its cards: a hand. */
  ownerId?: number | null;
  unused?: boolean;
  /** Merged cells: how many columns and rows it covers, and the squares it covers. */
  spanColumns?: number;
  spanRows?: number;
  coveredBy?: number | null;
}

export interface SeatOwner {
  id: number;
  /** From where the player looks at the board: 1 bottom, 2 top, 3 left, 4 right. */
  perspective?: number;
}

export type SeatSide = 'top' | 'right' | 'bottom' | 'left';

/** Where a seat stands, in half seats from the left and the top (0, 1, ...). It is two of them wide and two high. */
export interface SeatPlace {
  id: number;
  side: SeatSide;
  column: number;
  row: number;
}

export interface RoundTable {
  /** How many seats fit beside each other. */
  across: number;
  /** How many rows of seats there are, the table's own among them. */
  down: number;
  seats: SeatPlace[];
  /** What the seats leave free in the middle, in half seats. */
  middle: { column: number, row: number, columns: number, rows: number };
}

/** A rectangle of the board, in squares. */
interface Area {
  left: number;
  top: number;
  right: number;
  bottom: number;
}

interface Hand {
  id: number;
  area: Area;
  /** Its middle, as a share of the board (0 to 1). */
  x: number;
  y: number;
  perspective?: number;
}

const CLOCKWISE: SeatSide[] = ['top', 'right', 'bottom', 'left'];
const LOOKS_FROM: Record<number, SeatSide> = {1: 'bottom', 2: 'top', 3: 'left', 4: 'right'};

const squares = (a: Area) => (a.right - a.left) * (a.bottom - a.top);
const around = (areas: Area[]): Area => ({
  left: Math.min(...areas.map(a => a.left)), top: Math.min(...areas.map(a => a.top)),
  right: Math.max(...areas.map(a => a.right)), bottom: Math.max(...areas.map(a => a.bottom)),
});
/** They lie on each other or have a side in common. */
const touch = (a: Area, b: Area) => a.left <= b.right && b.left <= a.right && a.top <= b.bottom && b.top <= a.bottom &&
  !((a.left === b.right || b.left === a.right) && (a.top === b.bottom || b.top === a.bottom));

/** How far an area lies from each edge of the board, in squares. */
const toEdges = (a: Area, columns: number, rows: number): Record<SeatSide, number> =>
  ({top: a.top, right: columns - a.right, bottom: rows - a.bottom, left: a.left});

/**
 * A player's hand: of the cells only they see, those that lie together at the board's edge, the largest of them (a hand made
 * of one cell per card is one hand; the cards to pass in front of it are not). Several alike count together.
 */
function handOf(player: SeatOwner, cells: BoardSquare[], columns: number, rows: number): Hand | null {
  const heaps: { cells: Area[], squares: number }[] = [];
  for (const cell of cells) {
    if (cell.ownerId !== player.id || cell.unused || cell.coveredBy != null) continue;
    const left = cell.id % columns, top = Math.floor(cell.id / columns);
    const area = {left, top, right: left + (cell.spanColumns ?? 1), bottom: top + (cell.spanRows ?? 1)};
    const near = heaps.filter(heap => heap.cells.some(other => touch(area, other)));
    const heap = {cells: [area, ...near.flatMap(h => h.cells)], squares: squares(area) + near.reduce((sum, h) => sum + h.squares, 0)};
    heaps.splice(0, heaps.length, ...heaps.filter(h => !near.includes(h)), heap);
  }
  if (!heaps.length) return null;
  const weight = (heap: typeof heaps[number]) =>
    (Math.min(...Object.values(toEdges(around(heap.cells), columns, rows))) === 0 ? columns * rows : 0) + heap.squares;
  const most = Math.max(...heaps.map(weight));
  const area = around(heaps.filter(heap => weight(heap) === most).flatMap(heap => heap.cells));
  return {
    id: player.id, area, x: (area.left + area.right) / 2 / columns, y: (area.top + area.bottom) / 2 / rows, perspective: player.perspective,
  };
}

/** The side of the table a hand lies at: the edge it is nearest to. In a corner its shape decides, then where its player looks from. */
function sideOf(hand: Hand, columns: number, rows: number): SeatSide {
  const far = toEdges(hand.area, columns, rows);
  const least = Math.min(...Object.values(far));
  let near = CLOCKWISE.filter(side => far[side] === least);
  const wide = (hand.area.right - hand.area.left) - (hand.area.bottom - hand.area.top);
  const along = near.filter(side => (side === 'top' || side === 'bottom') === wide > 0);
  if (wide !== 0 && along.length) near = along;
  const looks = LOOKS_FROM[hand.perspective ?? 0];
  if (near.includes(looks)) return looks;
  // Between two edges opposite each other: the one its middle is nearer to
  const middle: Record<SeatSide, number> = {top: hand.y, right: 1 - hand.x, bottom: 1 - hand.y, left: hand.x};
  return near.reduce((best, side) => middle[side] < middle[best] - 1e-9 ? side : best, near.find(side => side === 'top' || side === 'bottom') ?? near[0]);
}

/** How far round the board's middle a hand lies, clockwise from the top (0 to 1). */
export function roundOf(x: number, y: number): number {
  const angle = Math.atan2(x - 0.5, 0.5 - y) / (2 * Math.PI);
  return angle < -1e-9 ? angle + 1 : Math.max(0, angle);
}

/** Two rounds of the same names, wherever each begins. */
export function sameRound(a: number[], b: number[]): boolean {
  if (a.length !== b.length) return false;
  const from = b.indexOf(a[0]);
  return !a.length || (from >= 0 && a.every((id, i) => id === b[(from + i) % b.length]));
}

/** Who sits next to whom, clockwise from the top left. */
function roundTheTable(sides: Record<SeatSide, Hand[]>): number[] {
  return [...sides.top, ...sides.right, ...[...sides.bottom].reverse(), ...[...sides.left].reverse()].map(hand => hand.id);
}

/**
 * Places along one side with room for `room` seats, each as near to its hand as it can: in half seats, in the hands' order,
 * never on each other. `at`: where the hands' middles are (0 to 1), in order.
 */
export function placesAlong(at: number[], room: number): number[] {
  const last = 2 * room - 2, middle = last / 2, loose = Math.max(0, last - 2 * (at.length - 1));
  // Seats that would cover each other move apart by the same way: their wishes, less the seats before them, become one
  const groups: { sum: number, count: number }[] = [];
  at.forEach((wish, i) => {
    let group = {sum: wish * 2 * room - 1 - 2 * i, count: 1};
    while (groups.length && groups[groups.length - 1].sum / groups[groups.length - 1].count >= group.sum / group.count) {
      const before = groups.pop()!;
      group = {sum: before.sum + group.sum, count: before.count + group.count};
    }
    groups.push(group);
  });
  const starts = groups.flatMap(group => Array<number>(group.count).fill(Math.min(loose, Math.max(0, group.sum / group.count))));
  return starts.map((start, i) => {
    const off = start + 2 * i - middle; // whole steps, the same way on both sides of the middle
    return Math.min(last, Math.max(0, middle + Math.sign(off) * Math.round(Math.abs(off) + 1e-9)));
  });
}

/**
 * The seats round the table. Null: some player has no hand of their own on this board (or there is only one), so their
 * places say nothing and the lobby keeps its plain grid. `least`: how many seats a row has room for at least (more: a
 * wider middle).
 */
export function roundTable(cells: BoardSquare[], columns: number, rows: number, players: SeatOwner[], least = 3): RoundTable | null {
  if (players.length < 2 || columns < 1 || rows < 1) return null;
  const hands = players.map(player => handOf(player, cells, columns, rows));
  if (hands.includes(null)) return null;

  const bySide = (side: (hand: Hand) => SeatSide): Record<SeatSide, Hand[]> => {
    const sides: Record<SeatSide, Hand[]> = {top: [], right: [], bottom: [], left: []};
    for (const hand of hands as Hand[]) sides[side(hand)].push(hand);
    for (const across of [sides.top, sides.bottom]) across.sort((a, b) => a.x - b.x || a.y - b.y);
    for (const down of [sides.left, sides.right]) down.sort((a, b) => a.y - b.y || a.x - b.x);
    return sides;
  };
  let sides = bySide(hand => sideOf(hand, columns, rows));
  // Hands in odd places: the sides they are nearest to could mix up who sits next to whom. Then their direction from the
  // middle decides, which never does.
  const order = (hands as Hand[]).map(hand => ({id: hand.id, round: roundOf(hand.x, hand.y)})).sort((a, b) => a.round - b.round);
  if (!sameRound(order.map(hand => hand.id), roundTheTable(sides))) {
    const turn = new Map(order.map(hand => [hand.id, hand.round]));
    sides = bySide(hand => CLOCKWISE[Math.floor(turn.get(hand.id)! * 4 + 0.5) % 4]);
    // (the top begins before the round does)
    const from = (hand: Hand) => (turn.get(hand.id)! + 0.125) % 1;
    for (const side of [sides.top, sides.right]) side.sort((a, b) => from(a) - from(b));
    for (const side of [sides.bottom, sides.left]) side.sort((a, b) => from(b) - from(a));
  }

  const flanks = (sides.left.length ? 1 : 0) + (sides.right.length ? 1 : 0);
  const across = Math.max(least, sides.top.length, sides.bottom.length, flanks + 1);
  const above = sides.top.length ? 1 : 0, below = sides.bottom.length ? 1 : 0;
  const beside = Math.max(1, sides.left.length, sides.right.length);
  const seats: SeatPlace[] = [];
  const along = (side: 'top' | 'bottom') => placesAlong(sides[side].map(hand => hand.x), across);
  // Two alone, face to face: in the middle of the table, wherever on the board their hands lie
  const alone = hands.length === 2 && sides.top.length === 1 && sides.bottom.length === 1 && along('top')[0] === along('bottom')[0];
  for (const [side, row] of [['top', 0], ['bottom', 2 * (above + beside)]] as const) {
    const at = alone ? [across - 1] : along(side);
    sides[side].forEach((hand, i) => seats.push({id: hand.id, side, column: at[i], row}));
  }
  for (const [side, column] of [['left', 0], ['right', 2 * across - 2]] as const) {
    const at = placesAlong(sides[side].map(hand => hand.y), beside);
    sides[side].forEach((hand, i) => seats.push({id: hand.id, side, column, row: 2 * above + at[i]}));
  }
  return {
    across, down: above + beside + below, seats,
    middle: {column: sides.left.length ? 2 : 0, row: 2 * above, columns: 2 * (across - flanks), rows: 2 * beside},
  };
}

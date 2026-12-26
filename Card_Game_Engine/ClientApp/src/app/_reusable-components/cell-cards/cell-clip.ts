import {CardPlace} from "./cell-layouts";

/*
 * v0.57: cards with nothing behind them lie over other cards of their cell. The table shows through them, never the cards
 * under them: of a card that lies partly under such a card only the part beside it is drawn. Pictures are the exception:
 * over each other, and in a messy pile over anything, they lie as things do, a shell on a shell. Pure geometry, no Angular.
 * A card's own place (0,0 to its width and height, before it is turned) is what a CSS clip-path counts in.
 */

/** One card of a cell, from the top down. */
export interface LyingCard {
  place: CardPlace;
  /** How far it is raised along its own turn, in shares of its height (a card that may be played, a picked one). */
  lift: number;
  /** What it shows when there is no card behind it: words hide nothing by themselves, a picture has its own shape. */
  alone: 'picture' | 'words' | 'nothing' | null;
  /** It is not there (still on its way) or is held over the others: it hides nothing. */
  away: boolean;
}

interface Point {
  x: number;
  y: number;
}

/** A shape without dents, its corners clockwise on the screen. */
type Shape = Point[];

/** So much of a card's outline and glow is drawn around it, in px; the soft rest of its shadow would end in a hard line. */
const AROUND = 8;
/** Parts of one card overlap by this much, so no line shows where they meet. */
const SEAM = 0.4;
/** A card of which less than this share shows is not drawn. */
const TOO_LITTLE = 0.004;

/** What is drawn of each card (a clip-path), null: all of it. The cards from the top down; `heap`: a messy pile. */
export function clipsOf(cards: LyingCard[], heap = false): (string | null)[] {
  return cards.map((card, i) => {
    const over = cards.slice(0, i).filter(other => !other.away && (other.alone === 'words' || (other.alone === 'picture' && !heap && card.alone !== 'picture')));
    if (!over.length || card.away) return null;
    const {width, height} = card.place;
    const holes = over.map(other => cornersOf(other).map(point => inside(card, point))).filter(hole => meet(hole, width, height));
    if (!holes.length) return null;

    const own = without(box(0, 0, width, height), holes);
    if (own.reduce((sum, part) => sum + area(part), 0) < width * height * TOO_LITTLE) return 'inset(50%)';
    // Around the card (its outline, its glow) what lies beside a hidden part of its edge is hidden too
    const long = (hidden: [number, number] | null, end: number): [number, number][] => !hidden ? []
      : [[hidden[0] <= 1 ? -AROUND * 2 : hidden[0], hidden[1] >= end - 1 ? end + AROUND * 2 : hidden[1]]];
    const beside = (from: number, to: number, edge: number) => without(box(-AROUND, from, width + AROUND, to),
      [...holes, ...holes.flatMap(hole => long(across(hole, edge), width)).map(([a, b]) => box(a, -AROUND * 2, b, height + AROUND * 2))]);
    const besides = (from: number, to: number, edge: number) => without(box(from, 0, to, height),
      [...holes, ...holes.flatMap(hole => long(across(hole, edge, true), height)).map(([a, b]) => box(-AROUND * 2, a, width + AROUND * 2, b))]);
    const parts = [...own, ...beside(-AROUND, SEAM, 0.1), ...beside(height - SEAM, height + AROUND, height - 0.1),
      ...besides(-AROUND, SEAM, 0.1), ...besides(width - SEAM, width + AROUND, width - 0.1)];
    const n = (value: number) => Math.round(value * 10) / 10;
    return `path("${parts.map(part => part.map(({x, y}, k) => `${k ? 'L' : 'M'}${n(x)} ${n(y)}`).join('') + 'Z').join('')}")`;
  });
}

const box = (left: number, top: number, right: number, bottom: number): Shape =>
  [{x: left, y: top}, {x: right, y: top}, {x: right, y: bottom}, {x: left, y: bottom}];

const turned = ({x, y}: Point, degrees: number): Point => {
  const a = degrees * Math.PI / 180, cos = Math.cos(a), sin = Math.sin(a);
  return {x: x * cos - y * sin, y: x * sin + y * cos};
};

/** The middle of a card where it is drawn: raised along its own turn. */
function middle({place, lift}: LyingCard): Point {
  const up = turned({x: 0, y: -lift * place.height}, place.rotate);
  return {x: place.x + up.x, y: place.y + up.y};
}

/** A card's corners in the cell. */
function cornersOf(card: LyingCard): Shape {
  const {width, height, rotate} = card.place, at = middle(card);
  return box(-width / 2, -height / 2, width / 2, height / 2).map(corner => {
    const {x, y} = turned(corner, rotate);
    return {x: x + at.x, y: y + at.y};
  });
}

/** A point of the cell, seen from a card's own upper left corner. */
function inside(card: LyingCard, point: Point): Point {
  const at = middle(card), {x, y} = turned({x: point.x - at.x, y: point.y - at.y}, -card.place.rotate);
  return {x: x + card.place.width / 2, y: y + card.place.height / 2};
}

/** Whether a shape reaches into the card (0,0 to width and height) at all. */
const meet = (shape: Shape, width: number, height: number) => area(cut(cut(cut(cut(shape,
  {x: 0, y: 0}, {x: width, y: 0}), {x: width, y: 0}, {x: width, y: height}), {x: width, y: height}, {x: 0, y: height}), {x: 0, y: height}, {x: 0, y: 0})) > 1;

/** Which side of the line from a to b a point is on: above 0 is inside a clockwise shape. */
const side = (a: Point, b: Point, p: Point) => ((b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x)) / (Math.hypot(b.x - a.x, b.y - a.y) || 1);

/** The part of a shape inside the line from a to b, or `out`side it; `more`: this much over the line too. */
function cut(shape: Shape, a: Point, b: Point, out = false, more = 0): Shape {
  const at = (p: Point) => (out ? -side(a, b, p) : side(a, b, p)) + more;
  const result: Shape = [];
  shape.forEach((p, i) => {
    const q = shape[(i + 1) % shape.length], [from, to] = [at(p), at(q)];
    if (from >= 0) result.push(p);
    if ((from > 0 && to < 0) || (from < 0 && to > 0)) {
      const t = from / (from - to);
      result.push({x: p.x + (q.x - p.x) * t, y: p.y + (q.y - p.y) * t});
    }
  });
  return result.length > 2 ? result : [];
}

/** A shape without what lies in the holes, in parts that each have no dents. */
function without(shape: Shape, holes: Shape[]): Shape[] {
  let parts = [shape];
  for (const hole of holes) {
    parts = parts.flatMap(part => {
      const left: Shape[] = [];
      let rest = part;
      hole.forEach((a, i) => {
        if (!rest.length) return;
        const b = hole[(i + 1) % hole.length], outside = cut(rest, a, b, true);
        if (area(outside) > 0.05) left.push(outside);
        rest = cut(rest, a, b, false, SEAM);
      });
      // Nothing of the hole is in this part: it stays whole
      return area(rest) > 0.05 ? left : [part];
    });
  }
  return parts;
}

function area(shape: Shape): number {
  return Math.abs(shape.reduce((sum, p, i) => {
    const q = shape[(i + 1) % shape.length];
    return sum + p.x * q.y - q.x * p.y;
  }, 0)) / 2;
}

/** Which part of the line y = `at` (or x = `at`, with `down`) lies in a shape; null: none of it. */
function across(shape: Shape, at: number, down = false): [number, number] | null {
  const along = (p: Point) => down ? p.y : p.x, off = (p: Point) => (down ? p.x : p.y) - at;
  const hits = shape.flatMap((p, i) => {
    const q = shape[(i + 1) % shape.length], [from, to] = [off(p), off(q)];
    return from === 0 ? [along(p)] : from * to < 0 ? [along(p) + (along(q) - along(p)) * from / (from - to)] : [];
  });
  return hits.length > 1 ? [Math.min(...hits), Math.max(...hits)] : null;
}

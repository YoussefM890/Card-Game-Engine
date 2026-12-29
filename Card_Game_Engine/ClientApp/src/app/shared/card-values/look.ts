import {holdsNumber} from "./figures";
import {DARK, Drawn, PALE, Shape, blend, clamp, figure, group, path, short, words, written} from "./shapes";
import {ColorMode, Higher, Place, Seat, ShowSettings} from "./model";

/** Our cards are 3:4: everything is drawn on a card of this size. */
export const WIDTH = 100;
export const HEIGHT = 400 / 3;

/** A value the way a look draws it. */
export interface LookAt {
  /** Counted from what empty stands for. */
  n: number;
  full: number;
  /** How full it is (may pass 1), the same between 0 and 1, and the pale part a loss leaves behind. */
  part: number;
  level: number;
  trail: number;
  /** What is written; a yes shows the icon instead. While its digits roll past: the number they are at. */
  text: string;
  yes: boolean;
  roll: number | null;
  /** The number itself, and what empty, full and normal are for it. */
  now: number;
  emptyAt: number;
  fullAt: number;
  normal: number | null;
  /** The color of the level, all three, and the number's own when it is above or below normal. */
  color: string;
  colors: [string, string, string];
  tint: string;
  /** The color of any other level. */
  shade(level: number): string;
  higher: Higher;
  shape: string;
  icon: string;
  number: boolean;
  strength: number;
  /** What a level is called, from above full to empty. */
  words: string[];
  /** How many times as big as the rest its number is, and where that sits. */
  big: number;
  seat: Seat;
  /** Where on the card it stands: -1 left or top, 1 right or bottom, 0 between. */
  sideX: number;
  sideY: number;
  /** The card is small: what it writes must be bigger. */
  small: boolean;
  /** A name of its own on the page. */
  id: string;
}

/** number: writing it is a choice; numberSize: it has a size of its own; numberAt: it can sit beside the shape too. */
export type LookPart = 'shape' | 'icon' | 'number' | 'numberSize' | 'numberAt' | 'strength' | 'words';
export type LookGroup = 'Numbers and badges' | 'Bars and gauges' | 'Counted pieces' | 'The card itself' | 'States';

/** A part of the card: its middle and its size. */
export interface Area {
  x: number;
  y: number;
  w: number;
  h: number;
}

/** The middle of the picture: where the changes of a look of the whole card are seen. */
export const WHOLE: Area = {x: WIDTH / 2, y: HEIGHT * 0.42, w: WIDTH * 0.8, h: HEIGHT * 0.6};

/** Laid over the picture in a way that changes its colors. */
export interface Wash {
  blend: 'saturation' | 'multiply';
  shapes: Drawn[];
}

export interface CardLook {
  group: LookGroup;
  name: string;
  text: string;
  /** Its size at 1, on a card 100 wide; a look of the whole card has none. */
  w: number | ((v: LookAt) => number);
  h: number | ((v: LookAt) => number);
  /** Drawn over the whole card: it has no size, and no place but the ones named here (a corner, a side). */
  whole?: boolean;
  places?: readonly Place[];
  /** The part of the card a look of the whole card shows its amount in; left out: the card itself is the value. */
  middle?(v: LookAt): Area;
  margin?: number;
  /** The settings that mean something for it, and what its strength is called. */
  parts: LookPart[];
  strengthName?: string;
  /** It has the colors of what it is (ice, fire): picking some would do nothing. */
  colorless?: boolean;
  /** It writes the amount: in digits that can roll past, or set one by one. */
  writes?: 'rolling' | 'fixed';
  /** Only numbers can be written this way, no words. */
  digits?: boolean;
  /** Any amount at all on the way is part of the fun (dice). */
  luck?: boolean;
  /** More of the value is more to see of it, also where nothing says what full is. */
  grows?: boolean;
  /** Too thin for a number on a small card. */
  thin?: boolean;
  /** It needs to know what full is (a bar, a heart that fills). */
  needsFull?: boolean;
  /** Something in it can lag behind a loss: the pale trail. */
  trails?: boolean;
  /** The most it can count; above it, it stays full and adds a "+". */
  limit?: number;
  /** v0.59: it is no amount but what the card is just now (frozen): there or not (card-states.ts). */
  state?: boolean;
  /** The part of a state that moves quietly for as long as it lasts, and how. */
  moving?(): Drawn[];
  moves?: 'breathes' | 'rises' | 'licks' | 'floats';
  /** The state is how the card lies. */
  sideways?: boolean;
  /** What it comes with. */
  own: Partial<ShowSettings>;
  draw(v: LookAt): Drawn[];
  /** How much of the card's edge it takes, all around: the picture gets that much smaller, so nothing of it is hidden. */
  frame?(v: LookAt): number;
  /** What it does to the colors of the picture. */
  wash?(v: LookAt): Wash;
}

/** The number (or the word, or the icon of a yes) in the middle of x and y. */
export const amount = (v: LookAt, x: number, y: number, size: number, room: number, fill = v.tint, line = DARK): Shape => {
  if (v.yes) return figure(v.icon, x, y, size / 24, fill, {stroke: DARK, 'stroke-width': 2, 'paint-order': 'stroke'});
  if (v.roll === null) return words(v.text, x, y, size, room, fill, line);
  // Two numbers above each other, on their way past
  const low = Math.floor(v.roll), past = v.roll - low;
  return group([
    words(written(low), x, y - past * size * 0.9, size, room, fill, line, 1 - past),
    words(written(low + 1), x, y + (1 - past) * size * 0.9, size, room, fill, line, past),
  ]);
};

/** How wide a text of this size is. */
export const long = (text: string, size: number) => text.length * 0.6 * size;

/** How big a text is written: smaller when it is longer than `room`, but never below `least` until it reaches `most`. */
export const fit = (text: string, size: number, room: number, least: number, most: number) =>
  Math.min(Math.max(least, Math.min(size, room / long(text, 1))), most / long(text, 1));

/** A shape and its number: where the middle of each is, how the number is written, and the room both take together. */
interface Seated {
  w: number;
  h: number;
  shape: [number, number];
  number: [number, number];
  size: number;
  room: number;
}

/** The number on its shape, in its corner or beside it, all of it around the middle (`side`: how big the shape is). */
export function seated(v: LookAt, side: number, size: number, room: number): Seated {
  const there = v.number || v.yes, big = size * v.big;
  if (!there || v.seat === 'on') {
    const wide = !there ? 0 : v.yes ? big : 4 + Math.min(long(v.text, big), room);
    return {w: Math.max(side, wide), h: Math.max(side, there ? big : 0), shape: [0, 0], number: [0, 0.5], size: big, room};
  }
  const most = v.seat === 'beside' ? 90 - side : 70, wide = v.yes ? big : Math.min(long(v.text, big), most);
  // In the corner it covers the edge of the shape, not its middle
  const [x, y] = v.seat === 'beside' ? [side / 2 + 1 + wide / 2, 0] : [side * 0.34 + wide * 0.22, side * 0.34];
  const [left, right] = [Math.min(-side / 2, x - wide / 2), Math.max(side / 2, x + wide / 2)];
  const [top, bottom] = [Math.min(-side / 2, y - big / 2), Math.max(side / 2, y + big / 2)];
  const [cx, cy] = [(left + right) / 2, (top + bottom) / 2];
  return {w: right - left, h: bottom - top, shape: [-cx, -cy], number: [x - cx, y - cy], size: big, room: most};
}

/** A shape gets a pale edge; an icon with thin parts would drown in one, so it gets a dark line around it. */
export const edge = (id: string, width: number) => holdsNumber(id) ? {stroke: PALE, 'stroke-width': width} : {stroke: DARK, 'stroke-width': 2.6, 'paint-order': 'stroke'};

export const wave = (w: number, y: number, h: number, at: number, a = 2.5) => 'M' + Array.from({length: 13}, (_, i) =>
  `${short(-w / 2 + w * i / 12)} ${short(y + Math.sin(i * 1.05 + at) * a)}`).join('L') + `L${w / 2} ${h}L${-w / 2} ${h}Z`;

/** The card's outline, this far inside its edge, starting at the top. */
export const outline = (inside: number, r: number) => {
  const w = short(WIDTH - inside), h = short(HEIGHT - inside), i = inside;
  return `M${WIDTH / 2} ${i}H${w - r}Q${w} ${i} ${w} ${i + r}V${h - r}Q${w} ${h} ${w - r} ${h}H${i + r}Q${i} ${h} ${i} ${h - r}V${i + r}Q${i} ${i} ${i + r} ${i}Z`;
};

/** Pieces to count: how many are drawn, how much of each is there, and the "+" of a value past the limit. */
export function pieces(v: LookAt, limit: number) {
  const full = Math.min(Math.max(1, Math.round(v.full)), limit);
  const count = Math.min(limit, Math.max(full, Math.ceil(v.n)));
  return {full, count, left: (i: number) => clamp(v.n - i), more: v.n > limit};
}

export const NUMBERS: Partial<ShowSettings> = {travel: 'count', down: ['float', 'shake'], up: ['float', 'pop'], mark: true};
export const GAUGES: Partial<ShowSettings> = {travel: 'trail', down: ['float', 'shake'], up: ['float', 'glow']};
/** For pieces to count: point after point. */
export const COUNTED: Partial<ShowSettings> = {travel: 'steps', down: ['float'], up: ['float'], colorMode: 'one'};

/** A point on the way around the card, this far inside its edge: `part` runs from 0 (top left) to 1, clockwise. */
export function along(part: number, inside: number): [number, number] {
  const w = WIDTH - 2 * inside, h = HEIGHT - 2 * inside;
  let way = (part - Math.floor(part)) * 2 * (w + h);
  if (way < w) return [inside + way, inside];
  if ((way -= w) < h) return [inside + w, inside + way];
  if ((way -= h) < w) return [inside + w - way, inside + h];
  return [inside, inside + h - (way - w)];
}

/** The color of a level, from full to empty. */
export function shade(colors: [string, string, string], mode: ColorMode, level: number): string {
  const [full, half, empty] = colors;
  if (mode === 'one') return full;
  if (mode === 'steps') return level > 0.6 ? full : level > 0.3 ? half : empty;
  return level > 0.5 ? blend(half, full, (level - 0.5) * 2) : blend(empty, half, level * 2);
}

export const RAISED = '#9af5b4';
export const LOWERED = '#ffa3ad';

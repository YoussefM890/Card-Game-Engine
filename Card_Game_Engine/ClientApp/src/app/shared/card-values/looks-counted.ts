import {COUNTED, CardLook, LookAt, amount, pieces} from "./look";
import {PALETTES} from "./model";
import {DARK, Drawn, PALE, blend, box, circle, clamp, figure, group, mix, path, short, words} from "./shapes";

/** Most looks count to this: more pieces than that can't be told apart on a card. */
const MOST = 20;

/** How the pieces that stand in rows stand: how many of them, how many in a row, how many rows. */
const inRows = (count: number, most: number) => ({count, across: Math.min(count, most), rows: Math.ceil(count / most)});

const icons = (v: LookAt) => inRows(pieces(v, 10).count, 5);
/** Scratches in groups of five, and dice of six points each. */
const tally = (v: LookAt) => inRows(Math.ceil(pieces(v, 30).count / 5), 3);
const dice = (v: LookAt) => inRows(Math.ceil(pieces(v, 36).count / 6), 3);
const dotGap = (v: LookAt) => Math.min(10, 110 / pieces(v, MOST).count);

/** The points on a die, in a square of three by three. */
const PIPS = [[], [4], [0, 8], [0, 4, 8], [0, 2, 6, 8], [0, 2, 4, 6, 8], [0, 2, 3, 5, 6, 8]];

const list = (count: number, one: (i: number) => Drawn): Drawn[] => Array.from({length: count}, (_, i) => one(i));

export const COUNTED_LOOKS: Record<string, CardLook> = {
  icons: {
    group: 'Counted pieces', name: 'Row of icons', text: 'Hearts, swords, drops: one for each point, in rows of five.',
    w: v => 13.5 * icons(v).across, h: v => 13 * icons(v).rows, parts: ['icon'], needsFull: true, limit: 10, own: {...COUNTED, at: 'top', colors: PALETTES['Blood']},
    draw: v => {
      const {count, full, left, more} = pieces(v, 10), {across, rows} = icons(v);
      return [...list(count, i => {
        const x = (i % 5 - (across - 1) / 2) * 13.5, y = (Math.floor(i / 5) - (rows - 1) / 2) * 13;
        return group([
          figure(v.icon, x, y, 0.5, '#1d0d17b0', {stroke: PALE, 'stroke-width': 2}), left(i) ? figure(v.icon, x, y, 0.5 * left(i), i >= full ? PALE : v.color) : null,
        ]);
      }), more ? words('+', 27, (rows - 1) * 6.5, 14, 14) : null];
    },
  },
  dots: {
    group: 'Counted pieces', name: 'Dot column', text: 'Tiny and quiet. Still seen on the smallest cards.',
    w: 12, h: v => pieces(v, MOST).count * dotGap(v), parts: [], needsFull: true, limit: MOST, own: {...COUNTED, at: 'left', colors: PALETTES['Blood']},
    draw: v => {
      const {count, full, left, more} = pieces(v, MOST), gap = dotGap(v);
      return [...list(count, i => {
        const y = (count / 2 - i - 0.5) * gap;
        return group([circle(gap * 0.44, {fill: DARK}, 0, y), circle(gap * 0.34 * left(i), {fill: i >= full ? PALE : v.color}, 0, y)]);
      }), more ? words('+', 0, -count / 2 * gap + 2, 14, 14) : null];
    },
  },
  coins: {
    group: 'Counted pieces', name: 'Stack of coins', text: 'The pile is the value. For gold, chips and points.',
    w: 32, h: 72, parts: ['numberSize'], needsFull: true, limit: MOST, writes: 'rolling',
    own: {...COUNTED, up: ['float', 'gather'], at: 'bottom left', colors: PALETTES['Royal']},
    draw: v => {
      const {count, left} = pieces(v, MOST), there = Math.ceil(Math.min(v.n, count)), high = Math.min(6, 42 / count);
      return [...list(there, i => {
        const y = 30 - i * high;
        return group([
          path(`M-14 ${short(y - high)}V${short(y)}A14 5 0 0 0 14 ${short(y)}V${short(y - high)}Z`, {fill: blend(v.color, '#000000', 0.35)}),
          {tag: 'ellipse', a: {cy: short(y - high), rx: 14, ry: 5, fill: v.color, stroke: DARK, 'stroke-width': 0.8}},
        ], {opacity: left(i) < 1 ? short(left(i)) : null});
      }), amount(v, 0, 22 - there * high, 14 * v.big, 32 * Math.max(1, v.big))];
    },
  },
  tally: {
    group: 'Counted pieces', name: 'Tally marks', text: 'Scratched in fives, like on the wall of a prison.',
    w: v => 30 * tally(v).across, h: v => 25 * tally(v).rows, parts: [], needsFull: true, limit: 30, own: {...COUNTED, at: 'top', colors: PALETTES['Mono']},
    draw: v => {
      const {left, more} = pieces(v, 30), {across, rows} = tally(v);
      return [...list(Math.min(30, Math.ceil(v.n)), i => {
        const five = Math.floor(i / 5), x = (five % 3 - (across - 1) / 2) * 30, y = (Math.floor(five / 3) - (rows - 1) / 2) * 25, nth = i % 5;
        const d = nth < 4 ? `M${short(x - 10 + nth * 6)} ${short(y - 9)}l${nth % 2 ? 1 : -1} ${short(18 * left(i))}`
          : `M${short(x - 14)} ${short(y + 6)}l${short(26 * left(i))} ${short(-12 * left(i))}`;
        const line = (color: string, width: number) => path(d, {stroke: color, 'stroke-width': width, 'stroke-linecap': 'round'});
        return group([line(DARK, 5), line(v.color, 2.6)]);
      }), more ? words('+', 45, 12.5 * (rows - 1), 14, 14) : null];
    },
  },
  dice: {
    group: 'Counted pieces', name: 'Dice', text: 'The faces of dice; every six points take one more.',
    w: v => 27 * dice(v).across, h: v => 27 * dice(v).rows, parts: [], needsFull: true, limit: 36, luck: true,
    own: {travel: 'scramble', down: ['float'], up: ['float'], at: 'bottom', colors: ['#b3162f', '#b3162f', '#b3162f'], colorMode: 'one'},
    draw: v => {
      const {more} = pieces(v, 36), {count, across, rows} = dice(v);
      return [...list(count, i => {
        const x = (i % 3 - (across - 1) / 2) * 27, y = (Math.floor(i / 3) - (rows - 1) / 2) * 27, points = clamp(Math.round(v.n) - i * 6, 0, 6);
        return group([
          box(x - 12, y - 12, 24, 24, 5, points ? PALE : '#fffdf960', {stroke: DARK, 'stroke-width': 1.6}),
          ...PIPS[points].map(at => circle(2.6, {fill: v.color, stroke: DARK, 'stroke-width': 0.5}, x + (at % 3 - 1) * 6.5, y + (Math.floor(at / 3) - 1) * 6.5)),
        ]);
      }), more ? words('+', 40, 13.5 * (rows - 1), 16, 16) : null];
    },
  },
  petals: {
    group: 'Counted pieces', name: 'Petals', text: 'A flower that loses a petal for each point.',
    w: 44, h: 44, parts: ['numberSize'], needsFull: true, limit: MOST, writes: 'rolling',
    own: {...COUNTED, down: ['float', 'pieces'], up: ['float', 'spin'], at: 'bottom right', colors: ['#ff8fb8', '#e0609a', '#9b3b6b']},
    draw: v => {
      const {count, left} = pieces(v, MOST);
      return [...list(count, i => left(i) ? group([{
        tag: 'ellipse', a: {cy: short(-13 * left(i)), rx: short(Math.min(6, 30 / count) * left(i)), ry: short(8 * left(i)), fill: v.color, stroke: DARK, 'stroke-width': 0.9},
      }], {transform: `rotate(${short(360 * i / count)})`}) : null), circle(9, {fill: '#ffd23f', stroke: DARK}), amount(v, 0, 0, 12 * v.big, 17 * Math.max(1, v.big))];
    },
  },
  orbit: {
    group: 'Counted pieces', name: 'Orbiting points', text: 'Small dots around the number go out one by one.',
    w: 43, h: 43, parts: ['numberSize'], needsFull: true, limit: MOST, writes: 'rolling', own: {...COUNTED, at: 'top right', colors: PALETTES['Sea']},
    draw: v => {
      const {count, left} = pieces(v, MOST), r = Math.min(3, 48 / count);
      return [circle(12, {fill: v.color, stroke: PALE, 'stroke-width': 1.5}), ...list(count, i => {
        const turn = i / count * 2 * Math.PI - Math.PI / 2, x = Math.cos(turn) * 18, y = Math.sin(turn) * 18;
        return group([circle(r, {fill: DARK}, x, y), circle(r * 0.78 * left(i), {fill: PALE}, x, y)]);
      }), amount(v, 0, 0, 16 * v.big, 21 * Math.max(1, v.big))];
    },
  },
  beads: {
    group: 'Counted pieces', name: 'Abacus', text: 'Beads that are spent slide to the other end of the wire.',
    w: v => pieces(v, MOST).more ? 97 : 86, h: 16, parts: [], needsFull: true, limit: MOST, own: {...COUNTED, at: 'bottom', colors: PALETTES['Blood']},
    draw: v => {
      const {count, left, more} = pieces(v, MOST), s = Math.min(8, 54 / count), away = more ? -5.5 : 0;
      return [group([
        path('M-42 0H42', {stroke: DARK, 'stroke-width': 3}), path('M-42 0H42', {stroke: PALE, 'stroke-width': 1.4}), box(-43, -7, 3, 14, 1, PALE), box(40, -7, 3, 14, 1, PALE),
        ...list(count, i => ({
          tag: 'ellipse', a: {
            cx: short(mix(38 - (count - i) * s + s / 2, -38 + i * s + s / 2, left(i))), rx: short(s * 0.46), ry: 6, fill: blend('#8d7f86', v.color, left(i)), stroke: DARK, 'stroke-width': 0.9,
          },
        })),
      ], away ? {transform: `translate(${away} 0)`} : {}), more ? words('+', 43, 0, 14, 14) : null];
    },
  },
};

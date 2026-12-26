import {CardLook, HEIGHT, WIDTH, along, outline} from "./look";
import {DARK, Drawn, PALE, box, chance, circle, figure, group, path, short, words} from "./shapes";

/*
 * v0.59: what a card is just now: frozen, poisoned, on fire, asleep, under a shield, lying sideways. The picture stays
 * readable, and the corners with their values too. Each is drawn once; the part that moves for as long as it lasts is a
 * drawing of its own that the browser only shifts or fades (card-states.ts), so a table full of them costs next to nothing.
 */
const STATE = {group: 'States', w: 0, h: 0, whole: true, state: true, parts: [], colorless: true, own: {down: [], up: []}} satisfies Partial<CardLook>;
const list = (count: number, one: (i: number) => Drawn): Drawn[] => Array.from({length: count}, (_, i) => one(i));
const card = (fill: string, opacity: number) => box(0, 0, WIDTH, HEIGHT, 0, fill, {opacity});
/** Something that comes in from the edge of the card, this deep, ragged. */
const rim = (deep: number, seed: number, rough = 1) => 'M-4-4H104V138H-4ZM' + Array.from({length: 48}, (_, i) => {
  const [x, y] = along(i / 48, 0), part = deep * (1 + (chance(i + seed) - .5) * rough);
  return `${short(x + (WIDTH / 2 - x) * part / 50)} ${short(y + (HEIGHT / 2 - y) * part / 66)}`;
}).join('L') + 'Z';

/** What a card can be, by its name in the game file. */
export const STATE_LOOKS: Record<string, CardLook> = {
  iced: {
    ...STATE, name: 'Frozen', text: 'Ice around the card, snowflakes on it.', moves: 'breathes',
    draw: () => [
      card('#a9defa', .3), path(rim(8, 17, 1.5), {fill: '#6fc3ea', opacity: .6, 'fill-rule': 'evenodd'}), path(rim(3.6, 5), {fill: '#f2fbff', opacity: .95, 'fill-rule': 'evenodd'}),
      // Icicles from the top edge
      ...list(6, i => { const x = 26 + i * 14 + chance(i) * 5, long = 12 + chance(i + 3) * 17; return path(`M${short(x - 5)} 4L${short(x + 5)} 4L${short(x + 1)} ${short(4 + long)}Z`, {fill: '#f2fbff', stroke: '#4aa9d8', 'stroke-width': 1.4}); }),
      group([path('M22 118L62 40H74L34 118Z', {fill: PALE, opacity: .34}), path('M40 118L80 40H85L45 118Z', {fill: PALE, opacity: .26})]),
    ],
    moving: () => [figure('snow', 24, 100, .62, PALE, {stroke: '#2b7fb0', 'stroke-width': 2, 'paint-order': 'stroke'}), figure('snow', 76, 78, .44, PALE, {stroke: '#2b7fb0', 'stroke-width': 2, 'paint-order': 'stroke'})],
  },
  poisoned: {
    ...STATE, name: 'Poisoned', text: 'Green slime runs down, bubbles rise.', moves: 'rises',
    draw: () => [
      card('#58c13a', .24),
      path(`M20 -2H102V12${list(5, () => null).map((_, i) => { const x = 100 - i * 16, long = 15 + chance(i + 1) * 24; return `Q${x} ${short(long)} ${x - 5} ${short(long)}T${x - 10} 10Q${x - 13} 7 ${x - 16} 11`; }).join('')}Q19 4 20 -2Z`, {fill: '#59b52f', stroke: '#24591a', 'stroke-width': 2}),
      path('M32 4H72', {stroke: '#c9f59a', 'stroke-width': 3, 'stroke-linecap': 'round', opacity: .8}),
      figure('skull', 50, 112, .62, '#e9ffd2', {stroke: '#24591a', 'stroke-width': 3, 'paint-order': 'stroke'}),
    ],
    moving: () => list(5, i => group([circle(3 + chance(i) * 3.5, {fill: '#9be35d', stroke: '#24591a', 'stroke-width': 1.5}), circle(1.2, {fill: PALE}, -1.4, -1.6)], {transform: `translate(${14 + i * 18} ${short(118 - chance(i + 4) * 20)})`})),
  },
  burning: {
    ...STATE, name: 'On fire', text: 'Flames lick up from the lower edge.', moves: 'licks',
    draw: () => [
      path(rim(10, 9), {fill: '#ff6a1f', opacity: .4, 'fill-rule': 'evenodd'}),
      ...list(6, i => figure('flame', 12 + i * 15.5, 127, .95 + chance(i + 5) * .3, i % 2 ? '#ffd23f' : '#ffb02e')),
    ],
    moving: () => list(7, i => figure('flame', 4 + i * 15.5, 120 - (i % 2) * 5, 1.5 + chance(i) * .5, i % 2 ? '#ff5a1f' : '#ff8a1f', {stroke: '#a32a08', 'stroke-width': 1})),
  },
  asleep: {
    ...STATE, name: 'Asleep', text: 'The card is dark, and z z z rises from it.', moves: 'floats',
    draw: () => [
      card('#1d1f52', .5), figure('moon', 24, 24, .75, '#ffe9a8', {stroke: DARK, 'stroke-width': 2, 'paint-order': 'stroke'}),
    ],
    moving: () => [words('z', 52, 66, 17, 30), words('z', 65, 48, 23, 30), words('Z', 80, 26, 30, 40)],
  },
  shielded: {
    ...STATE, name: 'Shield', text: 'A bright shell lies around the card.', moves: 'breathes',
    draw: () => [
      ...list(4, i => path(outline(0, 8), {fill: 'none', stroke: '#2f9bff', 'stroke-width': (i + 1) * 5, opacity: .24})),
      path(outline(3, 8), {fill: 'none', stroke: '#d9f1ff', 'stroke-width': 3}),
      figure('shield', 50, 112, .95, '#3d9df0', {stroke: PALE, 'stroke-width': 3, 'paint-order': 'stroke'}),
    ],
    moving: () => [path(outline(3, 8), {fill: 'none', stroke: PALE, 'stroke-width': 5})],
  },
  sideways: {
    ...STATE, name: 'Lies sideways', text: 'The card is turned on its side: used, resting, defending.', sideways: true,
    draw: () => [],
  },
};

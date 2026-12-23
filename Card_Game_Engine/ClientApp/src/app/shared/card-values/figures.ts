/** A drawing of our own, one path in a box of about 28 around the middle: for badges, filled shapes and icons. */
export interface Figure {
  name: string;
  group: FigureGroup;
  /** Other words it is found by. */
  words: string;
  d: string;
}

export const FIGURE_GROUPS = ['Shapes', 'Attack', 'Defence and life', 'Costs and goods', 'Nature and magic', 'Signs'] as const;
export type FigureGroup = typeof FIGURE_GROUPS[number];

const star = (points: number, outer: number, inner: number) => 'M' + Array.from({length: points * 2}, (_, i) => {
  const r = i % 2 ? inner : outer, t = i * Math.PI / points - Math.PI / 2;
  return `${+(Math.cos(t) * r).toFixed(2)} ${+(Math.sin(t) * r).toFixed(2)}`;
}).join('L') + 'Z';

/** Each figure is an entry of its own: one more is one more entry, found in its group and by its words. */
export const FIGURES: Record<string, Figure> = {
  // ---- Shapes
  circle: {
    name: 'Circle', group: 'Shapes', words: 'round disc ball',
    d: 'M0-11A11 11 0 1 1 0 11A11 11 0 1 1 0-11Z',
  },
  heart: {
    name: 'Heart', group: 'Shapes', words: 'health life love',
    d: 'M0 11C-16 0-12-10-6-10C-2-10 0-8 0-5C0-8 2-10 6-10C12-10 16 0 0 11Z',
  },
  shield: {
    name: 'Shield', group: 'Shapes', words: 'defence defense armor armour protect block',
    d: 'M0-12L10-8V0C10 6 5 10 0 12C-5 10-10 6-10 0V-8Z',
  },
  drop: {
    name: 'Drop', group: 'Shapes', words: 'blood water mana',
    d: 'M0-13C5-5 10-1 10 4A10 8 0 0 1-10 4C-10-1-5-5 0-13Z',
  },
  hexagon: {
    name: 'Hexagon', group: 'Shapes', words: 'six',
    d: 'M-12 0L-6-11H6L12 0L6 11H-6Z',
  },
  diamond: {
    name: 'Diamond', group: 'Shapes', words: 'rhombus',
    d: 'M0-13L12 0L0 13L-12 0Z',
  },
  square: {
    name: 'Square', group: 'Shapes', words: 'box tile',
    d: 'M-8-11H8A3 3 0 0 1 11-8V8A3 3 0 0 1 8 11H-8A3 3 0 0 1-11 8V-8A3 3 0 0 1-8-11Z',
  },
  star: {
    name: 'Star', group: 'Shapes', words: 'points score favourite',
    d: star(5, 13, 7),
  },
  burst: {
    name: 'Burst', group: 'Shapes', words: 'boom sticker',
    d: star(10, 13, 9.5),
  },
  gem: {
    name: 'Gem', group: 'Shapes', words: 'cost jewel crystal price',
    d: 'M-7-10H7L12-3L0 12L-12-3Z',
  },
  banner: {
    name: 'Banner', group: 'Shapes', words: 'flag ribbon',
    d: 'M-10-12H10V12L0 7L-10 12Z',
  },
  flame: {
    name: 'Flame', group: 'Shapes', words: 'fire burn heat rage',
    d: 'M1-13C2-6 10-4 10 3A10 9 0 0 1-10 3C-10-1-7-3-6-7C-4-5-3-4-2-2C1-4 2-8 1-13Z',
  },
  // ---- Attack
  sword: {
    name: 'Sword', group: 'Attack', words: 'attack damage strength blade',
    d: 'M-3.8 .6L4.9-8.1L9-9L8.1-4.9L-.6 3.8ZM-1.5 .8L-.8 1.5L6.2-5.5L5.5-6.2ZM-6.5-3.2L-6.2-.8L.8 6.2L3.2 6.5L1.2 8.5L-1.2 8.1L-8.1 1.2L-8.5-1.2ZM-6 4L-4 6L-6.2 8.2L-8.2 6.2ZM-9.6 7.1A1.8 1.8 0 1 0-7.1 9.6A1.8 1.8 0 1 0-9.6 7.1Z',
  },
  swords: {
    name: 'Crossed swords', group: 'Attack', words: 'attack fight battle war strength',
    d: 'M3.2 4.5L-8.7-7.4L-9.4-10.8L-6-10.1L5.9 1.8ZM3.3 2.5L3.9 1.9L-6.5-8.5L-7.1-7.9ZM.9 5.8L2.7 5.8L7.2 1.3L7.2-.5L8.7 1L8.7 2.7L4.1 7.3L2.4 7.3ZM5.8 6.1L7.5 4.4L9.1 6L7.4 7.7ZM8.1 8.8A1.5 1.5 0 1 0 10.2 6.7A1.5 1.5 0 1 0 8.1 8.8ZM-5.9 1.8L-3.3-.8L-.6 1.9L-3.2 4.5ZM.6-4.7L6-10.1L9.4-10.8L8.7-7.4L3.3-2ZM2.5-4.5L3.1-3.9L7.1-7.9L6.5-8.5ZM-7.2-.5L-7.2 1.3L-2.7 5.8L-.9 5.8L-2.4 7.3L-4.1 7.3L-8.7 2.7L-8.7 1ZM-7.5 4.4L-5.8 6.1L-7.4 7.7L-9.1 6ZM-10.2 6.7A1.5 1.5 0 1 0-8.1 8.8A1.5 1.5 0 1 0-10.2 6.7Z',
  },
  dagger: {
    name: 'Dagger', group: 'Attack', words: 'knife stab thief',
    d: 'M-2.8-1.4L2.5-6.7L8.8-8.8L6.7-2.5L1.4 2.8ZM0-.7L.7 0L5.3-4.6L4.6-5.3ZM-5.5-3L3 5.5L1.1 7.4L-7.4-1.1ZM-4.7 2.4L-2.4 4.7L-5.9 8.2L-8.2 5.9ZM-9.5 6.6A2 2 0 1 0-6.6 9.5A2 2 0 1 0-9.5 6.6Z',
  },
  axe: {
    name: 'Axe', group: 'Attack', words: 'chop viking',
    d: 'M4.3-10.6L6.4-9.5L-4.8 11.4L-6.8 10.4ZM5.9-7.1C8.5-5.9 11.6-5.7 13.7-6.3C14-.5 11.4 4.5 6.4 7.3C5.8 5.2 3.9 2.8 1.5 1.3ZM1.7-7.3L-3.5-6.7L-1.1-2.1Z',
  },
  spear: {
    name: 'Spear', group: 'Attack', words: 'lance pike',
    d: 'M10.6-10.6C10-4.9 8.1-2.7 4.1-2.1L2.1-4.1C2.7-8.1 4.9-10 10.6-10.6ZM.6-4.8L4.8-.6L3.5 .7L-.7-3.5ZM.3-1.7L1.7-.3L-9.5 11L-11 9.5Z',
  },
  bow: {
    name: 'Bow and arrow', group: 'Attack', words: 'range archer shoot',
    d: 'M-13-3.2C-2.5-10.1 10.1 2.5 3.2 13L1.3 12.2C5.8 3.6-3.6-5.8-12.2-1.3ZM-11.9-.7L-11.3-1.3L-5.6 4.4L-6.2 5ZM-5 6.2L-4.4 5.6L1.3 11.3L.7 11.9ZM-7 6.2L.3-1.1L1.1-.3L-6.2 7ZM2-2.8L5-5.8L5.8-5L2.8-2ZM3-7.6L8.8-8.8L7.6-3ZM-11.3 7.3L-7.5 6.3L-6.3 7.5L-7.3 11.3Z',
  },
  hammer: {
    name: 'War hammer', group: 'Attack', words: 'smash heavy build',
    d: 'M.1-2.6L2.3-1.2L-5.8 11.7L-8 10.3ZM-.1-14.2L12.8-6.1L13.4-3.4L10.7 1L7.9 1.7L-5-6.4L-5.6-9.2L-2.8-13.6ZM.4-12L-2.8-6.9L-1.9-6.4L1.3-11.5ZM9.8-6.2L6.6-1.1L7.4-.6L10.6-5.6Z',
  },
  claws: {
    name: 'Claws', group: 'Attack', words: 'beast monster scratch',
    d: 'M-9.5-12C-4-5-4 4-8.5 12C-.5 4.6-.4-6-9.5-12ZM-2.5-12.6C3-5 3 5-1.5 13C6.6 5 6.6-6-2.5-12.6ZM4.8-11C9.6-5 9.6 3.4 6 10.4C12.6 4 12.8-5 4.8-11Z',
  },
  fist: {
    name: 'Fist', group: 'Attack', words: 'punch power strength',
    d: 'M-9.8-5.4A2.2 2.2 0 0 1-5.4-5.4V.6H-9.8ZM-4.7-7.6A2.2 2.2 0 0 1-.3-7.6V.6H-4.7ZM.4-7.6A2.2 2.2 0 0 1 4.8-7.6V.6H.4ZM5.5-5.6A2.2 2.2 0 0 1 9.9-5.6V.6H5.5ZM-9.8 1.4H2.6A2.2 2.2 0 0 1 2.6 5.8H-3.6V6.6H3A3 3 0 0 0 5.6 1.4H9.9V4C9.9 7.4 8 9.4 6 10.4V13H-6V10.4C-8.4 9.2-9.8 6.6-9.8 4Z',
  },
  target: {
    name: 'Target', group: 'Attack', words: 'aim hit range',
    d: 'M-9.6 0A9.6 9.6 0 1 0 9.6 0A9.6 9.6 0 1 0 -9.6 0ZM-7.2 0A7.2 7.2 0 1 0 7.2 0A7.2 7.2 0 1 0 -7.2 0ZM-2.6 0A2.6 2.6 0 1 0 2.6 0A2.6 2.6 0 1 0 -2.6 0ZM-1.1-13H1.1V-9.9H-1.1ZM-1.1-6.9H1.1V-4.4H-1.1ZM-1.1 4.4H1.1V6.9H-1.1ZM-1.1 9.9H1.1V13H-1.1ZM-13-1.1H-9.9V1.1H-13ZM-6.9-1.1H-4.4V1.1H-6.9ZM4.4-1.1H6.9V1.1H4.4ZM9.9-1.1H13V1.1H9.9Z',
  },
  bomb: {
    name: 'Bomb', group: 'Attack', words: 'explode boom',
    d: 'M-10.4 3A8.8 8.8 0 1 0 7.200000000000001 3A8.8 8.8 0 1 0 -10.4 3ZM-6.6-.4A6 6 0 0 1-2.4-3.6L-1.9-2A4.4 4.4 0 0 0-5 .4ZM4.6-6.9L7.6-3.9L6-2.3L3-5.3ZM6.4-6.6C7.2-8.8 8.2-9.4 9.4-9.2L9.1-7.8C8.4-7.8 8-7.2 7.6-5.4ZM11-13L11.8-10.4L14-9L11.8-7.8L11-5.4L10-7.8L9.6-9.4L10-10.4Z',
  },
  bullet: {
    name: 'Bullet', group: 'Attack', words: 'shot gun shell',
    d: 'M-5.5 .1L.6-5.9C3.7-9.1 7.8-9.8 9.5-9.5C9.8-7.8 9.1-3.7 5.9-.6L-.1 5.5ZM-6.2 .8L-.8 6.2L-4.4 9.8L-9.8 4.4ZM-10.9 4.4L-4.4 10.9L-5.9 12.4L-12.4 5.9ZM-3.4 .3L1.6-4.7C3-6.1 4.5-6.8 5.8-7.2L-2.5 1.1Z',
  },
  blast: {
    name: 'Explosion', group: 'Attack', words: 'boom hit damage',
    d: 'M0-13.5L2.6-6.4L8.6-10.6L6.8-3.6L13.4-1.6L7.6 2.2L10.4 9L3.6 6.4L.6 13.2L-2.6 6.6L-9.6 9.6L-7.2 2.6L-13.4-.6L-6.8-3.4L-9.2-10L-2.8-6.6ZM.2-5L-1.2-2L-4.6-2.4L-2.4 .4L-3.8 3.6L-.6 2.4L1.2 5L2 1.8L5.2 .8L2.6-1L3.2-4L1-2.6Z',
  },
  bolt: {
    name: 'Lightning', group: 'Attack', words: 'attack electric energy speed shock',
    d: 'M3-12L-8 2H-1L-3 12L8-3H1Z',
  },
  // ---- Defence and life
  helmet: {
    name: 'Helmet', group: 'Defence and life', words: 'armor armour knight protect',
    d: 'M-10 9V-1C-10-8-5.6-12 0-12C5.6-12 10-8 10-1V9L3.4 11.6V2.4H7V-1.4H1.4V12H-1.4V-1.4H-7V2.4H-3.4V11.6Z',
  },
  castle: {
    name: 'Castle', group: 'Defence and life', words: 'wall tower armor base protect',
    d: 'M-10-11H-6.4V-8H-1.8V-11H1.8V-8H6.4V-11H10V-3L8-1V11H3V5.4A3 3 0 0 0-3 5.4V11H-8V-1L-10-3Z',
  },
  plus: {
    name: 'Cross', group: 'Defence and life', words: 'heal medic health',
    d: 'M-4-11.5H4V-4H11.5V4H4V11.5H-4V4H-11.5V-4H-4Z',
  },
  skull: {
    name: 'Skull', group: 'Defence and life', words: 'death poison kill dead',
    d: 'M0-11C6-11 10-7 10-1C10 3 8 5 6 6V10H-6V6C-8 5-10 3-10-1C-10-7-6-11 0-11ZM-6.5-1A2.5 2.5 0 1 0-1.5-1A2.5 2.5 0 1 0-6.5-1ZM1.5-1A2.5 2.5 0 1 0 6.5-1A2.5 2.5 0 1 0 1.5-1Z',
  },
  leaf: {
    name: 'Leaf', group: 'Defence and life', words: 'nature heal plant growth',
    d: 'M-10 11C-13-6 0-12 11-11C12 2 4 12-7 8Z',
  },
  // ---- Costs and goods
  coin: {
    name: 'Coin', group: 'Costs and goods', words: 'money gold price cost',
    d: 'M-11.6 0A11.6 11.6 0 1 0 11.6 0A11.6 11.6 0 1 0 -11.6 0ZM-9.4 0A9.4 9.4 0 1 0 9.4 0A9.4 9.4 0 1 0 -9.4 0ZM0-7L2-2.8L6.7-2.2L3.2 1.1L4.1 5.7L0 3.4L-4.1 5.7L-3.2 1.1L-6.7-2.2L-2-2.8Z',
  },
  key: {
    name: 'Key', group: 'Costs and goods', words: 'open lock secret',
    d: 'M1-8.9A5.6 5.6 0 1 0 8.9-1A5.6 5.6 0 1 0 1-8.9ZM3.3-6.6A2.4 2.4 0 1 0 6.6-3.3A2.4 2.4 0 1 0 3.3-6.6ZM-.1-1.8L1.8 .1L-7.9 9.9L-9.9 7.9ZM-2.3 4.8L.3 7.4L-1.4 9.1L-4 6.5ZM-5.2 7.8L-3.4 9.6L-5.1 11.3L-6.9 9.5Z',
  },
  flask: {
    name: 'Flask', group: 'Costs and goods', words: 'potion mana magic poison',
    d: 'M-4-12.6H4V-10H2.8V-4.4L10 8C11 10 9.6 12.4 7.4 12.4H-7.4C-9.6 12.4-11 10-10 8L-2.8-4.4V-10H-4ZM-4.2 1.4L-7.4 7.2C-6 8.4-3.4 6-.6 7C2.4 8 4.4 8 7 6.6L4.2 1.4Z',
  },
  book: {
    name: 'Book', group: 'Costs and goods', words: 'knowledge spell learn',
    d: 'M-12-9C-8-11-3.6-10.6-.8-8.6V10C-3.6 8.2-8 7.8-12 9.4ZM12-9C8-11 3.6-10.6 .8-8.6V10C3.6 8.2 8 7.8 12 9.4Z',
  },
  clock: {
    name: 'Clock', group: 'Costs and goods', words: 'time timer turns wait',
    d: 'M-11.8 0A11.8 11.8 0 1 0 11.8 0A11.8 11.8 0 1 0 -11.8 0ZM-9.4 0A9.4 9.4 0 1 0 9.4 0A9.4 9.4 0 1 0 -9.4 0ZM-1.1-7H1.1V-.5L5 3.4L3.4 5L-1.1 .5Z',
  },
  crown: {
    name: 'Crown', group: 'Costs and goods', words: 'king queen leader win',
    d: 'M-11 9V-7L-5 0L0-10L5 0L11-7V9Z',
  },
  // ---- Nature and magic
  sun: {
    name: 'Sun', group: 'Nature and magic', words: 'day light warm',
    d: 'M-5.8 0A5.8 5.8 0 1 0 5.8 0A5.8 5.8 0 1 0 -5.8 0ZM-2-8L0-13L2-8ZM4.2-7.1L9.2-9.2L7.1-4.2ZM8-2L13 0L8 2ZM7.1 4.2L9.2 9.2L4.2 7.1ZM2 8L0 13L-2 8ZM-4.2 7.1L-9.2 9.2L-7.1 4.2ZM-8 2L-13 0L-8-2ZM-7.1-4.2L-9.2-9.2L-4.2-7.1Z',
  },
  moon: {
    name: 'Moon', group: 'Nature and magic', words: 'night sleep dark',
    d: 'M4-11A11 11 0 1 0 10 6A9 9 0 0 1 4-11Z',
  },
  snow: {
    name: 'Snowflake', group: 'Nature and magic', words: 'cold ice freeze winter',
    d: 'M-1 0L-1-12L1-12L1 0ZM-1-8.2L-4.4-11.2L-3.2-12.4L0-9.6L3.2-12.4L4.4-11.2L1-8.2L1-6L-1-6ZM-.5-.9L9.9-6.9L10.9-5.1L.5 .9ZM6.6-5L7.5-9.4L9.1-9L8.3-4.8L12.3-3.4L11.9-1.8L7.6-3.2L5.7-2.1L4.7-3.9ZM.5-.9L10.9 5.1L9.9 6.9L-.5 .9ZM7.6 3.2L11.9 1.8L12.3 3.4L8.3 4.8L9.1 9L7.5 9.4L6.6 5L4.7 3.9L5.7 2.1ZM1 0L1 12L-1 12L-1 0ZM1 8.2L4.4 11.2L3.2 12.4L0 9.6L-3.2 12.4L-4.4 11.2L-1 8.2L-1 6L1 6ZM.5 .9L-9.9 6.9L-10.9 5.1L-.5-.9ZM-6.6 5L-7.5 9.4L-9.1 9L-8.3 4.8L-12.3 3.4L-11.9 1.8L-7.6 3.2L-5.7 2.1L-4.7 3.9ZM-.5 .9L-10.9-5.1L-9.9-6.9L.5-.9ZM-7.6-3.2L-11.9-1.8L-12.3-3.4L-8.3-4.8L-9.1-9L-7.5-9.4L-6.6-5L-4.7-3.9L-5.7-2.1Z',
  },
  paw: {
    name: 'Paw', group: 'Nature and magic', words: 'animal beast pet',
    d: 'M0-.6C4.4-.6 8 5 7 8.6C6 12 2.6 10.2 0 10.2C-2.6 10.2-6 12-7 8.6C-8 5-4.4-.6 0-.6ZM-11.2 -2A2.6 2.6 0 1 0 -6.0 -2A2.6 2.6 0 1 0 -11.2 -2ZM6.0 -2A2.6 2.6 0 1 0 11.2 -2A2.6 2.6 0 1 0 6.0 -2ZM-6.4 -7.4A3 3 0 1 0 -0.3999999999999999 -7.4A3 3 0 1 0 -6.4 -7.4ZM0.3999999999999999 -7.4A3 3 0 1 0 6.4 -7.4A3 3 0 1 0 0.3999999999999999 -7.4Z',
  },
  spark: {
    name: 'Sparkle', group: 'Nature and magic', words: 'magic mana wish',
    d: 'M-2-12C-1-3.6 .4-2.2 8.6-1C.4 .2-1 1.6-2 10C-3 1.6-4.4 .2-12.6-1C-4.4-2.2-3-3.6-2-12ZM8 3.6C8.4 7.2 9 7.8 12.6 8.2C9 8.6 8.4 9.2 8 12.8C7.6 9.2 7 8.6 3.4 8.2C7 7.8 7.6 7.2 8 3.6Z',
  },
  // ---- Signs
  eye: {
    name: 'Eye', group: 'Signs', words: 'see watch hidden secret',
    d: 'M-12 0C-6-9 6-9 12 0C6 9-6 9-12 0ZM-4 0A4 4 0 1 0 4 0A4 4 0 1 0-4 0Z',
  },
  up: {
    name: 'Arrow up', group: 'Signs', words: 'level more raise speed',
    d: 'M0-12.4L11.4-.6H4.8V11.6H-4.8V-.6H-11.4Z',
  },
  flag: {
    name: 'Flag', group: 'Signs', words: 'team goal win',
    d: 'M-9-12.6H-6.4V12.6H-9ZM-5.4-11.6C-1-13.4 2.6-8.6 10-11L7-4.8L10 1.6C2.6 3.8-1-.6-5.4 1Z',
  },
  note: {
    name: 'Note', group: 'Signs', words: 'music sound song',
    d: 'M-9.8 8A3.8 3.8 0 1 0 -2.2 8A3.8 3.8 0 1 0 -9.8 8ZM2.2 5.6A3.8 3.8 0 1 0 9.8 5.6A3.8 3.8 0 1 0 2.2 5.6ZM-4.6 7V-10.4L9.8-13V4.8H7.4V-6L-2.2-4.2V7Z',
  },
  foot: {
    name: 'Boot', group: 'Signs', words: 'move speed walk',
    d: 'M-8-12H1.6V.6C5 1.8 11.4 2.8 11.6 7.4V8.6H-8ZM-8 9.6H11.6V12H-8Z',
  },
};

/** Whether a number can sit on it: a shape has the room, a sword would disappear under it. */
export const holdsNumber = (id: string) => FIGURES[id].group === 'Shapes';

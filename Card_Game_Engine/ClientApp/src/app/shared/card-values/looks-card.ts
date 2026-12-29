import {CardLook, HEIGHT, LookAt, WIDTH, along, outline, pieces, wave} from "./look";
import {PALETTES} from "./model";
import {DARK, Drawn, PALE, box, chance, clamp, figure, group, mix, path, short, words} from "./shapes";

const CX = WIDTH / 2, CY = HEIGHT * 0.44;

/** Everything on a card can be seen changing by its amount; what else suits a look, it says itself. */
const CARD = {group: 'The card itself', w: 0, h: 0, whole: true, needsFull: true} as const;
const FLOAT = {down: ['float'], up: ['float']};

/** How far a frame reaches into the card: 1 for the thinnest, 5 for a full one. */
const framed = (v: LookAt) => (1 + 4 * clamp(v.part, 0, 1.4)) * v.strength;

const list = (count: number, one: (i: number) => Drawn): Drawn[] => Array.from({length: count}, (_, i) => one(i));
const card = (fill: string, opacity: number, top = 0, tall = HEIGHT) => box(0, top, WIDTH, tall, 0, fill, {opacity: short(clamp(opacity))});
/** What is above the most a look can count. */
const plus = (more: boolean) => more ? words('+', WIDTH - 12, HEIGHT - 14, 20, 20) : null;

/** The card with a ragged hole in it: what comes in from the edge, this far. */
const ragged = (deep: number, seed: number) => {
  const hole = Array.from({length: 44}, (_, i) => {
    const [x, y] = along(i / 44, 0), part = Math.min(47, deep + (chance(i + seed) - 0.5) * Math.min(deep, 13));
    return `${short(x + (WIDTH / 2 - x) * part / WIDTH * 2)} ${short(y + (HEIGHT / 2 - y) * part / HEIGHT * 2)}`;
  }).join('L');
  return `M-4-4H${WIDTH + 4}V${short(HEIGHT + 4)}H-4ZM${hole}Z`;
};

/** The order the tiles of the puzzle go missing in. */
const TILES = Array.from({length: 24}, (_, i) => i).sort((a, b) => chance(a + 9) - chance(b + 9));

/** Where the wounds are, and how many of them a card has: one for each point, or each part of a bigger full. */
const WOUNDS = [[58, 14], [18, 40], [54, 66], [14, 84], [34, 8]];
const wounds = (v: LookAt) => (1 - v.level) * Math.min(WOUNDS.length, Math.max(1, Math.round(v.full)));

export const CARD_LOOKS: Record<string, CardLook> = {
  outline: {
    ...CARD, name: 'Line around the card', text: 'The outline of the card is the bar: it gets shorter around the edge.',
    parts: ['strength'], trails: true, own: {...FLOAT, travel: 'trail'},
    draw: v => {
      const d = outline(4, 6), width = 5 * v.strength;
      const line = (part: number, color: string, thick: number, opacity = 1): Drawn => part <= 0 ? null : path(d, {
        fill: 'none', stroke: color, 'stroke-width': short(thick), opacity: opacity < 1 ? opacity : null, 'stroke-linecap': 'round', pathLength: 100,
        'stroke-dasharray': `${short(clamp(part) * 100)} 200`,
      });
      return [line(1, DARK, width + 2, 0.55), line(v.trail, PALE, width, 0.75), line(v.level, v.color, width), line(v.part - 1, PALE, width * 0.4)];
    },
  },
  dashes: {
    ...CARD, name: 'Dashes around the card', text: 'The outline in pieces, one for each point.',
    parts: ['strength'], limit: 30, own: {...FLOAT, travel: 'steps'},
    draw: v => {
      const {count, full, left, more} = pieces(v, 30), long = 88 / count;
      return [...list(count, i => path(outline(4, 6), {
        fill: 'none', stroke: left(i) <= 0.5 ? DARK : i >= full ? PALE : v.color, opacity: left(i) > 0.5 ? null : 0.5, 'stroke-width': short(6 * v.strength), pathLength: 100,
        'stroke-dasharray': `${short(long)} 200`, 'stroke-dashoffset': short(-(i * 100 + 6) / count),
      })), plus(more)];
    },
  },
  around: {
    ...CARD, name: 'Icons around the card', text: 'Leaves, skulls or stars along the edge, one for each point.',
    parts: ['icon'], limit: 20, own: {...FLOAT, travel: 'steps', icon: 'leaf', colorMode: 'one'},
    draw: v => {
      const {count, full, left, more} = pieces(v, 20);
      return [...list(count, i => {
        const [x, y] = along(i / count + 0.06, 10);
        return group([
          figure(v.icon, x, y, 0.52, '#1d0d1790'), left(i) ? figure(v.icon, x, y, 0.52 * left(i), i >= full ? PALE : v.color, {stroke: DARK, 'stroke-width': 2.4, 'paint-order': 'stroke'}) : null,
        ]);
      }), plus(more)];
    },
  },
  frame: {
    ...CARD, name: 'Frame thickness', text: 'Strong cards have a heavy frame, weak ones a thread.',
    parts: ['strength'], own: {...FLOAT, travel: 'spring', colors: PALETTES['Royal'], colorMode: 'one'},
    // (the number stands so near the edge of a card that even a thread would touch it: the picture makes room)
    frame: framed, draw: v => [path(outline(0, 0) + outline(short(framed(v)), 5), {fill: v.color, 'fill-rule': 'evenodd'})],
  },
  aura: {
    ...CARD, name: 'Inner glow', text: 'Light from the edges, stronger with more points.',
    parts: ['strength'], strengthName: 'Strength', own: {...FLOAT, travel: 'spring', colors: PALETTES['Fire'], colorMode: 'one'},
    draw: v => list(14, i => path(outline(0, 7), {
      fill: 'none', stroke: v.color, 'stroke-width': short((i + 1) * 3.4 * clamp(v.part, 0, 1.4) * v.strength), opacity: 0.1,
    })),
  },
  hue: {
    ...CARD, name: 'Hue over the card', text: 'The whole card takes the color of its level.',
    parts: ['strength'], strengthName: 'Strength', own: {...FLOAT, travel: 'count'},
    draw: v => [card(v.color, 0.5 * v.strength)],
  },
  hurt: {
    ...CARD, name: 'Hue when hurt', text: 'Clean when it is full: the color only comes in as points are lost.',
    parts: ['strength'], strengthName: 'Strength', own: {...FLOAT, travel: 'count', down: ['float', 'hit'], colors: PALETTES['Blood'], colorMode: 'one'},
    draw: () => [], wash: v => ({blend: 'multiply', shapes: [card(v.color, (1 - v.level) * v.strength)]}),
  },
  faded: {
    ...CARD, name: 'Losing its color', text: 'The picture turns gray little by little.',
    parts: [], colorless: true, own: {...FLOAT, travel: 'count'},
    draw: v => [card(DARK, (1 - v.level) * 0.3)], wash: v => ({blend: 'saturation', shapes: [card('#808080', 1 - v.level)]}),
  },
  level: {
    ...CARD, name: 'Color level', text: 'The picture has its color only up to the level.',
    parts: [], own: {...FLOAT, travel: 'spring'},
    draw: v => {
      const y = HEIGHT * (1 - v.level);
      return [card(DARK, 0.4, 0, y), y > 1 && y < HEIGHT - 1 ? path(`M0 ${short(y)}H${WIDTH}`, {stroke: v.color, 'stroke-width': 2.5}) : null];
    },
    wash: v => ({blend: 'saturation', shapes: [card('#808080', 1, 0, HEIGHT * (1 - v.level))]}),
  },
  flood: {
    ...CARD, name: 'Flooded card', text: 'The whole card is the glass and the value is the water.',
    parts: ['strength'], strengthName: 'Strength', trails: true, own: {...FLOAT, travel: 'trail', colors: PALETTES['Sea'], colorMode: 'one'},
    draw: v => {
      const water = (level: number, fill: string, opacity: number) =>
        path(wave(WIDTH + 4, mix(HEIGHT + 4, level > 1 ? -4 : 8, clamp(level)), HEIGHT + 6, v.n * 2, 3), {fill, opacity: short(clamp(opacity))});
      return [group([water(v.trail, PALE, 0.35), water(v.level, v.color, 0.6 * v.strength)], {transform: `translate(${CX} 0)`})];
    },
  },
  spotlight: {
    ...CARD, name: 'Shrinking spotlight', text: 'Darkness closes in around the picture.',
    parts: ['strength'], strengthName: 'Strength', colorless: true, own: {...FLOAT, travel: 'spring'},
    draw: v => {
      // Full: wide enough to reach the corners, so nothing is dark
      const r = short(mix(14, 92, v.level)), y = short(CY);
      return [path(`M0 0H${WIDTH}V${short(HEIGHT)}H0ZM${CX - r} ${y}A${r} ${r} 0 1 0 ${CX + r} ${y}A${r} ${r} 0 1 0 ${CX - r} ${y}Z`,
        {fill: DARK, 'fill-rule': 'evenodd', opacity: short(clamp(0.85 * v.strength))})];
    },
  },
  cracks: {
    ...CARD, name: 'Cracked glass', text: 'More cracks with every point that is lost.',
    parts: [], colorless: true, own: {...FLOAT, travel: 'count', down: ['float', 'hit']},
    draw: v => list(10, i => {
      const there = clamp((1 - v.level) * 10 - i);
      if (!there) return null;
      let [x, y] = along(chance(i + 3), 0), d = `M${short(x)} ${short(y)}`;
      const middle = Math.atan2(HEIGHT / 2 - y, WIDTH / 2 - x);
      for (let k = 0; k < 5; k++) {
        const turn = middle + (chance(i * 9 + k) - 0.5) * 1.7;
        x += Math.cos(turn) * 13 * there;
        y += Math.sin(turn) * 13 * there;
        d += `L${short(x)} ${short(y)}`;
      }
      return group([
        path(d, {fill: 'none', stroke: DARK, 'stroke-width': 3.4, 'stroke-linejoin': 'bevel'}), path(d, {fill: 'none', stroke: PALE, 'stroke-width': 1.3}),
      ]);
    }),
  },
  wounds: {
    ...CARD, name: 'Claw marks', text: 'Every loss leaves a wound on the picture, five at most.',
    parts: [], own: {...FLOAT, travel: 'steps', down: ['float', 'slash'], colors: PALETTES['Blood'], colorMode: 'one'},
    draw: v => list(Math.ceil(wounds(v) - 0.001), i => {
      // Three cuts beside each other, thin at both ends, torn from the top down
      const there = clamp(wounds(v) - i), [left, top] = WOUNDS[i], lean = i % 2 ? 9 : -9;
      return group([0, 1, 2].map(k => {
        const x = left + k * 10, y = top + (k === 1 ? -4 : 0), long = (k === 1 ? 44 : 37) * there, across = lean * there, wide = 5 * there;
        return path(`M${x} ${y}Q${short(x + across / 2 + wide)} ${short(y + long / 2)} ${short(x + across)} ${short(y + long)}Q${short(x + across / 2 - wide)} ${short(y + long / 2)} ${x} ${y}Z`,
          {fill: v.color, stroke: DARK, 'stroke-width': 1.2});
      }));
    }),
  },
  burnt: {
    ...CARD, name: 'Burnt edges', text: 'Fire eats its way in from the edge as the value falls.',
    parts: [], colorless: true, own: {...FLOAT, travel: 'count'},
    draw: v => v.level < 0.99 ? [path(ragged((1 - v.level) * 40, 5), {fill: '#1c1210', stroke: '#ff7a2b', 'stroke-width': 2.4, 'fill-rule': 'evenodd'})] : [null],
  },
  frozen: {
    ...CARD, name: 'Frozen edges', text: 'Ice closes in. For slow, frozen or sleeping cards.',
    parts: [], colorless: true, own: {...FLOAT, travel: 'count'},
    draw: v => [[1.25, '#7cc6e4', 0.65], [0.8, '#e9f8ff', 0.9]].map(([deep, fill, opacity]) =>
      v.level < 0.99 ? path(ragged((1 - v.level) * 38 * (deep as number), 17), {fill, opacity, 'fill-rule': 'evenodd'}) : null),
  },
  tiles: {
    ...CARD, name: 'Missing tiles', text: 'The picture is a puzzle that loses its pieces.',
    parts: [], colorless: true, own: {...FLOAT, travel: 'count'},
    draw: v => TILES.map((tile, i) => {
      const gone = clamp((1 - v.level) * 24 - i), w = WIDTH / 4, h = HEIGHT / 6;
      return gone ? box((tile % 4 + 0.5) * w - w / 2 * gone, (Math.floor(tile / 4) + 0.5) * h - h / 2 * gone, w * gone + 0.8, h * gone + 0.8, 0, DARK) : null;
    }),
  },
  doors: {
    ...CARD, name: 'Closing doors', text: 'Two doors slide in, and they are closed at zero.',
    parts: [], own: {...FLOAT, travel: 'spring', colorMode: 'blend'},
    draw: v => {
      const w = WIDTH / 2 * (1 - v.level);
      return w < 0.5 ? [] : [box(0, 0, w, HEIGHT, 0, '#3b2a33'), box(w - 3, 0, 3, HEIGHT, 0, v.color), box(WIDTH - w, 0, w, HEIGHT, 0, '#3b2a33'), box(WIDTH - w, 0, 3, HEIGHT, 0, v.color)];
    },
  },
  rays: {
    ...CARD, name: 'Rays of light', text: 'A ray for each point, from the middle outward.',
    parts: ['strength'], strengthName: 'Strength', limit: 20, own: {...FLOAT, travel: 'steps', up: ['float', 'shine'], colors: PALETTES['Royal'], colorMode: 'one'},
    draw: v => {
      const {count, left, more} = pieces(v, 20), half = Math.min(0.5, 1.32 / count);
      return [...list(Math.min(count, Math.ceil(v.n)), i => {
        const turn = i / count * 2 * Math.PI - Math.PI / 2, far = HEIGHT * left(i), y = short(CY);
        return path(`M${CX} ${y}L${short(CX + Math.cos(turn - half) * far)} ${short(CY + Math.sin(turn - half) * far)}L${short(CX + Math.cos(turn + half) * far)} ${short(CY + Math.sin(turn + half) * far)}Z`,
          {fill: v.color, opacity: short(clamp(0.4 * v.strength))});
      }), plus(more)];
    },
  },
};

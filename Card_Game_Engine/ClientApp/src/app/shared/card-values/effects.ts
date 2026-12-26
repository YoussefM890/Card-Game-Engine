import {Change} from "./changes";
import {HEIGHT, WIDTH} from "./look";
import {DARK, Drawn, PALE, box, bump, chance, circle, clamp, figure, group, mix, path, settle, short, words} from "./shapes";

/** How something is moved, on a card 100 wide. */
export interface Moved {
  x?: number;
  y?: number;
  scale?: number;
  /** Squashed: how much of its width and of its height. */
  wide?: number;
  tall?: number;
  /** Turned over: how much of its width is seen. */
  flat?: number;
  /** In degrees. */
  turn?: number;
  opacity?: number;
}

/** What an effect does at a moment: how it moves the value or the whole card, and what it draws under it, over it and beyond the card. */
export interface EffectFrame {
  move?: Moved;
  card?: Moved;
  under?: Drawn[];
  over?: Drawn[];
  outside?: Drawn[];
  /** Round holes in the card: the table is seen through them. */
  holes?: { x: number, y: number, r: number }[];
}

export interface Effect {
  name: string;
  text: string;
  /** When it suits. */
  use: 'loss' | 'gain' | 'both';
  /** How many times as long as the change itself. */
  long?: number;
  at(change: Change, p: number): EffectFrame;
}

const several = (count: number, one: (i: number) => Drawn): Drawn[] => Array.from({length: count}, (_, i) => one(i));
const dot = (x: number, y: number, r: number, fill: string, opacity = 1) => circle(r, {fill, opacity: opacity < 1 ? short(clamp(opacity)) : null}, x, y);

/** A drop of paint that hit something: round, with arms of any length. */
const SPLAT = (() => {
  const at = (i: number, r: number) => `${short(Math.cos(i * Math.PI / 9) * r)} ${short(Math.sin(i * Math.PI / 9) * r)}`;
  let d = `M${at(0, 9)}`;
  for (let i = 0; i < 18; i += 2) {
    const arm = 13 + chance(i + 2) * 8;
    d += `Q${at(i + 0.6, 8)} ${at(i + 0.7, arm)}Q${at(i + 1, arm + 3)} ${at(i + 1.3, arm)}Q${at(i + 1.4, 8)} ${at(i + 2, 9)}`;
  }
  return d + 'Z';
})();

/** What is seen besides the amount: as many as a value has, each an entry of its own. */
export const EFFECTS: Record<string, Effect> = {
  // ---- the value itself
  float: {
    name: 'Floating number', text: 'How much it changed rises off the card and fades.', use: 'both', long: 1.4,
    // Exact, never shortened: on "12.5K" the number itself would not move
    at: (c, p) => !c.by ? {} : {
      outside: [words(`${c.by > 0 ? '+' : '−'}${Math.abs(c.by)}`, c.x, c.y - (14 + 24 * c.force) * settle(p), 15 + 9 * c.force, 90, c.color, DARK, 1 - p ** 4)],
    },
  },
  pop: {name: 'Pop', text: 'Swells and returns.', use: 'both', at: (c, p) => ({move: {scale: 1 + 0.6 * c.force * bump(p)}})},
  shake: {
    name: 'Shake', text: 'A nervous side to side.', use: 'loss',
    at: (c, p) => ({move: {x: Math.sin(p * 32) * 5 * c.force * (1 - p)}}),
  },
  turn: {name: 'Turn over', text: 'Spins like a coin.', use: 'both', at: (_, p) => ({move: {flat: Math.abs(Math.cos(p * Math.PI * 2))}})},
  stamp: {
    name: 'Stamp', text: 'The new value slams down from above.', use: 'gain',
    at: (c, p) => ({
      move: {scale: p < 0.35 ? 1 + 2.4 * (1 - p / 0.35) ** 2 : 1, opacity: clamp(p * 5)},
      card: p > 0.35 ? {y: 3 * c.force * (1 - p) * Math.cos(p * 30)} : {},
    }),
  },
  jelly: {
    name: 'Jelly', text: 'Squashed and stretched until it settles.', use: 'both',
    at: (c, p) => {
      const by = 0.32 * c.force * Math.exp(-4 * p) * Math.sin(p * 22);
      return {move: {wide: 1 + by, tall: 1 - by}};
    },
  },
  spin: {
    name: 'Full spin', text: 'Once around: to the right going up, to the left going down.', use: 'gain',
    at: (c, p) => ({move: {turn: 360 * settle(p) * (c.to < c.from ? -1 : 1)}}),
  },
  ghost: {
    name: 'Ghost of the old value', text: 'The old number drifts away, bigger and bigger.', use: 'both',
    at: (c, p) => ({outside: [words(c.was, c.x, c.y - 26 * settle(p), 20 + 34 * p, 130, PALE, DARK, 0.85 * (1 - p))]}),
  },
  glitch: {
    name: 'Glitch', text: 'The number tears apart, like on a broken screen.', use: 'loss',
    at: (c, p) => {
      const by = (chance(Math.floor(p * 16)) - 0.5) * 14 * c.force * (1 - p);
      return {
        move: {x: by},
        outside: p < 0.85 ? [words(c.is, c.x - by - 3, c.y, 22, 80, '#00e5ff', 'none', 0.75), words(c.is, c.x - by + 3, c.y + 1, 22, 80, '#ff2a6d', 'none', 0.75)] : [],
      };
    },
  },
  // ---- around the value
  flash: {
    name: 'Color flash', text: 'The value lights up for a moment.', use: 'both',
    at: (c, p) => ({
      over: [{tag: 'ellipse', a: {cx: short(c.x), cy: short(c.y), rx: short(c.w * 0.75), ry: short(c.h * 0.75), fill: c.color, opacity: short((1 - p) * 0.9)}}],
    }),
  },
  glow: {
    name: 'Soft glow', text: 'A calm light behind the value.', use: 'gain', long: 1.6,
    at: (c, p) => ({under: several(5, i => circle((12 + i * 6) * (0.8 + c.force * 0.4), {fill: c.color, opacity: short(0.24 * bump(p))}, c.x, c.y))}),
  },
  shockwave: {
    name: 'Shockwave', text: 'A ring opens from where it hits.', use: 'both',
    at: (c, p) => ({
      outside: [circle(55 * c.force * settle(p), {fill: 'none', stroke: c.color, 'stroke-width': short(6 * (1 - p)), opacity: short(1 - p)}, c.x, c.y)],
    }),
  },
  pieces: {
    name: 'Pieces fly off', text: 'Bits break away and fall.', use: 'loss', long: 1.3,
    at: (c, p) => ({
      outside: several(Math.round(8 + 8 * c.force), i => {
        const turn = chance(i) * 6.28, far = (14 + chance(i + 50) * 34) * c.force * settle(p);
        return dot(c.x + Math.cos(turn) * far, c.y + Math.sin(turn) * far + 45 * p * p, 3.4 * (1 - p * 0.6), i % 3 ? c.color : PALE, 1 - p ** 3);
      }),
    }),
  },
  gather: {
    name: 'Drawn in', text: 'Sparks fly in from all around and join the value.', use: 'gain', long: 1.2,
    at: (c, p) => ({
      move: {scale: 1 + 0.25 * bump(clamp(p * 2 - 1))},
      outside: several(12, i => {
        const turn = i * 0.52 + p * 2, there = clamp(p * 1.5 - i * 0.04), far = (1 - there * there) * 58 * c.force;
        return there >= 1 ? null : dot(c.x + Math.cos(turn) * far, c.y + Math.sin(turn) * far, 2.8, i % 2 ? c.color : PALE, clamp(p * 6));
      }),
    }),
  },
  stars: {
    name: 'Circling stars', text: 'Stars go around the value and leave.', use: 'gain', long: 1.6,
    at: (c, p) => ({
      outside: several(5, i => {
        const turn = i * 1.257 + p * 6, far = 22 + 14 * p;
        return figure('star', c.x + Math.cos(turn) * far, c.y + Math.sin(turn) * far * 0.7, 0.42 * Math.sqrt(Math.max(0, bump(p))), i % 2 ? PALE : c.color,
          {stroke: DARK, 'stroke-width': 2, 'paint-order': 'stroke'});
      }),
    }),
  },
  fire: {
    name: 'On fire', text: 'Flames behind the value: taller for a bigger change.', use: 'gain', long: 2.2,
    at: (c, p) => {
      const there = Math.max(0, bump(p));
      return {
        move: {x: Math.sin(p * 70) * 1.3 * there},
        under: several(7, i => {
          const size = (1.7 + c.force * 1.1) * there ** 0.6 * (0.75 + 0.25 * Math.sin(p * 40 + i * 2));
          return figure('flame', c.x + (i - 3) * 8, c.y + 4 - size * 9, size * (1 - Math.abs(i - 3) * 0.14), i % 2 ? '#ff6a2b' : '#ffb02e', {opacity: 0.95});
        }),
      };
    },
  },
  lightning: {
    name: 'Lightning', text: 'Strikes the value from above the card.', use: 'gain',
    at: (c, p) => {
      let d = `M${short(c.x + 6)} -24`;
      for (let i = 1; i < 6; i++) d += `L${short(c.x + (i < 5 ? (chance(i + Math.floor(p * 6)) - 0.5) * 24 : 0))} ${short(mix(-24, c.y, i / 5))}`;
      // Two flickers and it is gone: more of them in a second is bad for some eyes
      const light = p < 0.6 ? Math.floor(p * 10) % 3 ? 1 : 0.35 : 1 - (p - 0.6) / 0.4;
      return {
        outside: [group([path(d, {stroke: c.color, 'stroke-width': short(7 * c.force)}), path(d, {stroke: PALE, 'stroke-width': 3})],
          {fill: 'none', 'stroke-linejoin': 'bevel', opacity: short(light)})],
      };
    },
  },
  arrows: {
    name: 'Arrows', text: 'Arrows stream up or down: clear without any color.', use: 'both', long: 1.3,
    at: (c, p) => {
      const way = c.to > c.from ? -1 : 1;
      return {
        over: several(4, i => {
          const at = clamp(p * 1.5 - i * 0.13);
          return path(`M${short(c.x - 9)} ${short(c.y + way * (at * 68 - 34))}l9 ${way * 8}l9 ${-way * 8}`,
            {fill: 'none', stroke: c.color, 'stroke-width': 5, 'stroke-linecap': 'round', 'stroke-linejoin': 'round', opacity: short(clamp(bump(at)))});
        }),
      };
    },
  },
  confetti: {
    name: 'Confetti', text: 'For a record, a level up or a win.', use: 'gain', long: 1.9,
    at: (c, p) => ({
      outside: several(18, i => {
        const turn = -Math.PI / 2 + (chance(i) - 0.5) * 2.2, far = (40 + chance(i + 20) * 45) * c.force;
        const x = c.x + Math.cos(turn) * far * p * 1.3, y = c.y + Math.sin(turn) * far * p * 2 + 100 * p * p;
        return box(-2.5, -1.5, 5, 3, 0, ['#ffd23f', '#7ff0dc', '#ff8a9b', PALE][i % 4],
          {transform: `translate(${short(x)} ${short(y)}) rotate(${short(p * 900 + i * 40)})`, opacity: short(1 - p ** 4)});
      }),
    }),
  },
  // ---- on the picture
  crack: {
    name: 'Crack', text: 'Lines break out from the value.', use: 'loss', long: 1.4,
    at: (c, p) => {
      const lines = Array.from({length: 6}, (_, i) => {
        let turn = i * 1.05 + c.from, x = c.x, y = c.y, d = `M${short(x)} ${short(y)}`;
        for (let k = 0; k < 4; k++) {
          turn += (chance(i * 7 + k) - 0.5) * 1.1;
          const far = 11 * c.force * settle(clamp(p * 4));
          x += Math.cos(turn) * far;
          y += Math.sin(turn) * far;
          d += `L${short(x)} ${short(y)}`;
        }
        return d;
      });
      const line = (d: string, color: string, width: number) => path(d, {fill: 'none', stroke: color, 'stroke-width': width});
      return {over: [group([...lines.map(d => line(d, DARK, 3.5)), ...lines.map(d => line(d, PALE, 1.4))], {opacity: short(1 - p ** 3)})]};
    },
  },
  drip: {
    name: 'Drip', text: 'Drops run down the picture.', use: 'loss', long: 1.8,
    at: (c, p) => ({
      over: [group(several(5, i => {
        const x = c.x + (i - 2) * 5.5, there = clamp(p * 1.4 - chance(i + 4) * 0.4), y = c.y + 6 + (HEIGHT - c.y) * there * there * (0.5 + chance(i) * 0.6);
        return group([path(`M${short(x)} ${short(c.y + 4)}V${short(y)}`, {stroke: c.color, 'stroke-width': 2.8, 'stroke-linecap': 'round'}), dot(x, y, 3, c.color)]);
      }), {opacity: short(1 - p ** 3)})],
    }),
  },
  splat: {
    name: 'Splat', text: 'Paint lands on the picture and fades.', use: 'loss', long: 1.6,
    at: (c, p) => {
      const size = settle(clamp(p * 7)) * c.force * 1.7;
      return {
        under: [group([path(SPLAT, {fill: c.color, transform: `translate(${short(c.x)} ${short(c.y)}) scale(${short(size)})`}), ...several(8, i => {
          const far = (19 + chance(i) * 13) * size, turn = i * 0.8 + chance(i + 3);
          return dot(c.x + Math.cos(turn) * far, c.y + Math.sin(turn) * far, (0.7 + chance(i + 9) * 1.5) * size, c.color);
        })], {opacity: short(1 - p ** 4)})],
      };
    },
  },
  bandage: {
    name: 'Bandage', text: 'A plaster lands on the value: healing, with a smile.', use: 'gain', long: 1.8,
    at: (c, p) => ({
      over: [group([
        box(-22, -7, 44, 14, 7, '#f0c39a', {stroke: '#a86f42'}), box(-8, -7, 16, 14, 1, '#f8dcc0'),
        ...[-4, 0, 4].flatMap(x => [dot(x, -2.5, 1, '#a86f42'), dot(x, 2.5, 1, '#a86f42')]),
      ], {transform: `translate(${short(c.x)} ${short(c.y)}) rotate(-28) scale(${short(p < 0.2 ? 2 - p * 5 : 1)})`, opacity: short(clamp(p * 8) * (1 - p ** 6))})],
    }),
  },
  token: {
    name: 'Token drops', text: 'A token falls onto the card, with how much it is worth.', use: 'gain', long: 1.5,
    at: (c, p) => {
      const fall = clamp(p / 0.32), land = clamp((p - 0.32) / 0.3), size = mix(1.8, 1, fall), squash = bump(land) * (1 - land);
      return {
        under: land > 0 && land < 1 ? [circle(short(mix(10, 34, settle(land))), {fill: 'none', stroke: PALE, 'stroke-width': short(5 * (1 - land))}, short(c.x), short(c.y))] : [],
        outside: [group([
          circle(14, {fill: '#ffc83d', stroke: DARK, 'stroke-width': 2.4}), circle(10, {fill: 'none', stroke: '#fff0b8', 'stroke-width': 1.8}),
          c.by > 0 ? words(`+${c.by}`, 0, 0, 12, 18) : figure('star', 0, 0, 0.5, PALE),
        ], {transform: `translate(${short(c.x)} ${short(c.y - 70 * (1 - fall * fall))}) scale(${short(size * (1 + squash * 0.7))} ${short(size * (1 - squash * 0.8))})`, opacity: short(1 - clamp((p - 0.82) / 0.18))})],
        card: {y: 3 * squash, scale: 1 - 0.05 * squash},
      };
    },
  },
  // ---- the whole card
  slash: {
    name: 'Slash', text: 'A blade crosses the whole card.', use: 'loss',
    at: (c, p) => {
      const tip = settle(clamp(p * 3)), tail = clamp(p * 2 - 0.7), wide = 8 * c.force * (1 - p);
      const X = (at: number) => mix(WIDTH + 6, -6, at), Y = (at: number) => mix(-6, HEIGHT * 0.8, at), half = (tip + tail) / 2;
      return {
        over: [path(`M${short(X(tail))} ${short(Y(tail))}L${short(X(half) - wide)} ${short(Y(half) - wide)}L${short(X(tip))} ${short(Y(tip))}L${short(X(half) + wide)} ${short(Y(half) + wide)}Z`, {fill: PALE})],
        card: {turn: 2.5 * c.force * bump(clamp(p * 2))},
      };
    },
  },
  hit: {
    name: 'White hit', text: 'One bright moment, then back. Short and very strong.', use: 'loss', long: 0.6,
    at: (_, p) => p < 0.3 ? {over: [box(0, 0, WIDTH, HEIGHT, 0, PALE, {opacity: 0.9})], card: {scale: 0.94}} : {},
  },
  recoil: {
    name: 'Card recoil', text: 'The whole card is knocked back.', use: 'loss',
    at: (c, p) => {
      const far = c.force * Math.max(0, bump(p ** 0.45));
      return {card: {x: -11 * far, turn: -6 * far}};
    },
  },
  lift: {
    name: 'Lift to the player', text: 'The card comes closer, so the change is not missed.', use: 'both', long: 1.6,
    at: (_, p) => {
      const near = Math.max(0, bump(p)) ** 0.6;
      return {card: {scale: 1 + 0.2 * near}, move: {scale: 1 + 0.5 * near}};
    },
  },
  sweep: {
    name: 'Color sweep', text: 'A band of color crosses the card: down for a loss, up for a gain.', use: 'both',
    at: (c, p) => {
      const y = c.to < c.from ? mix(-60, HEIGHT, p) : mix(HEIGHT, -60, p);
      return {over: [box(0, y, WIDTH, 60, 0, c.color, {opacity: 0.35}), box(0, y + 18, WIDTH, 24, 0, c.color, {opacity: 0.5})]};
    },
  },
  shine: {
    name: 'Shine', text: 'A reflection slides over the card, like foil.', use: 'gain',
    at: (_, p) => {
      const x = mix(-90, WIDTH + 40, p), foot = short(HEIGHT);
      return {over: [path(`M${short(x)} ${foot}L${short(x + 50)} 0H${short(x + 72)}L${short(x + 22)} ${foot}Z`, {fill: PALE, opacity: 0.65})]};
    },
  },
  bite: {
    name: 'Bite', text: 'Something takes a mouthful out of the card, then it heals.', use: 'loss', long: 1.8,
    at: (c, p) => {
      const left = c.x < WIDTH / 2, x = left ? 0 : WIDTH, top = clamp(c.y - 13, 16, HEIGHT - 44), there = p < 0.75 ? 1 : 1 - (p - 0.75) * 4;
      return {
        holes: [0, 1, 2].flatMap(i => p > i * 0.12 ? [
          {x, y: top + i * 13, r: 12 * c.force * there}, {x: x + (left ? 9 : -9) * c.force, y: top + i * 13 + 6, r: 5 * c.force * there},
        ] : []),
      };
    },
  },
};

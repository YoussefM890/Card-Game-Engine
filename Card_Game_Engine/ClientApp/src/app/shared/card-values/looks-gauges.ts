import {FIGURES} from "./figures";
import {COUNTED, CardLook, GAUGES, HEIGHT, LookAt, WIDTH, amount, long, pieces, seated, wave} from "./look";
import {PALETTES} from "./model";
import {DARK, Drawn, PALE, arc, box, circle, clamp, figure, group, mix, path, short, words, written} from "./shapes";

const onLiquid = (v: LookAt) => seated(v, 34, 17, 27 * Math.max(1, v.big));

/** How wide the side bar is with its number at its foot. */
const sideWidth = (v: LookAt) => v.number ? Math.max(14, Math.min(34, long(v.text, 12 * v.big) + 3)) : 14;

/** The clip on the scale: wide enough for its number. */
const clipWidth = (v: LookAt) => Math.max(20, Math.min(34, long(v.text, 13) + 7));

/** The numbers printed on a scale: at most nine, a round step apart. */
function scale(v: LookAt): number[] {
  let step = 1;
  for (let i = 0; v.full / step > 8; i++) step *= i % 3 === 1 ? 2.5 : 2; // 1, 2, 5, 10, 20, 50...
  const first = Math.ceil(v.emptyAt / step) * step;
  return Array.from({length: Math.floor((v.fullAt - first) / step + 0.001) + 1}, (_, i) => first + i * step);
}

export const GAUGE_LOOKS: Record<string, CardLook> = {
  bar: {
    group: 'Bars and gauges', name: 'Health bar', text: 'What is above full shows as a pale part at the end.',
    w: 86, h: 13, parts: ['number', 'numberSize'], needsFull: true, trails: true, thin: true, writes: 'rolling', own: {...GAUGES, at: 'bottom'},
    draw: v => [
      box(-43, -6.5, 86, 13, 4, DARK),
      box(-41, -4.5, 82 * v.trail, 9, 2.5, PALE, {opacity: 0.75}),
      box(-41, -4.5, 82 * v.level, 9, 2.5, v.color),
      v.part > 1 ? box(41 - 82 * clamp(v.part - 1), -4.5, 82 * clamp(v.part - 1), 9, 2.5, PALE, {opacity: 0.6}) : null,
      v.number ? amount(v, 0, 0, 12.5 * v.big, 78, PALE) : null,
    ],
  },
  strip: {
    group: 'Bars and gauges', name: 'Edge strip', text: 'A thin bar along one side of the card. The place says which side.',
    w: 0, h: 0, whole: true, places: ['left', 'right', 'top', 'bottom'], parts: ['strength'], needsFull: true, trails: true, own: {...GAUGES, at: 'left'},
    middle: v => v.sideX ? {x: v.sideX < 0 ? 5 : WIDTH - 5, y: HEIGHT / 2, w: 14, h: HEIGHT * 0.7} : {x: WIDTH / 2, y: v.sideY < 0 ? 5 : HEIGHT - 5, w: WIDTH * 0.7, h: 14},
    draw: v => {
      const thick = 8 * v.strength;
      const part = (level: number, color: string, opacity: number | null) => v.sideX
        ? box(v.sideX > 0 ? WIDTH - thick : 0, HEIGHT * (1 - level), thick, HEIGHT * level, 0, color, {opacity})
        : box(0, v.sideY < 0 ? 0 : HEIGHT - thick, WIDTH * level, thick, 0, color, {opacity});
      return [part(1, DARK, 0.8), part(v.trail, PALE, 0.75), part(v.level, v.color, null)];
    },
  },
  sidebar: {
    group: 'Bars and gauges', name: 'Side bar', text: 'Fills from the bottom. Good along the left side, which a hand leaves free.',
    w: sideWidth, h: 96, parts: ['number', 'numberSize'], needsFull: true, trails: true, thin: true, writes: 'rolling', own: {...GAUGES, at: 'left'},
    draw: v => [
      box(-6, -48, 12, 96, 5, DARK), box(-4, 46 - 92 * v.trail, 8, 92 * v.trail, 3, PALE, {opacity: 0.75}),
      box(-4, 46 - 92 * v.level, 8, 92 * v.level, 3, v.color), v.number ? amount(v, 0, 38, 12 * v.big, 34, PALE) : null,
    ],
  },
  thermometer: {
    group: 'Bars and gauges', name: 'Thermometer', text: 'The number in the bulb, the level in the tube.',
    w: 24, h: 88, parts: ['numberSize'], needsFull: true, writes: 'rolling',
    own: {travel: 'spring', down: ['float'], up: ['float', 'glow'], at: 'left', colors: ['#e5344b', '#f2b01e', '#3f8fe0'], colorMode: 'steps', higher: 'neither'},
    draw: v => [
      box(-6, -44, 12, 72, 6, PALE, {stroke: DARK, 'stroke-width': 2}), box(-3, 24 - 64 * v.level, 6, 64 * v.level + 6, 3, v.color),
      ...[0, 1, 2, 3, 4].map(i => path(`M2 ${i * 12 - 36}H6`, {stroke: DARK})),
      circle(11, {fill: v.color, stroke: DARK, 'stroke-width': 2}, 0, 32), amount(v, 0, 32, 14 * v.big, 20 * Math.max(1, v.big), PALE),
    ],
  },
  cells: {
    group: 'Bars and gauges', name: 'Cell bar', text: 'A cell for each point, so a hit can be counted.',
    w: v => pieces(v, 20).more ? 97 : 86, h: 12, parts: [], needsFull: true, limit: 20, own: {...COUNTED, down: ['float', 'pieces'], at: 'bottom', colorMode: 'blend'},
    draw: v => {
      const {count, full, left, more} = pieces(v, 20), wide = 84 / count, start = more ? -47.5 : -42;
      return [
        box(start - 1, -6, 86, 12, 3, DARK),
        ...Array.from({length: count}, (_, i): Drawn => {
          const x = start + i * wide + 0.6, w = wide - 1.2;
          return group([box(x, -4.2, w, 8.4, 1.5, '#ffffff26'), left(i) ? box(x, -4.2, w * left(i), 8.4, 1.5, i >= full ? PALE : v.color) : null]);
        }),
        more ? words('+', 43, 0, 14, 14) : null,
      ];
    },
  },
  rising: {
    group: 'Bars and gauges', name: 'Rising bars', text: 'Like the signal of a phone: weak or strong at a glance.',
    w: 42, h: 30, parts: [], needsFull: true, own: {travel: 'count', down: ['float'], up: ['float', 'pop'], at: 'bottom right', colors: PALETTES['Sea'], colorMode: 'one'},
    draw: v => [
      box(-21, -15, 42, 30, 4, '#1d0d17c0'),
      ...[0, 1, 2, 3, 4].flatMap(i => {
        const x = i * 7.2 - 17.5, tall = 6 + i * 4, there = tall * clamp(v.level * 5 - i);
        return [box(x, 11 - tall, 5.6, tall, 1.2, '#ffffff30'), box(x, 11 - there, 5.6, there, 1.2, v.color)];
      }),
    ],
  },
  ring: {
    group: 'Bars and gauges', name: 'Ring', text: 'Empties clockwise around the number.',
    w: 36, h: 36, parts: ['numberSize'], needsFull: true, trails: true, writes: 'rolling', own: {...GAUGES, size: 1.1},
    draw: v => [
      circle(17, {fill: DARK}), arc(13.5, 1, '#ffffff30', 5), arc(13.5, v.trail, PALE, 5, 0.7), arc(13.5, v.level, v.color, 5),
      arc(17, v.part - 1, PALE, 2), amount(v, 0, 0, 15 * v.big, 21 * Math.max(1, v.big), PALE),
    ],
  },
  dial: {
    group: 'Bars and gauges', name: 'Needle dial', text: 'A needle swings from empty to full.',
    w: 46, h: 34, parts: [], needsFull: true, own: {travel: 'spring', down: ['float'], up: ['float'], at: 'bottom', colorMode: 'steps'},
    draw: v => [
      path('M-23 11A23 23 0 0 1 23 11V17H-23Z', {fill: PALE, stroke: DARK, 'stroke-width': 1.6}),
      ...[0, 0.5, 1].map((level, i) => path('M-17 11A17 17 0 0 1 17 11', {
        fill: 'none', stroke: v.shade(level), 'stroke-width': 6, pathLength: 3, 'stroke-dasharray': '1 9', 'stroke-dashoffset': -i,
      })),
      group([path('M-2 0L0-19L2 0Z', {fill: DARK}), circle(3.4, {fill: DARK})], {transform: `translate(0 11) rotate(${short(180 * clamp(v.part, 0, 1.06) - 90)})`}),
    ],
  },
  pie: {
    group: 'Bars and gauges', name: 'Pie', text: 'A slice is missing for what was lost.',
    w: 32, h: 32, parts: ['number', 'numberSize'], needsFull: true, trails: true, writes: 'rolling', own: {...GAUGES, size: 1.1},
    draw: v => [
      circle(16, {fill: DARK}), arc(7, v.trail, PALE, 14, 0.5), arc(7, v.level, v.color, 14),
      v.number ? amount(v, 0, 0, 16 * v.big, 26 * Math.max(1, v.big), PALE) : null,
    ],
  },
  liquid: {
    group: 'Bars and gauges', name: 'Filled shape', text: 'Liquid inside any shape: a heart, a drop, a gem.',
    w: v => onLiquid(v).w, h: v => onLiquid(v).h, parts: ['shape', 'number', 'numberSize', 'numberAt'], needsFull: true, trails: true, writes: 'rolling',
    own: {...GAUGES, shape: 'heart', colors: PALETTES['Blood'], down: ['float', 'crack']},
    draw: v => {
      const at = onLiquid(v), [x, y] = at.shape;
      return [
        group([
          {tag: 'clipPath', a: {id: `${v.id}in`}, kids: [path(FIGURES[v.shape].d, {transform: 'scale(1.35)', 'clip-rule': 'evenodd'})]},
          figure(v.shape, 0, 0, 1.35, '#1d0d17d0'),
          group([
            path(wave(40, mix(17, -17, v.trail), 20, v.n * 3), {fill: PALE, opacity: 0.6}),
            path(wave(40, mix(17, -18, v.level), 20, v.n * 3), {fill: v.color}),
          ], {'clip-path': `url(#${v.id}in)`}),
          figure(v.shape, 0, 0, 1.35, 'none', {stroke: PALE, 'stroke-width': 1.5}),
        ], {transform: `translate(${short(x)} ${short(y)})`}),
        v.number ? amount(v, at.number[0], at.number[1] - 0.5, at.size, at.room, PALE) : null,
      ];
    },
  },
  battery: {
    group: 'Bars and gauges', name: 'Battery', text: 'For energy, charges and machines.',
    w: 48, h: 22, parts: [], needsFull: true, own: {travel: 'count', down: ['float', 'flash'], up: ['float', 'lightning'], at: 'bottom', colorMode: 'steps'},
    draw: v => [
      box(-24, -11, 44, 22, 4, DARK, {stroke: PALE, 'stroke-width': 2}), box(20, -5, 4, 10, 1.5, PALE),
      ...[0, 1, 2, 3].map(i => box(i * 9.8 - 21, -8, 8.4 * clamp(v.level * 4 - i), 16, 1.5, v.color)),
    ],
  },
  balance: {
    group: 'Bars and gauges', name: 'Better or worse', text: 'Nothing while it is normal. Grows to the right above it and to the left below it.',
    w: 86, h: 16, parts: [], needsFull: true, own: {travel: 'spring', down: ['float'], up: ['float'], at: 'bottom'},
    draw: v => {
      const away = v.now - (v.normal ?? v.fullAt), part = clamp(away / v.full, -1, 1), by = Math.round(away);
      return [
        box(-43, -5, 86, 10, 5, DARK), box(part < 0 ? part * 41 : 0, -3.4, Math.abs(part) * 41, 6.8, 2, v.shade(part > 0 === (v.higher !== 'bad') ? 1 : 0)),
        path('M0-8V8', {stroke: PALE, 'stroke-width': 2}), by ? words((by > 0 ? '+' : '') + written(by), by < 0 ? 22 : -22, 0, 13, 36) : null,
      ];
    },
  },
  clip: {
    group: 'Bars and gauges', name: 'Sliding clip', text: 'The numbers are printed down the side and a clip slides along them.',
    w: v => clipWidth(v) + 7, h: 116, margin: 2, parts: [], needsFull: true, writes: 'rolling',
    own: {travel: 'count', down: ['float'], up: ['float'], at: 'left', colors: PALETTES['Blood'], colorMode: 'one'},
    draw: v => {
      const wide = clipWidth(v), left = -(wide + 7) / 2, y = short(50 - 100 * v.level);
      return [
        box(left + 3, -56, 16, 112, 3, '#fffdf9e8'),
        ...scale(v).map(n => words(written(n), left + 11, 50 - 100 * (n - v.emptyAt) / v.full, 8.5, 14, DARK, 'none')),
        path(`M${short(left + 6 + wide)} ${y}m0-8v16h${short(-wide)}l-5-8 5-8z`, {fill: v.color, stroke: DARK, 'stroke-width': 1.4}),
        amount(v, left + 5 + wide / 2, y, 13, wide - 2),
      ];
    },
  },
  fuse: {
    group: 'Bars and gauges', name: 'Burning fuse', text: 'The cord burns toward the bomb. Good for a countdown.',
    w: 90, h: 20, parts: [], needsFull: true, writes: 'rolling',
    own: {travel: 'count', down: ['shake'], up: ['float'], at: 'bottom', colors: ['#e9d3a5', '#e9d3a5', '#e9d3a5'], colorMode: 'one', higher: 'neither'},
    draw: v => {
      const X = (i: number) => i * 0.7 - 28, Y = (i: number) => Math.sin(i * 0.13) * 4.5, end = Math.round(98 * v.level);
      let cord = 'M-28 0';
      for (let i = 1; i <= end; i += 2) cord += `L${short(X(i))} ${short(Y(i))}`;
      const line = (color: string, width: number) => path(cord, {fill: 'none', stroke: color, 'stroke-width': width, 'stroke-linecap': 'round'});
      return [
        line(DARK, 6), line(v.color, 3), figure('burst', X(end), Y(end), 0.55, '#ffb02e'), figure('burst', X(end), Y(end), 0.28, PALE),
        circle(9, {fill: DARK, stroke: PALE, 'stroke-width': 1.2}, -35, 0), amount(v, -35, 0, 12, 17),
      ];
    },
  },
  hourglass: {
    group: 'Bars and gauges', name: 'Hourglass', text: 'The sand on top is what is left; the rest piles up below.',
    w: 28, h: 42, parts: [], needsFull: true, own: {travel: 'count', down: ['pop'], up: ['pop'], at: 'top right', colors: PALETTES['Fire'], colorMode: 'one'},
    draw: v => {
      const above = 17 * v.level, below = 17 * (1 - v.level);
      return [
        path('M-12-19H12L2 0L12 19H-12L-2 0Z', {fill: '#fffdf9c0', stroke: DARK, 'stroke-width': 1.8}),
        path(`M${short(-above * 0.56 - 1)} ${short(-above - 1)}H${short(above * 0.56 + 1)}L0 0Z`, {fill: v.color}),
        below > 0.3 ? path(`M-11 18.4H11L${short(11 - below * 0.45)} ${short(18.4 - below)}H${short(-11 + below * 0.45)}Z`, {fill: v.color}) : null,
        box(-14, -21, 28, 4, 1.5, DARK), box(-14, 17, 28, 4, 1.5, DARK),
      ];
    },
  },
  moon: {
    group: 'Bars and gauges', name: 'Moon phase', text: 'A full moon when it is full, then a thinner and thinner crescent.',
    w: 32, h: 32, parts: [], needsFull: true,
    own: {travel: 'count', down: ['float'], up: ['float', 'glow'], at: 'top right', size: 1.1, colors: ['#f6edc8', '#d9c9e8', '#8fa3d9'], colorMode: 'one'},
    draw: v => [
      {tag: 'clipPath', a: {id: `${v.id}moon`}, kids: [circle(14, {})]}, circle(16, {fill: DARK}),
      group([
        circle(14, {fill: v.color}), circle(3, {fill: '#00000022'}, -5, -4), circle(4, {fill: '#00000022'}, 4, 5), circle(14.6, {fill: '#33222e'}, 30 * v.level),
      ], {'clip-path': `url(#${v.id}moon)`}),
    ],
  },
  candle: {
    group: 'Bars and gauges', name: 'Melting candle', text: 'Burns down to a stub, and goes out at zero.',
    w: 28, h: 66, parts: [], needsFull: true,
    own: {travel: 'count', down: ['float'], up: ['float', 'fire'], at: 'bottom left', colors: ['#fbeed2', '#eccf9a', '#cf9a5b'], colorMode: 'one'},
    draw: v => {
      const y = 20 - 38 * v.level;
      return [
        path('M-13 28H13L9 33H-9Z', {fill: DARK}), box(-7, y, 14, 28 - y, 2.5, v.color),
        path(`M-7 ${short(y + 3)}Q-5 ${short(y + 13)} -3 ${short(y + 3)}Z`, {fill: '#ffffff70'}), path(`M0 ${short(y)}V${short(y - 4)}`, {stroke: DARK, 'stroke-width': 1.5}),
        v.n > 0.05 ? figure('flame', 0, y - 10, 0.55, '#ffb02e') : null, v.n > 0.05 ? figure('flame', 0, y - 8.5, 0.28, PALE) : null,
      ];
    },
  },
  plant: {
    group: 'Bars and gauges', name: 'Growing plant', text: 'More leaves with more points. A flower opens above full.',
    w: 38, h: 68, parts: [], needsFull: true,
    own: {travel: 'count', down: ['float', 'pieces'], up: ['float', 'pop'], at: 'bottom left', colors: ['#4fbf5f', '#b5b13a', '#9b6a35']},
    draw: v => {
      const tall = 8 + 38 * v.level;
      const leaves: Drawn[] = Array.from({length: 7}, (_, i) => v.level * 7 > i ? group([figure('leaf', 7, -3, 0.5 * clamp(v.level * 7 - i), v.color)],
        {transform: `translate(0 ${short(16 - tall * (i + 0.6) / 7.4)}) scale(${i % 2 ? -1 : 1} 1) rotate(20)`}) : null);
      return [
        path(`M0 20Q${short(Math.sin(v.level * 3) * 5)} ${short(20 - tall / 2)} 0 ${short(20 - tall)}`, {fill: 'none', stroke: '#2c6b3a', 'stroke-width': 2.6}),
        ...leaves, v.part > 1 ? figure('burst', 0, 20 - tall, 0.7, '#ff9ec0') : null, v.part > 1 ? circle(3, {fill: '#ffd23f'}, 0, 20 - tall) : null,
        path('M-11 19H11L8 32H-8Z', {fill: '#a8562f', stroke: DARK}),
      ];
    },
  },
};

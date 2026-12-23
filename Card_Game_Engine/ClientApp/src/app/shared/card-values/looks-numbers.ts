import {holdsNumber} from "./figures";
import {CardLook, GAUGES, HEIGHT, LookAt, NUMBERS, WIDTH, amount, edge, fit, long, seated} from "./look";
import {PALETTES, Place} from "./model";
import {DARK, Drawn, PALE, box, clamp, figure, group, path, short, words, written} from "./shapes";

const CORNERS: readonly Place[] = ['top left', 'top right', 'bottom left', 'bottom right'];

/** The size and width of the number or word of a look that grows with it. */
const inNumber = (v: LookAt) => fit(v.text, 27, 46, 11, 88);
const inPill = (v: LookAt) => fit(v.text, 16 * v.big, 28 * Math.max(1, v.big), 10.5 * Math.min(1, v.big), 66);
const inTab = (v: LookAt) => fit(v.text, 17, 34, 10.5, 82);
const inFlag = (v: LookAt) => fit(v.text, 16, 22, 10, 76);
/** On a small card these write bigger: they have no size of their own. */
const larger = (v: LookAt) => v.small ? 1.5 : 1;
const inCorners = (v: LookAt) => fit(v.text, 18 * larger(v), 24 * larger(v), 10.5 * larger(v), 62);
const pillWidth = (v: LookAt) => v.yes ? 10 + 16 * v.big : Math.max(42, 27 + long(v.text, inPill(v)));
const pillHeight = (v: LookAt) => Math.max(21, 5 + inPill(v));
const tabWidth = (v: LookAt) => v.yes ? 26 : Math.max(26, 9 + long(v.text, inTab(v)));
const flagWidth = (v: LookAt) => v.yes ? 24 : Math.max(24, 8 + long(v.text, inFlag(v)));

/** A choice or a yes: it has no level, so nothing grows with it. */
const isWord = (v: LookAt) => v.yes || /^\p{L}/u.test(v.text);

/** A word may be wider than its badge; a number stays inside it, unless it is made bigger than the badge. */
const onBadge = (v: LookAt) => (isWord(v) ? 48 : 28) * Math.max(1, v.big);
const onShape = (v: LookAt) => seated(v, holdsNumber(v.shape) ? 29 : 33, 18, onBadge(v));

/** "3/5", and the pill it is written on. */
const ofFull = (v: LookAt) => {
  const text = `${v.text}/${written(v.fullAt)}`, size = fit(text, 13, 40, 9.5, 84);
  return {text, size, w: Math.max(48, 10 + long(text, size))};
};

/** The folded corner: as big as its number needs, and more with every point. */
const folded = (v: LookAt) => {
  const more = larger(v), size = v.yes ? 15 * more : fit(v.text, 17 * more, 30 * more, 9.5 * more, 54), wide = v.yes ? size : long(v.text, size);
  const x = wide / 2 + 3.5, y = size / 2 + 3;
  return {
    size, wide, side: Math.min(96, wide + 0.9 * size + 8 + (isWord(v) ? 0 : 26 * v.level)),
    x: v.sideX < 0 ? x : WIDTH - x, y: v.sideY < 0 ? y : HEIGHT - y,
  };
};

const wordOf = (v: LookAt) => v.words[v.part > 1 ? 0 : v.level > 0.7 ? 1 : v.level > 0.35 ? 2 : v.level > 0 ? 3 : 4];
const inWord = (v: LookAt) => fit(wordOf(v), 12.5, 60, 9, 84);

/** A flap for each letter; a point shares one with the digit before it. */
const flaps = (v: LookAt) => {
  const letters = v.yes ? [''] : v.text.match(/.\.?/gu) ?? [''], w = Math.min(19, 90 / letters.length);
  return {letters, w, h: w * 1.45};
};

/** The flag: as long as its value, and its middle. */
const flagHeight = (v: LookAt) => 27 + (v.yes ? 4 : isWord(v) ? 16 : 34 * v.level);

// ---- the digital display: seven segments a digit, in a box of 12 by 22

const SEGMENTS: Record<string, [number, number, number, number]> = {
  a: [2, 0, 8, 2.4], b: [9.6, 2, 2.4, 8], c: [9.6, 12, 2.4, 8], d: [2, 19.6, 8, 2.4], e: [0, 12, 2.4, 8], f: [0, 2, 2.4, 8], g: [2, 9.8, 8, 2.4],
};
const LIT: Record<string, string> = {
  0: 'abcdef', 1: 'bc', 2: 'abged', 3: 'abgcd', 4: 'fgbc', 5: 'afgcd', 6: 'afgedc', 7: 'abc', 8: 'abcdefg', 9: 'abcdfg', '−': 'g', ' ': '',
};
/** Its signs with where each starts, and how wide all of them are; a point and a K take less than a digit. */
const digital = (v: LookAt) => {
  let at = 0;
  const signs = [...v.text.padStart(2)].map(sign => {
    const x = at;
    at += sign in LIT ? 15 : sign === '.' ? 4.5 : 11;
    return {sign, x};
  });
  return {signs, wide: at - 3};
};

export const NUMBER_LOOKS: Record<string, CardLook> = {
  number: {
    group: 'Numbers and badges', name: 'Plain number', text: 'Only the number, with an outline so it reads on any picture.',
    w: v => v.yes ? 26 : 5 + long(v.text, inNumber(v)), h: 24, parts: [], writes: 'rolling', own: {...NUMBERS, size: 1.2},
    draw: v => [amount(v, 0, 0, inNumber(v), 90, v.color)],
  },
  badge: {
    group: 'Numbers and badges', name: 'Badge', text: 'The classic: any shape behind the number.',
    w: v => onShape(v).w, h: v => onShape(v).h, parts: ['shape', 'numberSize', 'numberAt'], writes: 'rolling',
    own: {...NUMBERS, size: 1.15, shape: 'drop', colors: PALETTES['Blood'], colorMode: 'one'},
    draw: v => {
      const at = onShape(v);
      return [figure(v.shape, ...at.shape, 1.15, v.color, edge(v.shape, 1.6)), amount(v, ...at.number, at.size, at.room)];
    },
  },
  pill: {
    group: 'Numbers and badges', name: 'Icon and number', text: 'Side by side in a dark pill.',
    w: pillWidth, h: pillHeight, parts: ['icon', 'numberSize'], writes: 'rolling',
    own: {...NUMBERS, at: 'bottom', icon: 'sword', colors: PALETTES['Fire'], colorMode: 'one'},
    draw: v => {
      const w = pillWidth(v), h = pillHeight(v);
      return [
        box(-w / 2, -h / 2, w, h, h / 2, '#1d0d17d0'),
        ...v.yes ? [amount(v, 0, 0, 16 * v.big, 90, v.color)] : [figure(v.icon, 12 - w / 2, 0, 0.66, v.color), amount(v, 8, 0, inPill(v), 90)],
      ];
    },
  },
  fraction: {
    group: 'Numbers and badges', name: 'Current of full', text: 'What is left and what full is, on a bar: 3/5.',
    w: v => ofFull(v).w, h: 20, parts: [], needsFull: true, trails: true, writes: 'fixed', own: {...GAUGES, at: 'bottom'},
    draw: v => {
      const {text, size, w} = ofFull(v);
      return [
        box(-w / 2, -10, w, 20, 5, DARK), box(2 - w / 2, -8, (w - 4) * v.trail, 16, 3, PALE, {opacity: 0.75}),
        box(2 - w / 2, -8, (w - 4) * v.level, 16, 3, v.color), words(text, 0, 0, size, 90, v.tint),
      ];
    },
  },
  tab: {
    group: 'Numbers and badges', name: 'Edge tab', text: 'Grows out of the edge of the card: still read in an overlapped hand.',
    w: tabWidth, h: 22, margin: 0, parts: [], writes: 'rolling', own: {...NUMBERS, at: 'left', colors: PALETTES['Sea'], colorMode: 'one'},
    draw: v => {
      const w = tabWidth(v);
      return [
        box(-w / 2 - (v.sideX < 0 ? 9 : 0), -11 - (v.sideY < 0 ? 9 : 0), w + (v.sideX ? 9 : 0), 22 + (v.sideY ? 9 : 0), 7, v.color,
          {stroke: PALE, 'stroke-width': 1.6}),
        amount(v, 0, 0, inTab(v), 90),
      ];
    },
  },
  fold: {
    group: 'Numbers and badges', name: 'Folded corner', text: 'A corner of the card, folded over. It gets bigger with the value.',
    w: 0, h: 0, whole: true, places: CORNERS, middle: v => ({x: folded(v).x, y: folded(v).y, w: folded(v).wide, h: folded(v).size}),
    parts: [], writes: 'rolling', grows: true, own: {...NUMBERS, at: 'top right', colors: PALETTES['Sea'], colorMode: 'one'},
    draw: v => {
      const {x, y, size, side} = folded(v), left = v.sideX < 0 ? 0 : WIDTH, top = v.sideY < 0 ? 0 : short(HEIGHT);
      return [
        path(`M${left} ${top}H${short(left ? left - side : side)}L${left} ${short(top ? top - side : side)}Z`, {fill: v.color, stroke: PALE, 'stroke-width': 1.6}),
        amount(v, x, y, size, 60),
      ];
    },
  },
  flag: {
    group: 'Numbers and badges', name: 'Hanging flag', text: 'A ribbon from the edge. It gets shorter as the value drops.',
    w: flagWidth, h: flagHeight, margin: 0, parts: ['icon'], writes: 'rolling', grows: true,
    own: {...NUMBERS, at: 'top left', x: 5, icon: 'crown', colors: PALETTES['Blood'], colorMode: 'one'},
    draw: v => {
      // From the top edge down, or from the bottom edge up
      const way = v.sideY > 0 ? -1 : 1, w = flagWidth(v) / 2 - 1, end = flagHeight(v) / 2 - 1;
      return [
        path(`M${short(-w)} ${short(-(end + 3) * way)}H${short(w)}V${short(end * way)}L0 ${short((end - 7) * way)}L${short(-w)} ${short(end * way)}Z`,
          {fill: v.color, stroke: PALE, 'stroke-width': 1.6}),
        amount(v, 0, (12 - end) * way, v.yes ? 16 : inFlag(v), 80),
        !v.yes && v.level > 0.45 ? figure(v.icon, 0, (28 - end) * way, 0.42, PALE) : null,
      ];
    },
  },
  corners: {
    group: 'Numbers and badges', name: 'Playing card corners', text: 'Number over an icon in two opposite corners, like a real card.',
    w: 0, h: 0, whole: true, parts: ['icon'], writes: 'rolling', own: {...NUMBERS, icon: 'heart', colors: PALETTES['Blood'], colorMode: 'one'},
    draw: v => {
      const more = larger(v), size = inCorners(v), side = 19 * more, top = v.yes ? 0 : size;
      const w = v.yes ? side : Math.max(side, 5 + long(v.text, size)), x = 3 + w / 2;
      return [0, 180].map(turn => group([
        box(3, 4, w, top + side, 4, PALE, {opacity: 0.93}), v.yes ? null : amount(v, x, 6 + size / 2, size, 64, v.color, 'none'),
        figure(v.icon, x, 4 + top + side / 2, 0.55 * more, v.color),
      ], {transform: `rotate(${turn} ${WIDTH / 2} ${short(HEIGHT / 2)})`}));
    },
  },
  word: {
    group: 'Numbers and badges', name: 'A word', text: 'No number at all: the card says how it is doing, in your own words.',
    w: v => Math.max(40, 12 + long(wordOf(v), inWord(v))), h: 18, parts: ['words'], needsFull: true,
    own: {travel: 'count', down: ['float', 'shake'], up: ['float', 'pop'], at: 'bottom', size: 1.1},
    draw: v => {
      const w = Math.max(40, 12 + long(wordOf(v), inWord(v)));
      return [box(-w / 2, -9, w, 18, 9, v.color, {stroke: PALE, 'stroke-width': 1.4}), words(wordOf(v), 0, 0, inWord(v), 90)];
    },
  },
  flap: {
    group: 'Numbers and badges', name: 'Flap clock', text: 'The board of an old station: a flap for each digit.',
    w: v => flaps(v).letters.length * flaps(v).w, h: v => flaps(v).h, parts: [], writes: 'fixed',
    own: {travel: 'count', down: ['float', 'turn'], up: ['float', 'turn'], at: 'bottom', size: 1.2, colors: PALETTES['Mono'], colorMode: 'one'},
    draw: v => {
      const {letters, w, h} = flaps(v);
      return letters.map((letter, i) => {
        const x = (i - (letters.length - 1) / 2) * w, side = w - 1.4;
        return group([
          box(x - side / 2, -h / 2, side, h, 2.5, '#2b2b33', {stroke: '#8f8f9b', 'stroke-width': 1}), box(x - side / 2 + 0.5, 0.5 - h / 2, side - 1, h / 2 - 0.5, 2, '#4c4c58'),
          v.yes ? amount(v, x, 0, w * 0.9, w, v.color) : words(letter.toUpperCase(), x, 0, w * 1.05, w * 0.72 * letter.length, v.color, 'none'),
          path(`M${short(x - side / 2)} 0H${short(x + side / 2)}`, {stroke: '#17171c', 'stroke-width': 0.8}),
        ]);
      });
    },
  },
  digital: {
    group: 'Numbers and badges', name: 'Digital display', text: 'Lit segments; the ones that are off stay faintly seen.',
    w: v => digital(v).wide + 9, h: 30, parts: [], writes: 'fixed', digits: true,
    own: {travel: 'count', down: ['float', 'glitch'], up: ['float', 'flash'], at: 'bottom', colors: ['#8dff6a', '#ffd23f', '#ff5a4a'], colorMode: 'steps'},
    draw: v => {
      const {signs, wide} = digital(v);
      return [
        box(-wide / 2 - 4.5, -15, wide + 9, 30, 3, '#10191a', {stroke: '#51605f', 'stroke-width': 1.5}),
        ...signs.map(({sign, x}): Drawn => sign in LIT
          ? group(Object.entries(SEGMENTS).map(([name, at]) => box(...at, 1, LIT[sign].includes(name) ? v.color : '#ffffff14')), {transform: `translate(${short(x - wide / 2)} -11)`})
          : sign === '.' ? box(x - wide / 2 - 0.8, 8.4, 2.6, 2.6, 1, v.color) : words(sign, x - wide / 2 + 4, 4, 15, 20, v.color, '#10191a')),
      ];
    },
  },
  giant: {
    group: 'Numbers and badges', name: 'Giant watermark', text: 'The number fills the card, half see-through over the picture.',
    w: 0, h: 0, whole: true, middle: () => ({x: WIDTH / 2, y: HEIGHT / 2, w: 70, h: 80}), parts: ['strength'], strengthName: 'Strength', writes: 'rolling',
    own: {...NUMBERS, mark: false, colors: PALETTES['Mono'], colorMode: 'one'},
    draw: v => [group([amount(v, WIDTH / 2, HEIGHT / 2, v.yes ? 84 : 102, 84, v.color)], {opacity: short(clamp(0.55 * v.strength))})],
  },
};

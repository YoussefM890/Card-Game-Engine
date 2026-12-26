import {FIGURES} from "./figures";

/*
 * What a drawing is made of: plain descriptions of SVG elements, and one function that puts them on the page. Only the
 * tags and attributes written in this folder are ever used, and words go in as text, so nothing in someone else's game
 * file (a name, a color, a choice) can put anything else on the page.
 */

export interface Shape {
  tag: 'path' | 'rect' | 'circle' | 'ellipse' | 'g' | 'text' | 'clipPath';
  a: Record<string, string | number | null | undefined>;
  kids?: Drawn[];
  text?: string;
}

/** A part that is not there now is null, so the parts after it keep their elements. */
export type Drawn = Shape | null;

const SVG = 'http://www.w3.org/2000/svg';
const given = new WeakMap<Element, Record<string, string>>();
/** The very shape an element shows: one that is given again as it was (a value that stands still) costs nothing. */
const shown = new WeakMap<Element, Shape>();

/** Draws these shapes in an element: the elements that are there are kept and only what changed is set. */
export function drawShapes(parent: Element, shapes: Drawn[]) {
  shapes.forEach((shape, i) => {
    const tag = shape?.tag ?? 'g';
    let el = parent.childNodes[i] as Element | undefined;
    if (!el || el.tagName !== tag) {
      const made = document.createElementNS(SVG, tag);
      if (el) parent.replaceChild(made, el); else parent.appendChild(made);
      el = made;
    }
    if (shape && shown.get(el) === shape) return;
    if (shape) shown.set(el, shape); else shown.delete(el);
    const was = given.get(el) ?? {};
    const now: Record<string, string> = {};
    for (const name in shape?.a) {
      const value = shape.a[name];
      if (value === null || value === undefined) continue;
      now[name] = String(value);
      if (was[name] !== now[name]) el.setAttribute(name, now[name]);
    }
    for (const name in was) if (!(name in now)) el.removeAttribute(name);
    given.set(el, now);
    if (shape?.tag === 'text') {
      if (el.textContent !== shape.text) el.textContent = shape.text ?? '';
    } else {
      drawShapes(el, shape?.kids ?? []);
    }
  });
  while (parent.childNodes.length > shapes.length) parent.removeChild(parent.lastChild!);
}

export const DARK = '#1d0d17';
export const PALE = '#fffdf9';

export const clamp = (v: number, a = 0, b = 1) => Math.max(a, Math.min(b, v));
export const mix = (a: number, b: number, p: number) => a + (b - a) * p;
export const settle = (p: number) => 1 - (1 - p) ** 3;
export const bump = (p: number) => Math.sin(p * Math.PI);
/** The same "random" number every time for a place, so a drawing doesn't flicker. */
export const chance = (i: number) => {
  const v = Math.sin(i * 127.1 + 11.7) * 43758.5;
  return v - Math.floor(v);
};
export const short = (v: number) => +v.toFixed(2);

const parts = (color: string) => [1, 3, 5].map(i => parseInt(color.slice(i, i + 2), 16));

export function blend(a: string, b: string, p: number): string {
  const from = parts(a), to = parts(b);
  return '#' + from.map((v, i) => Math.round(mix(v, to[i], p)).toString(16).padStart(2, '0')).join('');
}

type Look = Record<string, string | number | null | undefined>;

export const figure = (id: string, x: number, y: number, size: number, fill: string, more: Look = {}): Shape => ({
  tag: 'path', a: {
    d: FIGURES[id].d, transform: `translate(${short(x)} ${short(y)}) scale(${short(size)})`, fill, 'fill-rule': 'evenodd', ...more,
  },
});

export const box = (x: number, y: number, w: number, h: number, r: number, fill: string, more: Look = {}): Shape =>
  ({tag: 'rect', a: {x: short(x), y: short(y), width: short(Math.max(0, w)), height: short(Math.max(0, h)), rx: r, fill, ...more}});

export const path = (d: string, more: Look): Shape => ({tag: 'path', a: {d, ...more}});

export const circle = (r: number, more: Look, x = 0, y = 0): Shape =>
  ({tag: 'circle', a: {cx: short(x), cy: short(y), r: short(Math.max(0, r)), ...more}});

export const group = (kids: Drawn[], more: Look = {}): Shape => ({tag: 'g', a: more, kids});

/** A word or a number with an outline, so it reads on any picture. It gets smaller when it is longer than its room. */
export function words(text: string, x: number, y: number, size: number, room: number, fill = PALE, edge = DARK, opacity = 1): Shape {
  const s = Math.max(5, Math.min(size, room / (Math.max(1, text.length) * 0.6)));
  return {
    tag: 'text', text, a: {
      x: short(x), y: short(y + s * 0.34), 'font-size': short(s), fill, stroke: edge, 'stroke-width': short(s * 0.2),
      'paint-order': 'stroke', 'stroke-linejoin': 'round',
      opacity: opacity < 1 ? short(clamp(opacity)) : null,
    },
  };
}

/** Part of a ring from the top, clockwise. */
export const arc = (r: number, part: number, color: string, width: number, opacity = 1): Drawn => part <= 0 ? null : {
  tag: 'circle', a: {
    r, fill: 'none', stroke: color, 'stroke-width': width, opacity: opacity < 1 ? opacity : null, pathLength: 100,
    'stroke-dasharray': `${short(clamp(part) * 100)} 200`, transform: 'rotate(-90)',
  },
};

/**
 * A number as it is written on a card: whole up to 9999, then 12.5K, 3.4M, 2.1B, so it is never longer than five
 * characters and a minus.
 */
export function written(n: number): string {
  const size = Math.abs(Math.round(n));
  const minus = n < 0 && size ? '−' : '';
  if (size < 10000) return minus + size;
  for (const [unit, letter] of [[1e9, 'B'], [1e6, 'M'], [1e3, 'K']] as const) {
    if (size < unit) continue;
    const some = size / unit;
    // Cut, never rounded up: 9,999,999 is not 10M yet
    return minus + (some < 100 ? Math.floor(some * 10) / 10 : Math.floor(some)) + letter;
  }
  return minus + size;
}

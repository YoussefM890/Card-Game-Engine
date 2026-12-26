/* v0.59: what the effects are drawn with. Each picture is drawn once, then only moved, turned, scaled and faded. */

/** The same for the same picture, different for the next one. */
export const chance = (n: number) => { const v = Math.sin(n * 127.1 + 11.7) * 43758.5453; return v - Math.floor(v); };

/**
 * Puts pictures in the layer and moves them; each goes away when it is done. (A movement that adds itself to another one
 * (composite: add) is worked out by the page, not by the graphics card, and then comes late: none here does.)
 */
export class Drawing {
  /** `later`: so many ms before it begins (several effects of one step touch in the same moment). */
  readonly runs: Animation[] = [];

  constructor(private layer: HTMLElement, private slower: number, private later = 0) {
  }

  /** A picture with its middle at a point; it is there from `at` for so long. */
  put(html: string, x: number, y: number, width: number, height: number, frames: Keyframe[], at: number, ms: number, easing = 'linear', over = 3): HTMLElement {
    const el = document.createElement('div');
    el.className = 'effect';
    Object.assign(el.style, {
      position: 'absolute', left: `${x - width / 2}px`, top: `${y - height / 2}px`, width: `${width}px`, height: `${height}px`, opacity: '0', pointerEvents: 'none', zIndex: `${300 + over}`,
    } as Partial<CSSStyleDeclaration>);
    el.innerHTML = html;
    this.layer.append(el);
    const run = this.move(el, frames, at, ms, easing);
    run.finished.then(() => el.remove(), () => el.remove());
    return el;
  }

  move(el: HTMLElement, frames: Keyframe[], at: number, ms: number, easing = 'linear'): Animation {
    const run = el.animate(frames, {delay: at * this.slower + this.later, duration: ms * this.slower, easing});
    this.runs.push(run);
    return run;
  }
}

export const svg = (inside: string, box = '-50 -50 100 100') => `<svg viewBox="${box}" style="position:absolute;inset:0;width:100%;height:100%;overflow:visible" aria-hidden="true">${inside}</svg>`;
/** Around every bright picture, so that it is seen on a white card as well as on a dark table. */
const EDGE = 'rgba(16, 9, 34, .78)';
export const soft = (color: string, strong = .85) => `<div style="position:absolute;inset:0;border-radius:50%;background:radial-gradient(closest-side, color-mix(in srgb, ${color} ${strong * 100}%, white 12%), color-mix(in srgb, ${color} 55%, transparent) 45%, transparent)"></div>`;
/** A star with many points, as in a comic: a bright one inside a colored one. */
export const star = (color: string, points = 9) => {
  const ring = (long: number, short: number) => Array.from({length: points * 2}, (_, i) => {
    const r = i % 2 ? short : long * (.78 + chance(i + points) * .22), a = i * Math.PI / points;
    return `${(Math.cos(a) * r).toFixed(1)},${(Math.sin(a) * r).toFixed(1)}`;
  }).join(' ');
  return svg(`<polygon points="${ring(49, 21)}" fill="${color}" stroke="${EDGE}" stroke-width="4" stroke-linejoin="round" paint-order="stroke"/><polygon points="${ring(25, 10)}" fill="#fff"/>`);
};
export const ring = (color: string, thick = 7) => svg(`<circle r="${46 - thick / 2}" fill="none" stroke="${color}" stroke-width="${thick}"/>`);
export const shield = (color: string) => svg(`<path d="M0 -46 L38 -32 V4 C38 28 20 40 0 48 C-20 40 -38 28 -38 4 V-32 Z" fill="${color}" fill-opacity=".34" stroke="#fff" stroke-width="5" stroke-linejoin="round"/><path d="M0 -34 L27 -24 V3 C27 20 14 30 0 36 Z" fill="#fff" fill-opacity=".28"/>`);
export const cross = (color: string) => svg(`<path d="M-30 -30 L30 30 M30 -30 L-30 30" stroke="#fff" stroke-width="22" stroke-linecap="round"/><path d="M-30 -30 L30 30 M30 -30 L-30 30" stroke="${color}" stroke-width="13" stroke-linecap="round"/>`);
export const plus = (color: string) => svg(`<path d="M0 -34 V34 M-34 0 H34" stroke="${EDGE}" stroke-width="31" stroke-linecap="round"/><path d="M0 -34 V34 M-34 0 H34" stroke="${color}" stroke-width="22" stroke-linecap="round"/><path d="M0 -30 V30 M-30 0 H30" stroke="#fff" stroke-opacity=".55" stroke-width="7" stroke-linecap="round"/>`);


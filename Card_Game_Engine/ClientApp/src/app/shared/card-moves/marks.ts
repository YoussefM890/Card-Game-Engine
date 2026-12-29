import type {Room} from './moves';
import type {Dark} from './near';
import type {Spot} from './path';
import {MOVE_MS} from './timing';

/** A card that slams down: a ring runs out from it over the table. */
export function impact(layer: HTMLElement, x: number, y: number, width: number, delay: number, slower: number): Animation {
  const ring = document.createElement('div');
  const size = width * 1.5;
  Object.assign(ring.style, {
    position: 'absolute', left: `${x - size / 2}px`, top: `${y - size * .62}px`, width: `${size}px`, height: `${size * 1.24}px`, borderRadius: '22%', opacity: '0',
    border: `${Math.max(2, width * .05)}px solid rgba(255,255,255,.85)`, boxSizing: 'border-box',
  } as Partial<CSSStyleDeclaration>);
  layer.append(ring);
  const run = ring.animate([{transform: 'scale(.62)', opacity: .9}, {transform: 'scale(1.35)', opacity: 0}], {duration: 380 * slower, delay, easing: 'ease-out', fill: 'none'});
  run.finished.then(() => ring.remove(), () => ring.remove());
  return run;
}

/** The table goes dark behind cards that are held up before the eyes (over those that lie there, under those in the air). */
export function darken(layer: HTMLElement, room: Room, dark: Dark, slower: number, radius = ''): Animation {
  const el = document.createElement('div'), all = dark.ends - dark.from;
  Object.assign(el.style, {
    position: 'absolute', left: `${room.x}px`, top: `${room.y}px`, width: `${room.width}px`, height: `${room.height}px`, borderRadius: radius, opacity: '0', zIndex: '150',
    background: 'radial-gradient(ellipse at 50% 46%, rgba(8, 6, 26, .42), rgba(4, 3, 14, .84))',
  } as Partial<CSSStyleDeclaration>);
  layer.append(el);
  const at = (ms: number) => Math.min(1, (ms - dark.from) / all);
  const run = el.animate([{opacity: 0}, {opacity: 1, offset: at(dark.full)}, {opacity: 1, offset: at(dark.until)}, {opacity: 0}], {duration: all * slower, delay: dark.from * slower});
  run.finished.then(() => el.remove(), () => el.remove());
  return run;
}

/** v0.59: the same dark, until it is lifted: behind cards that stay before the eyes until something is done with them. */
export function dim(layer: HTMLElement, room: Room, ms: number, radius = ''): { el: HTMLElement, lift(ms: number): Animation } {
  const el = document.createElement('div');
  Object.assign(el.style, {
    position: 'absolute', left: `${room.x}px`, top: `${room.y}px`, width: `${room.width}px`, height: `${room.height}px`, borderRadius: radius, zIndex: '150',
    background: 'radial-gradient(ellipse at 50% 46%, rgba(8, 6, 26, .42), rgba(4, 3, 14, .84))',
  } as Partial<CSSStyleDeclaration>);
  layer.append(el);
  el.animate([{opacity: 0}, {opacity: 1}], {duration: ms, easing: 'ease-out'});
  return {el, lift: time => {
    const run = el.animate([{opacity: getComputedStyle(el).opacity}, {opacity: 0}], {duration: time, fill: 'forwards'});
    run.finished.then(() => el.remove(), () => el.remove());
    return run;
  }};
}

/** How long a card that is there at once lights up (v0.61, the animation Glow). Nothing waits for it. */
export const GLOW_MS = 700;

/** v0.61: a card that is there at once lights up for a moment, so one sees which one it is. It is the card itself: the light goes where it goes. */
export function glow(el: HTMLElement, width: number, slower: number): Animation {
  const light = (part: number) => `brightness(${1 + .22 * part}) drop-shadow(0 0 ${Math.max(5, width * .11) * part}px rgba(255, 233, 150, ${part})) drop-shadow(0 0 ${Math.max(2, width * .03) * part}px rgba(255, 246, 214, ${part}))`;
  return el.animate([{filter: light(0)}, {filter: light(1), offset: .2}, {filter: light(1), offset: .45}, {filter: light(0)}], {duration: GLOW_MS * slower, easing: 'ease-in-out'});
}

/**
 * v0.61: a card that is there at once is seen gliding there, at an even speed (small tables; a game has namespace/glides.ts:
 * there a card goes on without a stop when its next step comes).
 */
export function glide(el: HTMLElement, from: Spot, to: Spot, ms: number): Animation {
  return el.animate([{translate: `${from.x - to.x}px ${from.y - to.y}px`, rotate: `${from.rotate}deg`}, {translate: '0 0', rotate: `${to.rotate}deg`}], {duration: ms, easing: 'linear'});
}

/** Something on the table gets a push (the table around a slam, a card that is refused): left and right, dying away. */
export function shake(el: HTMLElement, px: number, delay = 0, ms = 340): Animation {
  return el.animate([0, -1, 1, -.7, .6, -.3, 0].map(x => ({translate: `${x * px}px 0`})), {duration: ms, delay, easing: 'linear', composite: 'add'});
}

/** A player looked at this card: it lifts towards them, an eye on it, and lies down again. Its face is never drawn. */
export function peekMark(layer: HTMLElement, x: number, y: number, width: number, slower: number): Animation {
  const eye = document.createElement('div');
  const size = Math.max(18, width * .5);
  Object.assign(eye.style, {
    position: 'absolute', left: `${x - size / 2}px`, top: `${y - size / 2}px`, width: `${size}px`, height: `${size}px`, borderRadius: '50%', opacity: '0', zIndex: '900',
    background: 'rgba(12, 14, 28, .82)', display: 'grid', placeItems: 'center',
  } as Partial<CSSStyleDeclaration>);
  eye.innerHTML = '<svg viewBox="0 0 24 24" width="68%" height="68%" aria-hidden="true"><path d="M2 12c2.6-4.4 6-6.6 10-6.6S19.4 7.600 22 12c-2.600 4.400-6 6.600-10 6.600S4.600 16.400 2 12z" fill="#fff"/><circle cx="12" cy="12" r="3.700" fill="#161a33"/></svg>';
  layer.append(eye);
  const run = eye.animate([{opacity: 0, transform: 'scale(.5)'}, {opacity: 1, transform: 'none', offset: .22}, {opacity: 1, transform: 'none', offset: .74}, {opacity: 0, transform: 'scale(.6)'}],
    {duration: MOVE_MS.peek * slower, easing: 'ease-out', fill: 'both'});
  run.finished.then(() => eye.remove(), () => eye.remove());
  return run;
}

/** The peeked card itself: up and leaning a little, then back. */
export function peekLift(el: HTMLElement, width: number, slower: number): Animation {
  const up = {translate: `0 ${-Math.max(8, width * .16)}px`, rotate: '5deg'};
  const down = {translate: '0 0', rotate: '0deg'};
  return el.animate([{...down, easing: 'ease-out'}, {...up, offset: .27}, {...up, offset: .73, easing: 'ease-in-out'}, down], {duration: MOVE_MS.peek * slower});
}

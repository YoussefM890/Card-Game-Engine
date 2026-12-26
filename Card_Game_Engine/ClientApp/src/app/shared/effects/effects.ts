import {EFFECT_COLORS, EffectName} from './library';
import {chance, cross, Drawing, plus, ring, shield, soft, star, svg} from './pictures';
import {Ends, WORDS_MS, timesOf} from './timing';

/*
 * v0.59: what a step looks like that hits, heals or points at something. Every effect only moves, turns, scales and fades a
 * few small pictures over the table (transform and opacity: the graphics card does it by itself, however busy the page is).
 * Nothing here knows about games: it gets places on the page and gives back when it touches them.
 */

/** Something on the table: a card, a cell, a player's plate. */
export interface Place {
  x: number;
  y: number;
  width: number;
  height: number;
  rotate?: number;
  /** What is there: it is knocked back by a hit. */
  el?: HTMLElement;
}

export interface EffectLook {
  /** The main color, and the light inside it. */
  color?: string;
  ends?: Ends;
  /** Words at the contact, one for each target. */
  texts?: (string | null | undefined)[];
  /** 1 = as long as timing.ts says. */
  slower?: number;
  /** So many ms before it begins: several effects of one step touch in the same moment. */
  later?: number;
}

/** What an effect is drawn on. */
export interface Stage {
  /** Over the whole page, from its top left corner. */
  layer: HTMLElement;
  /** Everything a screen shake moves. */
  screen: HTMLElement | null;
  /** How big the layer is where that isn't the whole window (a small table in the builder): words stay inside. */
  room?: { width: number, height: number };
  /** The thing at a place as a picture of its own in the layer (the real one is unseen until `back`), or null: it stays where it is. */
  take(place: Place): { el: HTMLElement, back(): void } | null;
}

/** What was set off, and when it touches and is over (ms from now). */
export interface Played {
  /** Where the card that strikes is when it touches: what hits it in that moment, hits it there. */
  meets?: Place;
  runs: Animation[];
  contact: number;
  over: number;
}

export function playEffect(name: EffectName, stage: Stage, from: Place | null, targets: Place[], look: EffectLook = {}): Played {
  const ends = look.ends ?? 'hits', {contact, over} = timesOf(name, ends), slower = look.slower ?? 1, later = look.later ?? 0;
  const draw = new Drawing(stage.layer, slower, later), color = look.color ?? EFFECT_COLORS[name], way: Way = {stage, draw, targets, color, contact, over, ends};
  let meets: Place | undefined;
  if (name === 'attack') meets = from ? attack(way, from) : void hit(way);
  else if (name === 'projectile') from ? projectile(way, from) : hit(way);
  else if (name === 'arrow') { if (from) targets.forEach(to => arrow(way, from, to)); else targets.forEach(to => pulse(way, to)); }
  else if (name === 'hit') hit(way);
  else if (name === 'area') area(way, from ?? middleOf(targets));
  else if (name === 'heal') targets.forEach((to, i) => heal(way, to, i));
  else if (name === 'pulse') targets.forEach(to => pulse(way, to));
  else if (name === 'screen_shake' && stage.screen) draw.move(stage.screen, SHAKE.map(([x, y]) => ({translate: `${x}px ${y}px`})), 0, over);
  targets.forEach((to, i) => { const text = look.texts?.[i]; if (text) words(way, to, text); });
  return {meets, runs: draw.runs, contact: contact * slower + later, over: over * slower + later};
}

interface Way {
  stage: Stage;
  draw: Drawing;
  targets: Place[];
  color: string;
  contact: number;
  over: number;
  ends: Ends;
}

const SHAKE = [[0, 0], [-9, 3], [8, -4], [-6, -2], [5, 3], [-3, 1], [2, -1], [0, 0]];
const middleOf = (places: Place[]): Place => ({
  x: places.reduce((sum, p) => sum + p.x, 0) / Math.max(places.length, 1), y: places.reduce((sum, p) => sum + p.y, 0) / Math.max(places.length, 1),
  width: places[0]?.width ?? 60, height: places[0]?.height ?? 80,
});
/** So many small bits at each target; with many targets there is enough to see already. */
const few = (targets: Place[], usual: number) => targets.length > 6 ? 2 : usual;
const turnTo = (from: Place, to: { x: number, y: number }) => Math.atan2(to.y - from.y, to.x - from.x);

// ---- what several effects share

/** The moment something is struck: a star, a ring, bits that fly off, and the thing itself is knocked away. */
function struck({draw, color, contact, targets}: Way, to: Place, from: { x: number, y: number } | null, nth = 0, force = 1) {
  const size = Math.min(to.width, to.height) * 1.15, turn = Math.round(chance(nth + 3) * 40);
  draw.put(star(color), to.x, to.y, size, size, [
    {transform: `rotate(${turn}deg) scale(.3)`, opacity: 1, easing: 'cubic-bezier(.1,.8,.3,1)'}, {transform: `rotate(${turn + 14}deg) scale(1.08)`, opacity: 1, offset: .35}, {transform: `rotate(${turn + 20}deg) scale(1.16)`, opacity: 0}], contact, 330, 'linear', 5);
  draw.put(ring(color), to.x, to.y, size * 1.7, size * 1.7, [{transform: 'scale(.35)', opacity: .9}, {transform: 'scale(1)', opacity: 0}], contact, 380, 'ease-out', 4);
  const away = from ? turnTo(from as Place, to) : -Math.PI / 2;
  for (let i = 0; i < few(targets, 5); i++) {
    const a = away + (chance(nth * 7 + i) - .5) * 2.6, far = size * (.7 + chance(i + nth) * .5), bit = size * .13;
    draw.put(`<div style="position:absolute;inset:0;border-radius:30%;background:${i % 2 ? '#fff' : color}"></div>`, to.x, to.y, bit, bit,
      [{transform: 'translate(0,0) scale(1)', opacity: 1}, {transform: `translate(${(Math.cos(a) * far).toFixed(1)}px, ${(Math.sin(a) * far + size * .2).toFixed(1)}px) rotate(200deg) scale(.4)`, opacity: 0}], contact, 430, 'cubic-bezier(.1,.7,.4,1)', 5);
  }
  if (!to.el) return;
  const push = Math.max(5, to.width * .13) * force, x = Math.cos(away) * push, y = Math.sin(away) * push;
  draw.move(to.el, [0, 1, -.42, .22, -.1, 0].map(f => ({translate: `${(x * f).toFixed(1)}px ${(y * f).toFixed(1)}px`})), contact, 360, 'ease-out');
}

/** Words that pop up over a target at the contact and stay long enough to be read. */
function words({stage, draw, color, contact, over}: Way, to: Place, text: string) {
  // (not much wider than the card: beside it lies another one)
  const size = Math.max(11, Math.min(26, to.width * .26, to.width * 1.15 / (text.length * .56 + 1.1))), wide = Math.max(text.length * size * .6 + size * 1.2, size * 3);
  const html = `<div style="position:absolute;inset:0;display:grid;place-items:center;border-radius:${size}px;background:rgba(14,10,34,.9);border:2px solid ${color};color:#fff;font:800 ${size}px/1 var(--font-display,system-ui);line-height:${size}px;box-sizing:border-box;white-space:nowrap"></div>`;
  const high = size * 1.8, inside = (at: number, half: number, all: number) => Math.max(half + 4, Math.min(all - half - 4, at));
  const el = draw.put(html, inside(to.x, wide / 2, stage.room?.width ?? innerWidth), inside(to.y - to.height * .5 - size * .3, high / 2, stage.room?.height ?? innerHeight), wide, high, [
    {transform: 'translateY(40%) scale(.5)', opacity: 0, easing: 'cubic-bezier(.2,1.5,.4,1)'}, {transform: 'none', opacity: 1, offset: .22}, {transform: 'none', opacity: 1, offset: .8}, {transform: 'translateY(-30%)', opacity: 0}],
    contact, Math.max(over - contact, WORDS_MS), 'linear', 9);
  (el.firstElementChild as HTMLElement).textContent = text;
}

function blockedAt({draw, contact}: Way, at: { x: number, y: number }, size: number, color = '#6db7ff') {
  draw.put(shield(color), at.x, at.y, size, size, [
    {transform: 'scale(.5)', opacity: 0, easing: 'cubic-bezier(.2,1.6,.4,1)'}, {transform: 'scale(1)', opacity: 1, offset: .22}, {transform: 'scale(1.14)', opacity: 1, offset: .32}, {transform: 'scale(1)', opacity: 1, offset: .45}, {transform: 'scale(1)', opacity: 1, offset: .75}, {transform: 'scale(1.1)', opacity: 0}], contact - 130, 620, 'linear', 6);
  draw.put(ring('#fff', 4), at.x, at.y, size * 1.5, size * 1.5, [{transform: 'scale(.5)', opacity: .9}, {transform: 'scale(1)', opacity: 0}], contact, 320, 'ease-out', 6);
}

function stoppedAt({draw, contact}: Way, at: { x: number, y: number }, size: number) {
  draw.put(cross('#ff4d5e'), at.x, at.y, size, size, [
    {transform: 'scale(1.7) rotate(-14deg)', opacity: 0, easing: 'cubic-bezier(.3,0,.2,1)'}, {transform: 'scale(1)', opacity: 1, offset: .25}, {transform: 'scale(1)', opacity: 1, offset: .75}, {transform: 'scale(.9)', opacity: 0}], contact - 40, 520, 'linear', 7);
}

const along = (from: Place, to: { x: number, y: number }, share: number) => ({x: from.x + (to.x - from.x) * share, y: from.y + (to.y - from.y) * share});

// ---- the effects

/** The card itself strikes: it lifts and draws back, runs into its target, and goes home. */
function attack(way: Way, from: Place): Place {
  const {stage, draw, targets, contact, over, ends} = way, to = middleOf(targets), far = Math.hypot(to.x - from.x, to.y - from.y) || 1;
  // It stops where the two cards touch; at a shield a little before; stopped: halfway
  const touch = Math.max(.25, 1 - (Math.min(from.width, from.height) * .5 + Math.min(to.width, to.height) * .22) / far);
  const share = ends === 'stopped' ? .45 : ends === 'blocked' ? Math.max(.2, touch - .12) : touch, there = along(from, to, share);
  const dx = there.x - from.x, dy = there.y - from.y, back = Math.min(from.width * .28, 34) / far, lean = Math.max(-9, Math.min(9, dx / far * 9));
  const at = (ms: number) => ms / over, pose = (x: number, y: number, turn: number, scale: number) => `translate(${x.toFixed(1)}px, ${y.toFixed(1)}px) rotate(${turn.toFixed(1)}deg) scale(${scale})`;
  const drawnBack = pose(-(to.x - from.x) * back, -(to.y - from.y) * back, -lean, 1.1);
  const taken = stage.take(from), el = taken?.el;
  if (el) {
    el.style.zIndex = '302';
    const run = draw.move(el, [
      {transform: 'none', offset: 0, easing: 'cubic-bezier(.3,0,.4,1)'}, {transform: drawnBack, offset: at(contact - 150), easing: 'cubic-bezier(.6,0,.9,.6)'},
      {transform: pose(dx, dy, lean, 1.08), offset: at(contact), easing: ends === 'hits' ? 'ease-out' : 'cubic-bezier(.1,.7,.4,1)'},
      ...(ends === 'hits' ? [{transform: pose(dx * .97, dy * .97, lean * .5, 1.05), offset: at(contact + 70), easing: 'cubic-bezier(.4,0,.2,1)'}]
        : [{transform: pose(dx * (ends === 'blocked' ? .55 : .8), dy * (ends === 'blocked' ? .55 : .8), -lean, 1.05), offset: at(contact + 140), easing: 'cubic-bezier(.4,0,.2,1)'}]),
      {transform: 'none', offset: 1}], 0, over, 'linear');
    run.finished.then(taken.back, taken.back);
  }
  if (ends === 'hits') targets.forEach((one, i) => struck(way, one, from, i));
  else if (ends === 'blocked') blockedAt(way, along(from, to, Math.min(.97, share + from.width * .5 / far)), Math.min(to.width, to.height) * 1.1);
  else stoppedAt(way, there, Math.min(from.width, from.height) * .9);
  return {...from, ...there, el: undefined};
}

function hit(way: Way) {
  const {draw, color, contact} = way;
  way.targets.forEach((to, i) => {
    // Two quick cuts, then the blow
    for (const [n, turn] of [[0, -38], [1, 28]]) draw.put(`<div style="position:absolute;inset:0;border-radius:50%;background:linear-gradient(90deg, transparent, ${n ? '#fff' : color} 30%, #fff 60%, transparent)"></div>`,
      to.x, to.y, to.height * 1.35, Math.max(4, to.height * .055), [{transform: `rotate(${turn}deg) translateX(-34%) scaleX(.1)`, opacity: 1}, {transform: `rotate(${turn}deg) scaleX(1)`, opacity: 1, offset: .5}, {transform: `rotate(${turn}deg) translateX(26%) scaleX(.3)`, opacity: 0}],
      Math.max(0, contact - 100) + n * 50, 210, 'ease-out', 6);
    struck(way, to, null, i);
  });
}

/** Something flies from one card to each target, all of them land in the same moment. */
function projectile(way: Way, from: Place) {
  const {draw, color, contact, ends} = way, leaves = 90;
  draw.put(soft(color), from.x, from.y, from.width * 1.3, from.width * 1.3, [{transform: 'scale(.3)', opacity: 0}, {transform: 'scale(1)', opacity: .95, offset: .55}, {transform: 'scale(.7)', opacity: 0}], 0, leaves + 130, 'ease-out');
  way.targets.forEach((to, i) => {
    const far = Math.hypot(to.x - from.x, to.y - from.y) || 1, share = ends === 'stopped' ? .5 : ends === 'blocked' ? Math.max(.3, 1 - to.width * .55 / far) : 1, there = along(from, to, share);
    const size = Math.max(16, Math.min(from.width, to.width) * .42), turn = turnTo(from, to) * 180 / Math.PI, dx = there.x - from.x, dy = there.y - from.y;
    // A bright ball with a tail behind it; it flies in a flat bow
    const ball = `<div style="position:absolute;right:0;top:0;width:${size}px;height:${size}px;border-radius:50%;background:radial-gradient(circle at 60% 45%, #fff 22%, ${color} 58%, color-mix(in srgb, ${color} 40%, transparent) 78%, transparent)"></div>
      <div style="position:absolute;right:${size * .45}px;top:${size * .14}px;width:${size * 2.4}px;height:${size * .72}px;border-radius:50% 0 0 50%;background:linear-gradient(270deg, color-mix(in srgb, ${color} 85%, white), color-mix(in srgb, ${color} 40%, transparent) 45%, transparent);clip-path:polygon(100% 0, 100% 100%, 0 50%)"></div>`;
    // (outwards, so that no two of them cross)
    const bow = Math.min(60, far * .12) * (to.x < from.x ? -1 : 1) * (to.y < from.y ? 1 : -1), side = turnTo(from, to) + Math.PI / 2, frames: Keyframe[] = [];
    for (let k = 0; k <= 8; k++) {
      const p = k / 8, up = Math.sin(p * Math.PI) * bow, bend = Math.cos(p * Math.PI) * bow / far * 170;
      frames.push({transform: `translate(${(dx * p + Math.cos(side) * up - size * 1.4 * Math.cos(turnTo(from, to))).toFixed(1)}px, ${(dy * p + Math.sin(side) * up - size * 1.4 * Math.sin(turnTo(from, to))).toFixed(1)}px) rotate(${(turn + bend).toFixed(1)}deg)`, opacity: k === 0 ? .4 : 1});
    }
    draw.put(ball, from.x, from.y, size * 3.8, size, frames, leaves, contact - leaves, 'cubic-bezier(.5,.1,.9,.7)', 5);
    if (ends === 'hits') struck(way, to, from, i);
    else if (ends === 'blocked') blockedAt(way, along(from, to, Math.max(.3, 1 - to.width * .4 / far)), Math.min(to.width, to.height) * 1.1);
    else stoppedAt(way, there, size * 2.2);
  });
}

/** A wave runs out from one point; everything it reaches is struck in the same moment. */
function area(way: Way, from: Place) {
  const {draw, color, contact, targets, over} = way, reach = Math.max(from.width * 1.4, ...targets.map(to => Math.hypot(to.x - from.x, to.y - from.y) + to.width * .5)) * 2.1;
  draw.put(soft(color), from.x, from.y, from.width * 1.7, from.width * 1.7, [{transform: 'scale(.2)', opacity: 0}, {transform: 'scale(1)', opacity: 1, offset: .7}, {transform: 'scale(1.5)', opacity: 0}], 0, contact - 60, 'ease-in');
  [0, 1].forEach(n => draw.put(`<div style="position:absolute;inset:0;border-radius:50%;background:radial-gradient(closest-side, transparent 62%, color-mix(in srgb, ${color} 70%, transparent) 88%, ${n ? '#fff' : color} 95%, transparent)"></div>`,
    from.x, from.y, reach, reach, [{transform: 'scale(.06)', opacity: 1}, {transform: 'scale(.95)', opacity: .85, offset: .62}, {transform: 'scale(1.12)', opacity: 0}], contact - 230 + n * 70, over - contact, 'cubic-bezier(.2,.6,.5,1)', 2));
  targets.forEach((to, i) => struck(way, to, from.x === to.x && from.y === to.y ? null : from, i, .8));
}

function heal({draw, color, contact, over, targets}: Way, to: Place, nth: number) {
  const size = Math.max(to.width, to.height) * 1.5;
  draw.put(soft(color, .7), to.x, to.y, size, size, [{transform: 'scale(.55)', opacity: 0}, {transform: 'scale(1)', opacity: .8, offset: .35}, {transform: 'scale(1.05)', opacity: .65, offset: .6}, {transform: 'scale(1.12)', opacity: 0}], 0, over, 'ease-out', 1);
  const pluses = few(targets, 5);
  for (let i = 0; i < pluses; i++) {
    const x = to.x + ((i + .5) / pluses - .5) * to.width * .95, big = to.width * (.25 + chance(nth + i) * .12), up = to.height * (.55 + chance(i * 3 + nth) * .35), at = 60 + chance(nth * 5 + i + 2) * 240;
    draw.put(plus(color), x, to.y + to.height * .28, big, big, [{transform: 'translateY(0) scale(.3)', opacity: 0}, {transform: `translateY(${(-up * .35).toFixed(1)}px) scale(1)`, opacity: 1, offset: .3}, {transform: `translateY(${(-up).toFixed(1)}px) scale(.85)`, opacity: 0}], at, over - 240, 'ease-out', 5);
  }
  if (to.el) draw.move(to.el, [{scale: '1'}, {scale: '1.06', offset: .4}, {scale: '1'}], contact - 80, 420, 'ease-in-out');
}

/** From one card to another: it grows, stays to be seen, and fades. */
function arrow({draw, color, contact, over}: Way, from: Place, to: Place) {
  const turn = turnTo(from, to), edge = (p: Place) => Math.min(p.width, p.height) * .5, far = Math.max(30, Math.hypot(to.x - from.x, to.y - from.y) - edge(from) * .7 - edge(to) * .75);
  const x = from.x + Math.cos(turn) * edge(from) * .7, y = from.y + Math.sin(turn) * edge(from) * .7, thick = Math.max(7, Math.min(from.width * .13, 16)), head = thick * 3.8, shaft = far - head * .8, deg = turn * 180 / Math.PI;
  const stays: Keyframe[] = [{opacity: 1, offset: 0}, {opacity: 1, offset: 1 - 220 / over}, {opacity: 0, offset: 1}];
  // The shaft grows from its start (scaled along itself), the head runs in front of it
  const el = draw.put(`<div style="position:absolute;inset:0;border-radius:${thick}px;background:linear-gradient(90deg, color-mix(in srgb, ${color} 25%, transparent), ${color} 40%);box-shadow:0 0 0 2px rgba(12,8,30,.55)"></div>`,
    x + shaft / 2, y, shaft, thick, stays, 0, over, 'linear', 4);
  el.style.transformOrigin = '0 50%';
  Object.assign(el.style, {left: `${x}px`, rotate: `${deg}deg`});
  draw.move(el, [{transform: 'scaleX(.02)', easing: 'cubic-bezier(.3,.1,.3,1)'}, {transform: 'scaleX(1)', offset: contact / over}, {transform: 'scaleX(1)'}], 0, over, 'linear');
  const tip = draw.put(svg(`<path d="M-44 -44 L46 0 L-44 44 L-22 0 Z" fill="${color}" stroke="rgba(12,8,30,.55)" stroke-width="6" stroke-linejoin="round" paint-order="stroke"/>`), x, y, head, head, stays, 0, over, 'linear', 5);
  tip.style.rotate = `${deg}deg`;
  const at = (share: number) => `translate(${(Math.cos(turn) * shaft * share).toFixed(1)}px, ${(Math.sin(turn) * shaft * share).toFixed(1)}px)`;
  draw.move(tip, [{translate: at(.02).slice(10, -1).replace(',', ''), easing: 'cubic-bezier(.3,.1,.3,1)'}, {translate: at(1).slice(10, -1).replace(',', ''), offset: contact / over}, {translate: at(1).slice(10, -1).replace(',', '')}], 0, over, 'linear');
}

/** Look here: it swells and light runs out from it, twice. */
function pulse({draw, color, over}: Way, to: Place) {
  const half = over / 2;
  [0, 1].forEach(n => draw.put(`<div style="position:absolute;inset:0;border-radius:${to.width * .1}px;border:${Math.max(3, to.width * .05)}px solid ${color};box-sizing:border-box"></div>`, to.x, to.y, to.width * 1.06, to.height * 1.06,
    [{transform: `rotate(${to.rotate ?? 0}deg) scale(1)`, opacity: 1}, {transform: `rotate(${to.rotate ?? 0}deg) scale(1.42)`, opacity: 0}], n * half * .8, half * 1.1, 'ease-out', 2));
  draw.put(soft(color, .6), to.x, to.y, to.width * 2.1, to.height * 1.7, [{opacity: 0}, {opacity: .75, offset: .25}, {opacity: .35, offset: .5}, {opacity: .75, offset: .7}, {opacity: 0}], 0, over, 'ease-in-out', 1);
  if (to.el) draw.move(to.el, [{scale: '1'}, {scale: '1.09', offset: .22}, {scale: '1', offset: .5}, {scale: '1.09', offset: .7}, {scale: '1'}], 0, over, 'ease-in-out');
}

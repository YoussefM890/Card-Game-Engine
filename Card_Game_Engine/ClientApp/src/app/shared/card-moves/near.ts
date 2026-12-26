import {Leg, Pose, poseOf, shortTurn, Spot} from './path';
import {MOVE_MS} from './timing';

/*
 * v0.56: cards held up before the eyes ("All shown big"). They really come nearer: where a card is seen and how big follows
 * a camera over the table, not a straight line. It tilts on the way, the whole hand sways a little, and its shadow
 * stays below on the table (AirCard draws that, darkOf says when the table goes dark behind them).
 */

/** The middle of the table as it is seen, and how wide a card is that lies on it. */
export interface Eye {
  x: number;
  y: number;
  size: number;
}

/** A card over the table: x and y from the middle, z towards the one who looks, turned about its three axes. */
interface World {
  x: number;
  y: number;
  z: number;
  rx: number;
  ry: number;
  rz: number;
}

/** One card of the hand that is held up: until it leaves, while it goes up in the air, and down to a place on the table. */
export interface HeldUp {
  up: Leg;
  hang: (ms: number) => Leg;
  down: (to: Pose) => Leg;
}

/** How far the eye is from the table, in pixels. */
const EYE = 760;
/** Cards that burn together catch fire one here, one there: how far into the time they have for it. */
const CATCH = [.1, .72, .4, 0, .95, .55, .25, .82];

const clamp = (x: number) => Math.min(1, Math.max(0, x));
const inOut = (t: number) => t < .5 ? 4 * t * t * t : 1 - (-2 * t + 2) ** 3 / 2;
const soft = (t: number) => t * t * (3 - 2 * t);
const mix = (a: number, b: number, k: number) => a + (b - a) * k;
const blend = (a: World, b: World, k: number): World => ({
  x: mix(a.x, b.x, k), y: mix(a.y, b.y, k), z: mix(a.z, b.z, k), rx: mix(a.rx, b.rx, k), ry: mix(a.ry, b.ry, k), rz: mix(a.rz, b.rz, k),
});

/** How near a card must come to look `times` as big as on the table, and the other way round. */
const nearFor = (times: number) => EYE * (1 - 1 / times);
const timesAt = (z: number) => EYE / (EYE - Math.min(z, EYE * .86));

const seenAs = (eye: Eye, p: World): Pose => {
  const times = timesAt(p.z);
  return {x: eye.x + p.x * times, y: eye.y + p.y * times, width: eye.size * times, rotate: p.rz, rx: p.rx, ry: p.ry};
};
const worldOf = (eye: Eye, at: Pose): World => {
  const times = at.width / eye.size;
  return {x: (at.x - eye.x) / times, y: (at.y - eye.y) / times, z: nearFor(times), rx: 0, ry: 0, rz: shortTurn(0, at.rotate)};
};

/** Where a card held at `at` throws its shadow, and how high over the table it is (0 to 1). */
export function groundOf(eye: Eye, at: Pose): { x: number, y: number, high: number } {
  // (a card that gets smaller than those it was held up with, on a small pile, lies there: its shadow is under it)
  const {x, y, z} = worldOf(eye, {...at, width: Math.max(at.width, eye.size)}), high = clamp(z / EYE);
  return {x: eye.x + x + high * eye.size * .5, y: eye.y + y + high * eye.size * 1.5, high};
}

/** How much darker a card is that is turned away from the light (0 to 1). */
export const shadeOf = (at: Pose) => clamp(Math.abs(at.ry ?? 0) / 90 * .36 + (at.rx ?? 0) / 90 * .25);

/** Between two cards that come up, and between two that go on. */
const upGap = (count: number) => Math.min(MOVE_MS.bigGap, MOVE_MS.bigGapBudget / count);
const outGap = (count: number) => Math.min(MOVE_MS.bigOutGap, MOVE_MS.bigOutBudget / count);
const allUp = (count: number) => MOVE_MS.bigIn + upGap(count) * (count - 1);

/** Rows that overlap a little, like a hand held up: the first ones further back and higher, the last one nearest. */
function hand(count: number, room: { width: number, height: number }, lies: number): World[] {
  let width = 0, columns = 1;
  for (let c = 1; c <= count; c++) {
    const rows = Math.ceil(count / c);
    const fits = Math.min(room.width * .82 / (1 + (c - 1) * .8), room.height * .8 / (1 + (rows - 1) * .6) * .75, 250);
    if (fits > width) [width, columns] = [fits, c];
  }
  // (never smaller than on the table, as long as a row fits)
  width = Math.max(width, Math.min(lies, room.width * .82 / (1 + (columns - 1) * .8)));
  const rows = Math.ceil(count / columns), smaller = Math.max(.86, .7 ** (1 / Math.max(rows - 1, 1)));
  const cards = Array.from({length: count}, (_, i): World => {
    const row = Math.floor(i / columns), here = row === rows - 1 ? count - row * columns : columns, off = i % columns - (here - 1) / 2;
    const back = rows - 1 - row, z = nearFor(width * smaller ** back / lies) + Math.abs(off) * 16, times = timesAt(z);
    return {
      x: off * width * .8 * .92 ** back / times,
      y: ((row - (rows - 1) / 2) * width * 4 / 3 * .6 + off * off * width * .035 + (rows > 1 ? width * .02 : 0)) / times, z,
      rx: 0, ry: -off * 13, rz: off * 3.4,
    };
  });
  // What is nearer is bigger, so the picture they make is not where its rows are: that comes to the middle, and fits in
  const seen = cards.map(p => seenAs({x: 0, y: 0, size: lies}, p));
  const across = span(seen.map(p => [p.x, p.width / 2])), down = span(seen.map(p => [p.y, p.width * 2 / 3]));
  const fits = Math.min(1, room.width * .9 / across.size, room.height * .88 / down.size);
  return cards.map(p => {
    const times = timesAt(p.z);
    return {...p, x: p.x - across.middle / times, y: p.y - down.middle / times, z: nearFor(times * fits)};
  });
}

/** From the first edge to the last of things that lie at a place and reach so far to both sides. */
function span(things: [number, number][]): { middle: number, size: number } {
  const from = Math.min(...things.map(([at, reach]) => at - reach)), to = Math.max(...things.map(([at, reach]) => at + reach));
  return {middle: (from + to) / 2, size: to - from};
}

/**
 * All the cards of one picture. `burns`: this one catches fire up there. It is held up for a shorter time, as it can
 * still be read while it burns.
 */
export function heldUp(cards: { from: Spot, burns: boolean }[], eye: Eye, room: { width: number, height: number }): HeldUp[] {
  const count = cards.length, up = MOVE_MS.bigIn, gap = upGap(count), world = hand(count, room, eye.size);
  const deep = world.map(p => p.z), pivot = (Math.max(...deep) + Math.min(...deep)) / 2;
  return cards.map(({from, burns}, i) => {
    const lies = worldOf(eye, poseOf(from)), held = world[i], side = Math.abs(lies.x) > eye.size * .3 ? Math.sign(lies.x) : i % 2 ? 1 : -1;
    const at = (t: number): World => {
      const a = clamp((t - i * gap) / up), swing = soft(a);
      // The whole hand turns a little before the eyes: near cards go further than the ones behind
      const phi = Math.sin((t - up * .6) / 2300 * Math.PI * 2) * .2 * swing, lean = Math.cos((t - up * .6) / 2900 * Math.PI * 2) * .07 * swing;
      const dz = held.z - pivot;
      const there: World = {
        x: held.x * Math.cos(phi) + dz * Math.sin(phi), y: held.y - dz * Math.sin(lean), z: pivot + dz * Math.cos(phi) - held.x * Math.sin(phi),
        rx: lean * 63, ry: held.ry + phi * 57, rz: held.rz,
      };
      const p = blend(lies, there, inOut(a));
      p.z += Math.sin(Math.PI * clamp((a - .3) / .7)) * (EYE - there.z) * .17; // a little too near, then back
      p.rx += Math.sin(Math.PI * Math.min(1, a * 1.15)) * 46 * (1 - a * .3);    // the near edge comes up first
      p.ry += side * -30 * Math.sin(Math.PI * a);
      return p;
    };
    const leaves = allUp(count) + (burns ? MOVE_MS.bigStayBurns + CATCH[i % CATCH.length] * Math.min(MOVE_MS.catchBudget, MOVE_MS.catchGap * (count - 1))
      : MOVE_MS.bigStay + i * outGap(count));
    return {
      up: {ms: leaves, path: t => seenAs(eye, at(t * leaves))},
      hang: ms => ({ms, path: t => {
        const p = at(leaves + t * ms);
        return seenAs(eye, {...p, z: p.z - soft(t) * 60});
      }}),
      down: to => {
        const ms = MOVE_MS.bigOut, there = worldOf(eye, to);
        return {ms, path: t => {
          const p = at(leaves + t * ms), end = {...there, rz: p.rz + shortTurn(p.rz, there.rz)}, curve = Math.sin(Math.PI * t);
          const now = blend(p, end, soft(t));
          return seenAs(eye, {...now, rx: mix(p.rx, 0, t) - curve * 30, y: now.y - curve * 24});
        }};
      },
    };
  });
}

/**
 * v0.59: cards that come up and stay there until something is done with them (Show Animation, in front): the same way up,
 * and then they lie still before the eyes, flat, so they are read well and go on from there. `up`: how long a card takes.
 */
export function comeUp(cards: Spot[], eye: Eye, room: { width: number, height: number }, up: number): Leg[] {
  const gap = upGap(cards.length) * .6;
  return hand(cards.length, room, eye.size).map((held, i) => {
    const lies = worldOf(eye, poseOf(cards[i])), there = {...held, rx: 0, ry: 0}, ms = up + i * gap;
    const side = Math.abs(lies.x) > eye.size * .3 ? Math.sign(lies.x) : i % 2 ? 1 : -1;
    return {ms, path: t => {
      const a = clamp((t * ms - i * gap) / up), p = blend(lies, there, inOut(a));
      p.z += Math.sin(Math.PI * clamp((a - .3) / .7)) * (EYE - there.z) * .12;
      p.rx += Math.sin(Math.PI * Math.min(1, a * 1.15)) * 40 * (1 - a) ;
      p.ry += side * -26 * Math.sin(Math.PI * a);
      return seenAs(eye, p);
    }};
  });
}

/** When the table goes dark behind cards that are held up: from, all dark, until, light again. */
export interface Dark {
  from: number;
  full: number;
  until: number;
  ends: number;
}

/** `acts`: the acts of the cards that are held up in this step (none: null). `gone`: when it goes up there, and for how long. */
export function darkOf(acts: { wait: number, legs: Leg[], vanish: { at: number, ms: number } | null }[]): Dark | null {
  if (!acts.length) return null;
  const from = Math.min(...acts.map(act => act.wait));
  const gone = acts.filter(act => act.vanish).map(act => act.wait + act.vanish!.at + act.vanish!.ms * .65);
  const off = acts.map(act => act.wait + act.legs[0].ms + MOVE_MS.bigOut * .2);
  return {
    from, full: from + allUp(acts.length) * .5, until: gone.length ? Math.max(...gone) : Math.min(...off),
    ends: Math.max(...acts.map(act => act.wait + act.legs.reduce((sum, leg) => sum + leg.ms, 0))),
  };
}

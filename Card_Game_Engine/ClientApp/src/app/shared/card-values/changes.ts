import {clamp, chance, mix, settle} from "./shapes";
import {CardLook} from "./look";

/** What is drawn while a value changes. */
export interface Amounts {
  n: number;
  /** The pale part it leaves behind. */
  trail: number;
  /** What is written, where that is not the amount itself. */
  written?: number;
  /** Its digits roll past. */
  rolls?: boolean;
}

/** One change of one value: from what to what, how big it is, its color, and where the value stands on the card. */
export interface Change {
  from: number;
  to: number;
  by: number;
  /** What was written, and what is now. */
  was: string;
  is: string;
  /** The least and the most it can be, as far as anyone knows. */
  least: number;
  most: number;
  force: number;
  color: string;
  x: number;
  y: number;
  w: number;
  h: number;
}

export interface Travel {
  name: string;
  text: string;
  /** The looks it can be seen on; left out: all of them. */
  suits?(look: CardLook, number: boolean): boolean;
  /** p goes from 0 to 1. */
  at(change: Change, p: number): Amounts;
}

const same = (n: number): Amounts => ({n, trail: n});

/** How the shown amount gets from the old value to the new one. */
export const TRAVELS: Record<string, Travel> = {
  instant: {name: 'Instant', text: 'The new amount is simply there.', at: c => same(c.to)},
  count: {name: 'Count', text: 'Runs through every number in between.', at: (c, p) => same(mix(c.from, c.to, settle(p)))},
  trail: {
    name: 'Pale trail', text: 'Bars drop at once and a pale part follows, so you see how much was lost.', suits: look => !!look.trails,
    at: (c, p) => {
      const n = mix(c.from, c.to, settle(clamp(p * 4)));
      return {n, trail: c.to < c.from ? mix(c.from, c.to, settle(clamp(p * 1.7 - 0.7))) : n};
    },
  },
  steps: {
    name: 'One by one', text: 'Point after point, each with its own beat (big changes run).',
    at: (c, p) => {
      const points = Math.abs(c.to - c.from), at = p * points, whole = Math.floor(at);
      return same(c.from + Math.sign(c.to - c.from) * Math.min(points, whole + settle(clamp((at - whole) * 2))));
    },
  },
  spring: {
    name: 'Spring', text: 'Goes too far, swings back and settles. The number itself is right at once.', suits: look => !!look.needsFull || !!look.grows,
    at: (c, p) => ({...same(c.to - (c.to - c.from) * Math.exp(-5 * p) * Math.cos(p * 15)), written: c.to}),
  },
  reel: {
    name: 'Slot reel', text: 'The numbers roll past, like in a slot machine.', suits: (look, number) => look.writes === 'rolling' && number,
    at: (c, p) => ({...same(mix(c.from, c.to, settle(p))), rolls: true}),
  },
  scramble: {
    name: 'Scramble', text: 'Any numbers at all, then the real one. For dice and luck.', suits: (look, number) => !!look.luck || !!look.writes && number,
    at: (c, p) => same(p < 0.8 ? Math.round(mix(c.least, c.most, chance(Math.floor(p * 14) + c.from))) : c.to),
  },
};

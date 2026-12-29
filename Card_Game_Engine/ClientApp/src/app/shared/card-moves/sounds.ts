import {LANDS, LEAVES, TRAVELS} from './looks';
import {Act, Move, MovingCard, Way} from './moves';
import {lengthOf} from './path';
import {BREAKS_AT, BURNT_AT} from './timing';

/*
 * v0.56: what a step's moves are heard as. A sound plays only where it is what one sees: a card slides off its place, comes
 * down on the table, slams on it, burns, shatters, or a stack moves. Whatever has no sound that fits (fading, appearing,
 * being shown big) is silent.
 */
export type MoveSound = 'card.slide' | 'card.place' | 'card.gather' | 'card.deal' | SpecialSound;

/**
 * They play only where there is a sound for them (the app's or the game's own). Until then a card that slams is heard as one
 * that lands, two cards that swap as one that slides and lands, and a card that burns or shatters is silent.
 *
 * A step may name a sound of its own (Move.sound). It is heard instead of what the step is about: the slam, else the fire or
 * the break, else the landing; of two cards that swap instead of all they do.
 *
 * v0.61: a game may have a sound for a whole deal (card.deal): it is heard once, as the first card sets off, and nothing else
 * of the deal is (Move.hushed: its other cards).
 */
export type SpecialSound = 'card.slam' | 'card.swap' | 'card.burn' | 'card.shatter';

/** They are heard as long as one sees them; the others have one moment. */
export const GOES_ON: MoveSound[] = ['card.swap', 'card.burn'];

export interface Heard {
  sound: MoveSound;
  /** In milliseconds from the start of the step: its moment, or where it begins when it `lasts`. */
  at: number;
  /** It is heard as long as one sees it, so many milliseconds. Left out: it has one moment (a knock, a crash). */
  lasts?: number;
  /** The step's own sound, heard in its place. */
  named?: string;
}

/** The ways to go that are heard. */
const HEARD_GOING: number[] = [LEAVES.burns, LEAVES.shatters];

/** Two cards heard less than this apart are one sound. A loud one, or one a step names, needs more room: it is no patter. */
const TOGETHER_MS = 30, APART_MS = 120;

/** Everything heard in one step (the moves and ways of planStep), in order. `has`: there is a sound of this name. */
export function heardOf(moves: Move[], ways: Map<MovingCard, Way>, slower: number, has: (sound: string) => boolean = () => false): Heard[] {
  const actsOf = (move: Move) => move.cards.flatMap(card => ways.get(card)!.acts);
  // Cards that go in a fire or a break, by the sound their step names for it (undefined: none, or it is for the slam)
  const gone = new Map<string | undefined, Act[]>();
  const dealt = has('card.deal');
  const all = moves.flatMap((move): Heard[] => {
    if (dealt && move.hushed) return [];
    if (dealt && move.sound === 'card.deal') return [{sound: 'card.deal', at: Math.min(...actsOf(move).map(act => act.wait)) * slower}];
    const own = move.sound && has(move.sound) ? move.sound : undefined, acts = actsOf(move);
    if (move.swap && (own || has('card.swap'))) return move.cards.map(card => ways.get(card)!).map((way): Heard =>
      ({sound: 'card.swap', at: way.acts[0].wait * slower, lasts: (way.lands - way.acts[0].wait) * slower, named: own}));
    const slams = acts.some(act => act.hits !== null), goes = !slams && acts.some(act => act.vanish && HEARD_GOING.includes(act.vanish.look));
    const going = goes ? own : undefined, landing = goes ? undefined : own;
    gone.set(going, [...gone.get(going) ?? [], ...acts]);
    const heard = (sound: MoveSound, when: (card: MovingCard, way: Way) => number | null, named?: string): Heard[] => move.cards
      .map(card => when(card, ways.get(card)!)).filter(at => at !== null).map(at => ({sound, at: at * slower, named})).sort((a, b) => a.at - b.at);
    const off = heard('card.slide', slidesOff);
    // (a card that is just there makes no sound by itself; the one its step names is heard as it comes in)
    const down = heard(slams && has('card.slam') ? 'card.slam' : 'card.place',
      (card, way) => comesDown(card, way) ?? (landing ? way.acts[way.acts.length - 1].wait : null), landing);
    // A stack is heard once when it sets off and once when all of it lies there. Cards picked up go one by one
    if (!move.stack) return [...off, ...down];
    const picked = move.cards[0]?.look.travels === TRAVELS.picksUp;
    return [...(picked ? off : off.slice(0, 1).map(first => ({...first, sound: 'card.gather' as const}))), ...down.slice(-1)];
  });
  for (const [named, acts] of gone) {
    if (named || has('card.burn')) all.push(...burning(acts, slower).map(one => ({...one, named})));
    if (named || has('card.shatter')) all.push(...breaking(acts, slower).map(one => ({...one, named})));
  }
  const kept: Heard[] = [];
  for (const one of all.sort((a, b) => a.at - b.at)) {
    const apart = one.named || one.sound === 'card.slam' ? APART_MS : TOGETHER_MS;
    if (!kept.some(other => other.sound === one.sound && other.named === one.named && one.at - other.at < apart)) kept.push(one);
  }
  return kept;
}

/**
 * v0.61: what is heard of cards that are simply where they go (a glow, or nothing): one landing for all of them, or the sound
 * a step names, each once.
 */
export function heardStill(moves: { swap?: boolean, sound?: string | null, hushed?: boolean }[], has: (sound: string) => boolean = () => false): { sound: MoveSound, named?: string }[] {
  const dealt = has('card.deal'), all = new Map<string, { sound: MoveSound, named?: string }>();
  for (const {swap, sound, hushed} of moves) {
    if (dealt && hushed) continue;
    const one = dealt && sound === 'card.deal' ? {sound: 'card.deal' as const} : {sound: swap ? 'card.swap' as const : 'card.place' as const, named: sound === 'card.deal' ? undefined : sound ?? undefined};
    all.set(JSON.stringify(one), one);
  }
  return [...all.values()];
}

/** When cards go in this way: from when until when, in order. */
const goingBy = (acts: Act[], look: number) => acts.filter(act => act.vanish?.look === look)
  .map(({wait, vanish}) => ({from: wait + vanish!.at, to: wait + vanish!.at + vanish!.ms, ms: vanish!.ms})).sort((a, b) => a.from - b.from);

/**
 * Cards that burn at the same time are one fire: from the moment the first one catches fire until nothing is left of the
 * last one. The light and the sparks after that are silent: a fire heard longer than there is a card seems to go on too long.
 */
function burning(acts: Act[], slower: number): Heard[] {
  const fires: { from: number, to: number, ms: number }[] = [];
  for (const card of goingBy(acts, LEAVES.burns)) {
    const fire = fires[fires.length - 1];
    if (fire && card.from < fire.to) fire.to = Math.max(fire.to, card.to);
    else fires.push(card);
  }
  return fires.map(({from, to, ms}) => ({sound: 'card.burn', at: from * slower, lasts: (to - from - ms * (1 - BURNT_AT)) * slower}));
}

/** Cards that shatter while the pieces of one still fly are heard as that one breaks. */
function breaking(acts: Act[], slower: number): Heard[] {
  const breaks: { from: number, to: number }[] = [];
  for (const card of goingBy(acts, LEAVES.shatters)) if (!breaks.length || card.from >= breaks[breaks.length - 1].to) breaks.push(card);
  return breaks.map(({from, to}) => ({sound: 'card.shatter', at: (from + (to - from) * BREAKS_AT) * slower}));
}

/** When a card slides off the place it lies on; null when it doesn't (or did so on the tap, and was heard then). */
function slidesOff(card: MovingCard, way: Way): number | null {
  const act = way.acts[0];
  if (card.left || card.look.travels === TRAVELS.shownBig) return null;
  // Picked up, it slid along before it goes
  const goes = act.vanish && act.vanish.at === 0 && card.look.leaves !== LEAVES.slides;
  return goes ? null : act.wait;
}

/** When a card comes down on its new place: as it hits the table, else as it comes to lie there; null when it is just there. */
function comesDown(card: MovingCard, way: Way): number | null {
  const act: Act = way.acts[way.acts.length - 1], {lands} = card.look;
  if (act.hits !== null) return act.wait + act.hits;
  return way.acts.length > 1 && lands !== LANDS.slides ? null : way.lands;
}

/*
 * A pile that is shuffled is heard card by card: one short tick for each, at the moment one sees it come in. The times come
 * from the movement itself, so they fit at every speed and with any number of cards (a recording of a whole shuffle never
 * did). A spread-out cell that is shuffled is silent.
 */

/** A card that weaves in slows down at the end: it covers the pile by this share of its way back. */
const COVERS = .6;

/** When each card of a pile that is shuffled comes in (the ways of weaveWays), in milliseconds, in order. */
export const weaveTicks = (ways: Way[], slower: number) => ways.map(({acts: [act]}) =>
  (act.wait + lengthOf(act.legs) - act.legs[act.legs.length - 1].ms * (1 - COVERS)) * slower).sort((a, b) => a - b);

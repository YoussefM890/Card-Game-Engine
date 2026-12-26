import {LANDS, LEAVES, TRAVELS} from './looks';
import {Act, Move, MovingCard, Way} from './moves';
import {lengthOf} from './path';

/*
 * v0.56: what a step's moves are heard as. A sound plays only where it is what one sees: a card slides off its place, comes
 * down on the table, or a stack moves. Whatever has no sound that fits (fading, burning, shattering, appearing, being
 * shown big) is silent. A sound of its own for one of them = one more line in heardOf.
 */
export type MoveSound = 'card.slide' | 'card.place' | 'card.gather';

export interface Heard {
  sound: MoveSound;
  /** In milliseconds from the start of the step. */
  at: number;
}

/** Two cards heard less than this apart are one sound. */
const TOGETHER_MS = 30;

/** Everything heard in one step (the moves and ways of planStep), in order. */
export function heardOf(moves: Move[], ways: Map<MovingCard, Way>, slower: number): Heard[] {
  const all = moves.flatMap(move => {
    const heard = (sound: MoveSound, when: (card: MovingCard, way: Way) => number | null): Heard[] => move.cards
      .map(card => when(card, ways.get(card)!)).filter(at => at !== null).map(at => ({sound, at: at * slower})).sort((a, b) => a.at - b.at);
    const off = heard('card.slide', slidesOff), down = heard('card.place', comesDown);
    // A stack is heard once when it sets off and once when all of it lies there. Cards picked up go one by one
    if (!move.stack) return [...off, ...down];
    const picked = move.cards[0]?.look.travels === TRAVELS.picksUp;
    return [...(picked ? off : off.slice(0, 1).map(first => ({...first, sound: 'card.gather' as const}))), ...down.slice(-1)];
  });
  const kept: Heard[] = [];
  for (const one of all.sort((a, b) => a.at - b.at)) {
    if (!kept.some(other => other.sound === one.sound && one.at - other.at < TOGETHER_MS)) kept.push(one);
  }
  return kept;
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

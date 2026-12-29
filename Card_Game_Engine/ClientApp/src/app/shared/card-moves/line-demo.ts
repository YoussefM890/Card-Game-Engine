import {shareOf, SHOWN} from './animations';
import {LANDS, LEAVES, MoveLook} from './looks';
import {Move, MovingCard, planStep, Room} from './moves';
import {Spot} from './path';
import {MOVE_MS} from './timing';

/*
 * v0.61: the small table of the builder's page Animations & sounds: what it plays for each thing the cards do, and how long
 * the game waits for it. The moves are the game's own (moves.ts), so what is said there is what a table does.
 */

/** The room the small table needs, whatever it gets: everything is laid out around its middle. */
const WIDTH = 280, HEIGHT = 140, CARD = 40;
/** How many cards it deals. */
export const DEALT = 8;
/** How long a number on a card takes to change when the value says nothing of its own (shared/card-values/settings.ts). */
export const VALUE_MS = 700;

export interface Demo {
  /** Dashed places on the table. */
  places: Spot[];
  /** What moves, one step after the other. */
  steps: Move[][];
}

export const demoSpot = (room: Room, x: number, y: number): Spot =>
  ({x: room.x + room.width / 2 + x - WIDTH / 2, y: room.y + room.height / 2 + y - HEIGHT / 2, width: CARD, height: CARD * 4 / 3, rotate: 0});

/** What a card that moves alone does, besides sliding (the server has the same: Staging.cs). */
const LOOKS: Record<string, MoveLook> = {
  slams_down: {lands: LANDS.slams}, fades: {leaves: LEAVES.fades, lands: LANDS.appears},
  'card.slam': {lands: LANDS.slams}, 'card.burn': {leaves: LEAVES.burns}, 'card.shatter': {leaves: LEAVES.shatters},
};
const ANIMATIONS: Record<string, number> = {none: SHOWN.none, fast: SHOWN.fast, glow: SHOWN.glow, glide: SHOWN.glide, at_once: SHOWN.atOnce};

/** How the cards of a line are shown with a choice (null: the app's way). */
export const shownAs = (choice: string | null): number => ANIMATIONS[choice ?? ''] ?? SHOWN.usual;

/** The cards that move for a line (`sounds`: the game's own); null: its cards stay where they are (a turn, a shuffle, a sort). */
export function demoOf(line: string, choice: string | null, room: Room, sounds?: Record<string, string> | null): Demo | null {
  const at = (x: number, y = HEIGHT / 2) => demoSpot(room, x, y), animation = shownAs(choice);
  const card = (from: Spot, to: Spot, more: Partial<MovingCard> = {}): MovingCard => ({from, to, lies: true, lands: true, offPile: false, look: {}, ...more});
  const move = (cards: MovingCard[], more: Partial<Move> = {}): Move => ({from: 0, to: 1, part: 0, swap: false, spread: false, ownPlaces: false, animation, cards, ...more});
  switch (line) {
    case 'card.move': case 'card.slam': case 'card.burn': case 'card.shatter': case 'card.value': {
      // (a card that glides goes on from place to place, as a timer would move it)
      const places = line === 'card.value' ? [at(140), at(230)] : animation === SHOWN.glide ? [at(50), at(110), at(170), at(230)] : [at(60), at(220)];
      const from = places[0], to = places[places.length - 1];
      // (a card that is just there is silent, unless the game has a sound for a card that lands)
      const sound = choice === 'fades' ? sounds?.['card.place'] : null;
      return {places, steps: [[move([card(from, to, {look: LOOKS[choice ?? ''] ?? LOOKS[line] ?? {}})], {sound, animation: line === 'card.value' ? SHOWN.usual : animation})]]};
    }
    case 'card.gather': {
      const [from, to] = [at(60), at(220)];
      return {places: [from, to], steps: [[move([0, 1, 2, 3].map(i => card(from, to, {lies: i === 3, lands: i === 3})), {stack: true})]]};
    }
    case 'card.swap': {
      const [a, b] = [at(70), at(210)];
      return {places: [a, b], steps: [[move([card(a, b)], {swap: true}), move([card(b, a)], {from: 1, to: 0, swap: true})]]};
    }
    case 'card.deal': {
      const deck = at(38), own = !!sounds?.['card.deal'];
      const deal = Array.from({length: DEALT}, (_, i) => move([card(deck, at(112 + i % 4 * 46, i < 4 ? 36 : 104), {lies: false, offPile: true})],
        {to: i + 1, sound: own && !i ? 'card.deal' : null, hushed: own && i > 0}));
      return {places: [deck], steps: choice ? [deal] : deal.map(one => [one])};
    }
  }
  return null;
}

/** How long the game waits for a line at normal speed. `each`: for each of the cards it deals. */
export function waitOf(line: string, choice: string | null): { ms: number, each: boolean } {
  const share = shareOf(shownAs(choice));
  if (line === 'card.value') return {ms: choice === 'no_waiting' ? 0 : VALUE_MS * share, each: false};
  if (line === 'card.shuffle') return {ms: (MOVE_MS.split + MOVE_MS.weave) * share, each: false};
  if (line === 'card.turn') return {ms: MOVE_MS.flip * share, each: false};
  if (line === 'card.sort') return {ms: MOVE_MS.sort * share, each: false};
  const demo = demoOf(line, choice, {x: 0, y: 0, width: WIDTH, height: HEIGHT});
  if (!demo || !share) return {ms: 0, each: false};
  return {ms: Math.max(...[...planStep(demo.steps[0], {x: 0, y: 0, width: WIDTH, height: HEIGHT}).values()].map(way => way.lands)), each: demo.steps.length > 1};
}

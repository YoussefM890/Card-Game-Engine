import {SHOWN, shareOf} from './animations';
import {LANDS, LEAVES, MoveLook, TRAVELS} from './looks';
import {Dark, darkOf, Eye, HeldUp, heldUp} from './near';
import {endOf, Leg, lengthOf, Pose, poseOf, Spot} from './path';
import {MOVE_MS} from './timing';

/*
 * v0.56: how the cards of a move go from where they lie to where they land. Everything here only works out ways (when,
 * where, how long); who draws and plays them is AirCards. Travels comes first (it brings the cards together), then
 * Leaves (how they go from there), then Lands (how they come in).
 */

/** A card to move: where it lies, where it ends, and what happens on the way. */
export interface MovingCard {
  from: Spot;
  to: Spot;
  /** Whether its face shows where it lies, on a way that shows the cards, and where it lands: it turns over in the air. */
  lies: boolean;
  way?: boolean;
  lands: boolean;
  /** It lies on a pile: it slides off the card under it before it flies. */
  offPile: boolean;
  /** Its place in the cell it leaves (0 = the top one). */
  place?: number;
  /** It left on the player's tap, before the server answered: it is on its way already. */
  left?: boolean;
  /** It is the one that goes round and picks up the others (left out: the first card, of a pile its top one). */
  picks?: boolean;
  look: MoveLook;
}

/** One move of a step: the cards that go from one cell to another, in landing order. */
export interface Move {
  from: number;
  to: number;
  /** Which of the step's actions made it: they all set off at once. */
  part: number;
  /** Two cards change places. */
  swap: boolean;
  /** The cell it leaves shows its cards one by one; the cell it goes to gives each card a place of its own. */
  spread: boolean;
  ownPlaces: boolean;
  /** The cell it goes to is a hand dealt from nothing (fillHand). */
  dealt?: boolean;
  /** So many cards that they are heard as one stack, not card by card. */
  stack?: boolean;
  /** The sound its step names (sounds.ts). `hushed`: it is heard with the deal it belongs to, not by itself. */
  sound?: string | null;
  hushed?: boolean;
  /** v0.61: how it is shown (animations.ts, SHOWN): fast, or all of its cards at once. */
  animation?: number;
  cards: MovingCard[];
}

/** One stretch of a card's way that is drawn as one element: a card that burns and comes in elsewhere has two. */
export interface Act {
  /** When it begins, counted from the start of the step. */
  wait: number;
  start: Pose;
  legs: Leg[];
  /** It turns over, so long after it began (twice, when its face shows only on the way). */
  turns: { at: number, ms: number }[];
  /**
   * How it goes: it is not there any more afterwards. `nth` of `of`: so many burn in this step, no two the same way; this
   * one catches fire so long `after` the first.
   */
  vanish: { look: number, at: number, ms: number, nth?: number, of?: number, after?: number } | null;
  /** It comes into sight over so many milliseconds. */
  shows: number;
  /** When it hits the table hard. */
  hits: number | null;
  /** It lies under another card all the while. */
  unseen?: boolean;
  /** It is held up before the eyes: its shadow stays below on the table. `last`: it is the last one to go on. */
  near?: Eye & { last: boolean };
}

/** A card's whole way. */
export interface Way {
  acts: Act[];
  /** When it lies where it belongs. */
  lands: number;
  /** Cards in the air lie over each other in this order. */
  over: number;
}

/** The part of the table that can be seen, on the page. */
export interface Room {
  x: number;
  y: number;
  width: number;
  height: number;
}

const TURN_MS = 260;
/** Up to this many cards meet before they leave as one stack; more go straight to the pile, the nearest first. */
export const MEET_UP_TO = 8;
/** From so many cards on, the cards of one spread-out cell meet too. */
export const MEET_FROM = 3;
/** How many cards a shuffled pile is drawn with. */
export const WEAVE_OF = 12;

/** How long after each other the cards of one move set off. */
export const cardGap = (count: number) => Math.min(MOVE_MS.cardGap, MOVE_MS.cardBudget / Math.max(count, 1));
/** How long after each other cards are dealt. */
export const dealGap = (count: number) => Math.min(MOVE_MS.dealGap, MOVE_MS.dealBudget / Math.max(count, 1));
/** How long a card that picks up the others takes for each of them. */
export const pickEach = (count: number) => Math.min(MOVE_MS.pickEach, MOVE_MS.pickBudget / Math.max(count - 1, 1));

/**
 * Every card's way in one step. What the server counts on (MoveTiming.StepMs) groups the moves the same way: all that is
 * shown big together in one picture; for each cell they go to, those that are picked up, and those that meet (from
 * several cells, or several cards of a spread-out one, to a pile); every other card on its own.
 */
export function planStep(moves: Move[], room: Room): Map<MovingCard, Way> {
  const ways = new Map<MovingCard, Way>();
  // v0.61: those that are shown another way are planned for themselves; all begin together
  for (const alike of groups(moves, move => move.animation || SHOWN.usual)) {
    const {animation} = alike[0], share = shareOf(animation);
    const planned = animation === SHOWN.atOnce ? allAtOnce(alike) : planAlike(alike, room);
    planned.forEach((way, card) => ways.set(card, share === 1 ? way : scaled(way, share)));
  }
  const burns = [...ways.values()].flatMap(way => way.acts).filter(act => act.vanish?.look === LEAVES.burns);
  const lit = (act: Act) => act.wait + act.vanish!.at, first = Math.min(...burns.map(lit));
  burns.forEach((act, nth) => Object.assign(act.vanish!, {nth, of: burns.length, after: lit(act) - first}));
  return ways;
}

/** v0.61: every card sets off in the same moment and flies as ever (a whole board that is laid out at once). */
const allAtOnce = (moves: Move[]) =>
  new Map(moves.flatMap(move => move.cards.map((card, i): [MovingCard, Way] => [card, move.swap ? swapWay(card, i) : finish(card, 0, poseOf(card.from), [], i)])));

/** The same way in so much of its time. */
function scaled(way: Way, share: number): Way {
  const act = (a: Act): Act => ({
    ...a, wait: a.wait * share, shows: a.shows * share, hits: a.hits === null ? null : a.hits * share,
    legs: a.legs.map(leg => ({...leg, ms: leg.ms * share})), turns: a.turns.map(turn => ({at: turn.at * share, ms: turn.ms * share})),
    vanish: a.vanish && {...a.vanish, at: a.vanish.at * share, ms: a.vanish.ms * share},
  });
  return {...way, lands: way.lands * share, acts: way.acts.map(act)};
}

function planAlike(moves: Move[], room: Room): Map<MovingCard, Way> {
  const ways = new Map<MovingCard, Way>();
  const keep = (cards: MovingCard[], made: Way[]) => cards.forEach((card, i) => ways.set(card, made[i]));
  const travels = (move: Move) => move.cards[0]?.look.travels ?? 0;
  const cardsOf = (list: Move[]) => list.flatMap(move => move.cards);

  moves.filter(move => move.swap).forEach((move, i) => keep(move.cards, move.cards.map(card => swapWay(card, i))));
  const rest = moves.filter(move => !move.swap);
  const big = rest.filter(move => travels(move) === TRAVELS.shownBig);
  if (big.length) keep(cardsOf(big), shownBig(cardsOf(big), room));

  // Every action of the step sets off at once; within one, a move sets off after the one before it. A card that left on
  // the tap waits for nobody
  const setsOff = new Map<MovingCard, number>(), sets = (card: MovingCard, off: number) => setsOff.set(card, card.left ? 0 : off);
  for (const part of groups(rest, move => move.part)) {
    if (part.some(move => move.dealt)) {
      const round = dealtRound(part);
      round.forEach((card, nth) => sets(card, nth * dealGap(round.length)));
      continue;
    }
    const gap = Math.min(MOVE_MS.stagger, MOVE_MS.staggerBudget / part.length);
    part.forEach((move, i) => move.cards.forEach((card, k) => sets(card, i * gap + k * cardGap(move.cards.length))));
  }
  for (const to of groups(rest.filter(move => !big.includes(move)), move => move.to)) {
    const picked = cardsOf(to.filter(move => travels(move) === TRAVELS.picksUp));
    if (picked.length > 1) keep(picked, pickedUp(picked));
    let own = to.filter(move => travels(move) !== TRAVELS.picksUp || picked.length === 1);
    const together = own.filter(move => !travels(move) && !move.ownPlaces && !vanishes(move.cards[0]?.look));
    if (new Set(together.map(move => move.from)).size > 1 || together.some(move => move.spread && move.cards.length >= MEET_FROM)) {
      const cards = cardsOf(together);
      keep(cards, cards.length > MEET_UP_TO ? nearestFirst(cards) : met(cards));
      own = own.filter(move => !together.includes(move));
    }
    for (const move of own) keep(move.cards, move.cards.map((card, i) => finish(card, setsOff.get(card)!, poseOf(card.from), [], i)));
  }
  // What just appears on a pile comes in as one: only the card that ends on top is seen, the others lie under it
  for (const to of groups(moves.filter(move => !move.ownPlaces && meant(move.cards[0]?.look ?? {}).lands === LANDS.appears), move => move.to)) {
    const comeIn = cardsOf(to).map(card => ways.get(card)!), last = Math.max(...comeIn.map(way => way.acts[1].wait));
    for (const way of comeIn) {
      way.lands += last - way.acts[1].wait;
      way.acts[1].wait = last;
      way.acts[1].unseen = way !== comeIn[comeIn.length - 1];
    }
  }
  return ways;
}

/** As a dealer does it: a card for each hand, then the next round. */
function dealtRound(moves: Move[]): MovingCard[] {
  const rounds = Math.max(...moves.map(move => move.cards.length));
  return Array.from({length: rounds}, (_, k) => moves.flatMap(move => move.cards[k] ?? [])).flat();
}

/** A card of a hand that is being dealt: its place in the full hand (`to`, the `place`-th from its end), and when it lands. */
export interface DealtCard {
  to: Spot;
  place: number;
  lands: number;
}

/** Where a card lies from the moment (`at`) another one has landed. */
export interface MadeRoom extends Pose {
  at: number;
}

/**
 * v0.56: a hand dealt from nothing. Each card flies straight to where it belongs among those that are there by then, and
 * they make room for it: a hand of so many cards is the middle of the full one, closed up. The first of a card's places is
 * where it lands, the last one its place in the full hand. (Another way to deal is another function like this one.)
 */
export function fillHand(cards: DealtCard[]): MadeRoom[][] {
  const full = [...cards].sort((a, b) => a.place - b.place).map(card => poseOf(card.to));
  const steps = full.slice(1).map((to, i) => Math.hypot(to.x - full[i].x, to.y - full[i].y)), usual = [...steps].sort((a, b) => a - b)[steps.length >> 1];
  // (in several lines or spread about, no place lies between two others: every card goes to its own at once)
  if (!steps.length || steps.some(step => step > usual * 1.6 + 1)) return cards.map(card => [{...poseOf(card.to), at: card.lands}]);
  const landings = [...new Set(cards.map(card => card.lands))].sort((a, b) => a - b);
  return cards.map(card => landings.filter(at => at >= card.lands).map(at => {
    const there = cards.filter(one => one.lands <= at);
    return {...between(full, there.filter(one => one.place < card.place).length + (cards.length - there.length) / 2), at};
  }));
}

/** The place so far along a row of places: 1.5 = halfway from the second to the third. */
function between(places: Pose[], at: number): Pose {
  const low = places[Math.floor(at)], high = places[Math.ceil(at)], share = at % 1;
  const mix = (key: 'x' | 'y' | 'width' | 'rotate') => low[key] + (high[key] - low[key]) * share;
  return {x: mix('x'), y: mix('y'), width: mix('width'), rotate: mix('rotate')};
}

/** When the table goes dark, behind the cards of a step that are held up before the eyes (null: none is). */
export function darkness(ways: Iterable<Way>): Dark | null {
  return darkOf([...ways].flatMap(way => way.acts).filter(act => act.near));
}

/**
 * How each card is drawn before it sets off, so that a card that waits is never nowhere: the layer it lies on, or null
 * for not at all. A card that lies open lies there. A pile goes on being drawn by the table until its last card has left,
 * so a card of it is only drawn as it goes; but its top card lies over those that go from under it.
 */
export function waiting(moves: Move[], ways: Map<MovingCard, Way>): Map<MovingCard, number | null> {
  const lies = new Map<MovingCard, number | null>();
  for (const cell of groups(moves, move => move.from)) {
    const cards = cell.flatMap(move => move.cards), way = (card: MovingCard) => ways.get(card)!;
    const goes = (card: MovingCard) => way(card).acts[0].wait, first = Math.min(...cards.map(goes));
    for (const card of cards) {
      const covers = !card.place && goes(card) > first;
      lies.set(card, card.left ? FLYING + way(card).over : cell[0].spread ? 100 - (card.place ?? 0) : goes(card) === 0 ? FLYING + way(card).over
        : covers ? FLYING + Math.max(...cards.map(one => way(one).over)) : null);
    }
  }
  return lies;
}

/** Cards in the air lie over those that wait, in the order of their ways (Way.over). */
export const FLYING = 200;

function groups<T, K>(list: T[], key: (item: T) => K): T[][] {
  const found = new Map<K, T[]>();
  for (const item of list) found.set(key(item), [...found.get(key(item)) ?? [], item]);
  return [...found.values()];
}

/** It goes where it is (fades, burns, shatters) instead of flying on. */
function vanishes(look: MoveLook | undefined): boolean {
  return (look?.leaves ?? 0) > LEAVES.slides || look?.lands === LANDS.appears;
}

/**
 * What "automatic" comes to beside the other choices, where that is not the engine's usual way (then it stays 0): a card
 * that only appears where it lands fades where it lay, one that is gone just appears, and such cards don't meet first.
 */
export function meant(look: MoveLook): Required<{ [K in keyof MoveLook]: number }> {
  const leaves = look.leaves ?? 0, travels = look.travels ?? 0, lands = look.lands ?? 0;
  if (!vanishes(look)) return {leaves, travels, lands};
  return {leaves: leaves || LEAVES.fades, travels: travels || TRAVELS.each, lands: lands || LANDS.appears};
}

/** Many cards for one pile: straight to it, the nearest first. */
function nearestFirst(cards: MovingCard[]): Way[] {
  const far = (card: MovingCard) => Math.hypot(card.to.x - card.from.x, card.to.y - card.from.y);
  const order = cards.map((_, i) => i).sort((a, b) => far(cards[a]) - far(cards[b]));
  const gap = cardGap(cards.length);
  return cards.map((card, i) => finish(card, card.left ? 0 : order.indexOf(i) * gap, poseOf(card.from), [], i));
}

/** The cards meet in the middle of where they lie, wait a moment and leave as one stack. */
function met(cards: MovingCard[]): Way[] {
  const middle = {x: mean(cards.map(c => c.from.x)), y: mean(cards.map(c => c.from.y))};
  return cards.map((card, i) => {
    const legs: Leg[] = [
      {ms: MOVE_MS.gather, x: middle.x + i * 1.5, y: middle.y - i * 1.5, rotate: (i % 3 - 1) * 4, ease: 'inOut'},
      {ms: MOVE_MS.gathered},
    ];
    return finish(card, 0, poseOf(card.from), legs, i);
  });
}

/** The first card goes to each of the others and takes it along; then they go on together. */
function pickedUp(cards: MovingCard[]): Way[] {
  // (from a pile it is the top one that goes: the others lie under it)
  const first = cards.find(card => card.picks) ?? cards.filter(card => card.from.x === cards[0].from.x && card.from.y === cards[0].from.y)
    .reduce((top, card) => (card.place ?? 0) < (top.place ?? 0) ? card : top);
  const route = shortestRound(first.from, cards.filter(card => card !== first));
  // The cards of one pile are taken together
  const stops = groups(route, card => `${card.from.x} ${card.from.y}`), each = pickEach(stops.length + 1);
  const rounds: Leg[] = [{ms: MOVE_MS.pickLift, width: first.from.width * 1.12, ease: 'out'}];
  for (const [card] of stops) {
    rounds.push({ms: each * .78, x: card.from.x, y: card.from.y - card.from.height * .06, rotate: card.from.rotate * .4, ease: 'inOut'});
    rounds.push({ms: each * .22});
  }
  // The one that picks up lies on top of those it took
  const ways = new Map<MovingCard, Way>([[first, finish(first, 0, poseOf(first.from), rounds, cards.length)]]);
  route.forEach((card, k) => {
    const stop = stops.findIndex(taken => taken.includes(card)), met = MOVE_MS.pickLift + each * (stop + .78);
    const aside = {x: (k % 2 ? -1 : 1) * (3 + k * 1.2), y: 3 + k * 1.6, rotate: (k % 3 - 1) * 5};
    const legs: Leg[] = [{ms: each * .22, x: card.from.x + aside.x, y: card.from.y + aside.y - card.from.height * .06, rotate: aside.rotate, width: first.from.width * 1.12, ease: 'out'}];
    for (const leg of rounds.slice(3 + 2 * stop)) {
      legs.push(leg.x === undefined ? leg : {...leg, x: leg.x + aside.x, y: leg.y! + aside.y, rotate: aside.rotate});
    }
    ways.set(card, finish(card, met, poseOf(card.from), legs, cards.length - 1 - k));
  });
  return cards.map(card => ways.get(card)!);
}

/** Every card comes up before the eyes, over the middle of the table, stays a moment and goes on. */
function shownBig(cards: MovingCard[], room: Room): Way[] {
  const eye: Eye = {x: room.x + room.width / 2, y: room.y + room.height / 2, size: cards[0].from.width};
  const held = heldUp(cards.map(card => ({from: card.from, burns: card.look.leaves === LEAVES.burns})), eye, room);
  return cards.map((card, i) => {
    const way = finish(card, 0, poseOf(card.from), [held[i].up], i, held[i]);
    way.acts[0].near = {...eye, last: i === cards.length - 1};
    return way;
  });
}

/** From where the travelling ended: how the card goes from there and how it comes in. `held`: it is up before the eyes by then. */
function finish(card: MovingCard, wait: number, start: Pose, before: Leg[], over: number, held?: HeldUp): Way {
  const {leaves, lands} = meant(card.look);
  const travelled = lengthOf(before);
  const from = endOf(start, before), to = poseOf(card.to);
  const gone = vanishes(card.look);
  // Its face shows as early as it may (it turns up while it travels) and goes down as late as it can
  const shown = travelled ? card.way ?? (card.lies || card.lands) : card.lands;
  const turns = (at: number, last: boolean) => [
    ...(travelled && card.lies !== shown ? [{at: 40, ms: TURN_MS}] : []),
    ...(last && (travelled ? shown : card.lies) !== card.lands ? [{at, ms: TURN_MS}] : []),
  ];
  const act = (a: Partial<Act>): Act => ({wait, start, legs: before, turns: [], vanish: null, shows: 0, hits: null, ...a});
  if (gone) {
    const kind = leaves > LEAVES.slides ? leaves : LEAVES.fades;
    const ms = vanishMs(kind);
    // Sliding off while it fades, the card goes towards where it lands
    const away: Leg[] = leaves === LEAVES.slides ? [{ms, ...towards(from, to, 1.1), ease: 'in'}] : [held?.hang(ms) ?? {ms}];
    const first = act({legs: [...before, ...away], turns: turns(0, false), vanish: {look: kind, at: travelled, ms}});
    const again = wait + travelled + ms;
    const second = act({wait: again, ...comingIn(from, to, lands)});
    return {acts: [first, second], lands: again + lengthOf(second.legs), over};
  }
  const slideOff = card.offPile && !before.length;
  const legs = [...before];
  if (slideOff) legs.push({ms: MOVE_MS.slideOff, ...towards(from, to, .36), ease: 'in'});
  const flight: Leg = {ms: MOVE_MS.slide, ...to, ease: 'out', rise: 22, swell: 1.08, tilt: (to.x >= from.x ? 1 : -1) * 5};
  if (lands === LANDS.slams) {
    const above = {...to, width: to.width * 1.6, y: to.y - to.width * .3};
    legs.push(held?.down(above) ?? {...flight, ...above, swell: 1}, ...fall(to));
  } else {
    legs.push(held?.down(to) ?? flight);
  }
  const total = lengthOf(legs);
  return {
    acts: [act({
      legs, turns: turns(slideOff ? MOVE_MS.slideOff * .7 : travelled, true),
      hits: lands === LANDS.slams ? total - SETTLE_MS : null,
    })],
    lands: wait + total, over,
  };
}

const SETTLE_MS = 90;

/** From above its place: it hangs a moment, falls and settles. */
function fall(to: Pose): Leg[] {
  return [
    {ms: MOVE_MS.slam - SETTLE_MS - 100},
    {ms: 100, ...to, width: to.width * .95, ease: 'in'},
    {ms: SETTLE_MS, ...to, ease: 'out'},
  ];
}

/** A card that was gone comes in at its place. */
function comingIn(from: Pose, to: Pose, lands: number): Pick<Act, 'start' | 'legs' | 'shows' | 'hits'> {
  if (lands === LANDS.slams) {
    const legs = fall(to);
    return {start: {...to, y: to.y - to.width * .3, width: to.width * 1.8}, legs, shows: 90, hits: lengthOf(legs) - SETTLE_MS};
  }
  if (lands === LANDS.slides) {
    const back = towards(to, from, 1.2);
    return {start: {...to, ...back}, legs: [{ms: MOVE_MS.appear, ...to, ease: 'out'}], shows: MOVE_MS.appear * .6, hits: null};
  }
  return {start: {...to, width: to.width * .7}, legs: [{ms: MOVE_MS.appear, ...to, ease: 'out'}], shows: MOVE_MS.appear * .7, hits: null};
}

export function vanishMs(leaves: number): number {
  return leaves === LEAVES.burns ? MOVE_MS.burn : leaves === LEAVES.shatters ? MOVE_MS.shatter : MOVE_MS.fade;
}

/** Two cards change places on opposite sides of the way between them. */
function swapWay(card: MovingCard, over: number): Way {
  const wait = 0;
  const to = poseOf(card.to);
  const far = Math.hypot(to.x - card.from.x, to.y - card.from.y);
  return {
    acts: [{
      wait, start: poseOf(card.from), legs: [{ms: MOVE_MS.swap, ...to, ease: 'inOut', bow: Math.min(far * .28, card.from.width * .9), swell: 1.06}],
      turns: card.lies !== card.lands ? [{at: MOVE_MS.swap * .2, ms: MOVE_MS.swap * .6}] : [], vanish: null, shows: 0, hits: null,
    }],
    lands: wait + MOVE_MS.swap, over,
  };
}

/** A pile shuffles: its two halves go apart (both on the table), then the cards weave back, one from each side. */
export function weaveWays(pile: Spot, count = WEAVE_OF, room?: Room): Way[] {
  const apart = pile.width * .64, half = pile.width * .6;
  const aside = !room ? 0 : Math.max(0, room.x + apart + half - pile.x) - Math.max(0, pile.x + apart + half - room.x - room.width);
  // As thick as the pile is drawn (pileEdge): the lower a card, the further down its edge
  const deep = pile.height * .045 / count, down = (place: number) => pile.y + (count - 1 - place) * deep;
  const middle = Math.floor(count / 2), back = 220, gap = (MOVE_MS.weave - back) / Math.max(count - 1, 1);
  return Array.from({length: count}, (_, i) => {
    const left = i < middle, nth = left ? i : i - middle, place = Math.min(left ? nth * 2 : nth * 2 + 1, count - 1);
    const start: Pose = {...poseOf(pile), x: pile.x, y: down(i)};
    return {
      acts: [{
        wait: 0, start, turns: [], vanish: null, shows: 0, hits: null,
        legs: [
          {ms: MOVE_MS.split, x: pile.x + aside + (left ? -1 : 1) * apart, y: down(nth + middle), rotate: pile.rotate + (left ? -7 : 7), ease: 'inOut'},
          {ms: place * gap},
          {ms: back, x: pile.x, y: down(place), rotate: pile.rotate, ease: 'out', rise: 10},
        ],
      }],
      lands: MOVE_MS.split + place * gap + back, over: place,
    };
  });
}

/** A point so many card widths from a pose towards another. */
function towards(from: Pose, to: Pose, widths: number): { x: number, y: number } {
  const dx = to.x - from.x, dy = to.y - from.y, far = Math.hypot(dx, dy) || 1;
  const step = Math.min(from.width * widths, far * .5);
  return {x: from.x + dx / far * step, y: from.y + dy / far * step};
}

/** The others in the order that keeps the way round them short: always the nearest next. */
function shortestRound(start: Spot, others: MovingCard[]): MovingCard[] {
  const left = [...others], round: MovingCard[] = [];
  let at: { x: number, y: number } = start;
  while (left.length) {
    const far = (card: MovingCard) => Math.hypot(card.from.x - at.x, card.from.y - at.y);
    left.sort((a, b) => far(a) - far(b) || (a.place ?? 0) - (b.place ?? 0));
    round.push(left.shift()!);
    at = round[round.length - 1].from;
  }
  return round;
}

const mean = (numbers: number[]) => numbers.reduce((sum, n) => sum + n, 0) / Math.max(numbers.length, 1);

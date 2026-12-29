import {SHOWN} from '../../shared/card-moves/animations';
import {cardsOnTable} from '../../shared/card-moves/pile';
import {GLIDE_MS} from '../../shared/card-moves/timing';
import {pileCard, placedAt, placeInPile} from './cards-on-board';
import {CardMotionKind, type CardMotion, type CellCards} from './classes/game';

/** A step that waited longer than this to be drawn is behind the game: it takes a little less time, until it no longer is. */
const SPARE_MS = 40;
/** Seen so much too late a card sets off where it stands; less is made up for on the way, which nobody sees. */
const LATE_MS = 25;

/** A place on the board, in parts of the board's width: the board may move or take another size meanwhile. */
interface Point {
  x: number;
  y: number;
  width: number;
}

/** Where a card is at a moment of the page's clock (performance.now). */
interface Stop extends Point {
  at: number;
}

/** One card's way in what is drawn next: where it sets off, and the cells it goes to with the time for each. */
interface Way {
  card: number | null;
  /** The cell it lay in, and its place there. */
  from: number;
  left: number;
  /** It goes on from this one's end (null: it sets off when it is drawn). */
  after: InAir | null;
  start: Point;
  legs: { to: number, ms: number, update: number }[];
  /** Its place in a spread-out cell (null: it goes to a pile, whose cards say where it lies once they are drawn). */
  place: number | null;
}

interface InAir {
  cellId: number;
  cell: HTMLElement;
  /** Its place there: from the top of a pile, or in a spread-out cell. */
  place: number;
  pile: boolean;
  card: number | null;
  el: HTMLElement;
  frames: Keyframe[];
  run: Animation;
  stops: Stop[];
  passed: Passed[];
}

/** A card that lay on a place where one comes, and a picture of it. */
interface Lay {
  card: number;
  el: HTMLElement;
}

/** A place on a card's way that changed before the card got there: until then what lay there is seen (pictures of it), and what is new there is not. */
interface Passed {
  lies: HTMLElement[];
  runs: Animation[];
}

/** The board as it is drawn now. */
export interface GlideBoard {
  el: HTMLElement;
  cell(id: number): HTMLElement | null;
  /** The cards of a cell, as they are drawn at that moment. */
  lies(id: number): CellCards | undefined;
  /** Where a card is seen that this player took from that place (held, or on its way since a tap). */
  taken(cell: number, place: number): DOMRect | null;
}

/**
 * What a card that is turned over was called for this player, and is from now on: a face-down one has no name. (The server names
 * it either way: whoever sees it turn knows its face. Null: one that lies unseen under others.)
 */
const namesOf = (m: CardMotion) => m.kind !== CardMotionKind.Flip || !m.card?.id ? null : m.faceUp ? {was: null, is: m.card.id} : {was: m.card.id, is: null};

export const isGlide = (m: CardMotion) => m.animation === SHOWN.glide && m.to !== null && m.to !== undefined && m.to !== m.from;

/**
 * How long the way of a step takes that is `behind` ms behind the game: the step's own time, or less until it has caught up.
 * Slowly, so nobody sees it and the next late step finds some time to spare; faster when it is half a step or more.
 */
export const wayMs = (ms: number, behind: number) => ms - Math.max(0, Math.min(behind - SPARE_MS, ms * (behind > ms / 2 ? .2 : .05)));

/**
 * v0.61: cards that glide (animation Glide). For the game such a card is at its new place at once, and here too: the real card
 * lies in its new cell, so a tap on it or on the cell counts, and is only drawn on its way there, at an even speed. The browser
 * moves it by itself, also while the page is busy with the next table.
 *
 * The next step of a timer is drawn a moment before this one's cards arrive (wait), and their next way is added to the one they
 * are on, on the same clock: however long the drawing took, a card neither stops nor jumps. A place it has yet to come to is seen
 * as it was until then (Passed), so nothing shows before a card that hides it, and nothing is gone before a card covers it.
 */
export class Glides {
  private air: InAir[] = [];
  /** From beginning to draw a table until it is seen, and from its last change on, in ms as measured (one slow time counts more than a quick one). */
  private draws = 30;
  private paints = 15;

  /** So many ms the next table waits (0: draw it now): until the cards it lets go on are nearly there. Nothing else waits for a card that glides. */
  wait(motions: CardMotion[], still: boolean, now = performance.now()): number {
    const goOn = this.air.filter(one => motions.some(m => isGlide(m) && m.glideMs && m.from === one.cellId));
    let left = Math.max(0, ...goOn.map(one => endOf(one) - this.draws - now));
    if (still && this.air.length) {
      // (nothing to watch in it, and the next step is due: drawn first, it would make that one late)
      const due = Math.min(...this.air.map(one => endOf(one) - this.draws - now));
      if (due > 0 && due < this.draws) left = due;
    }
    return left > 3 ? left : 0;
  }

  /**
   * Called before the table is drawn with these moves done (of one update, or of several that are drawn as one). Call what it
   * gives right after: the cards set off. `behind`: how long the last update waited. `goesOn`: a card still on its way gets
   * there first (else it turns off from where it is).
   */
  leave(updates: CardMotion[][], board: GlideBoard, speed: number, behind: number, goesOn: boolean): () => void {
    const began = performance.now(), ways: Way[] = [], frame = board.el.getBoundingClientRect();
    const boxOf = (id: number): Point | null => {
      const cell = board.cell(id);
      return cell && pointOf(pileCard(cell, 0) ?? cell, frame);
    };
    // A card that was put in the place of one still on its way there goes on in its stead: a head that turns is another card. (One that goes
    // where nobody may look has no name: its place tells. One that came in this very step has no place: -1)
    const takesOver = (one: InAir, card: number | null) => !!card && !!one.card && !cardsOnTable(board.lies(one.cellId)).some(lies => lies.id === card) &&
      updates.flat().some(m => m.kind === CardMotionKind.Move && m.from === one.cellId && cardsOf(m).some(gone => gone.card ? gone.card === one.card : gone.left === one.place));
    updates.forEach((motions, update) => motions.forEach(m => {
      const names = namesOf(m);
      // Turned over where it has just come to: it goes there all the same
      if (names) {
        const way = [...ways].reverse().find(one => lastOf(one.legs).to === m.from && one.card === names.was && (one.place ?? 0) === (m.index ?? 0));
        if (way) way.card = names.is;
      }
      if (!isGlide(m)) return;
      const ms = m.glideMs || GLIDE_MS * speed, to = m.to!, given = new Set<Way>();
      for (const {place, card, left} of cardsOf(m)) {
        const before = ways.find(way => !given.has(way) && way.legs[way.legs.length - 1].to === m.from && way.card === card);
        if (before) {
          before.legs.push({to, ms, update});
          before.place = place;
          given.add(before);
          continue;
        }
        const cell = board.cell(m.from), held = board.taken(m.from, left);
        if (!cell) continue;
        const there = this.air.filter(one => one.cellId === m.from);
        const after = held ? null : there.find(one => card && one.card ? one.card === card : one.place === left) ?? there.find(one => (left < 0 || one.place === left) && takesOver(one, card)) ?? null;
        const seen = placedAt(cell, left) ?? pileCard(cell, left);
        const start = held ? middleOf(held, held.width, frame) : after ? placeAt(after.stops, began + this.draws) : seen ? pointOf(seen, frame) : boxOf(m.from)!;
        const way = {card, from: m.from, left, after: goesOn ? after : null, start, legs: [{to, ms, update}], place};
        ways.push(way);
        given.add(way);
      }
    }));
    if (!ways.length) return () => undefined;
    const over = new Map(ways.flatMap(way => way.legs.map(leg => [leg.to, boxOf(leg.to)])));
    // What is seen on a pile until the card covers it (one that glides away from there in the same moment isn't)
    const lay = new Map(ways.filter(way => way.place === null).map(way => way.legs[way.legs.length - 1].to)
      .map(id => [id, layOn(board.cell(id), board.lies(id), ways.filter(way => way.from === id))]));
    // The same of the places they pass: the one a card has yet to come to while it already goes on, and those between two steps drawn as one
    const was = new Map(ways.flatMap(way => [...way.after ? [way.after.cellId] : [], ...way.legs.slice(0, -1).map(leg => leg.to)])
      .map(id => [id, [...stillLying(board.cell(id)), ...layOn(board.cell(id), board.lies(id),
        ways.filter(way => way.from === id).flatMap(way => way.after ? [way, {card: way.after.card, left: way.after.place}] : [way]))]]));

    return () => {
      const drawn = performance.now(), touched = new Set(ways.flatMap(way => [...way.legs.map(leg => leg.to), way.after?.cellId]));
      this.land(one => touched.has(one.cellId));
      const now = board.el.getBoundingClientRect();
      const set = ways.flatMap(way => {
        const cellId = way.legs[way.legs.length - 1].to, cell = board.cell(cellId), pile = way.place === null;
        const place = way.place ?? placeInPile(board.lies(cellId), way.card), el = cell && place >= 0 ? (pile ? pileCard : placedAt)(cell, place) : null;
        return cell && el ? [{way, cellId, cell, pile, place, el, end: pointOf(el, now)}] : [];
      });
      for (const id of new Set(set.map(one => one.cellId))) leaveLying(board.cell(id)!, lay.get(id) ?? [], board.lies(id));
      for (const {way, cellId, cell, pile, place, el, end} of set) {
        const joins = way.after && endOf(way.after) > drawn + this.paints - LATE_MS ? way.after.stops : null;
        const first = joins ? joins.slice(Math.max(0, joins.findIndex((stop, i) => stop.at > drawn || i === joins.length - 1) - 1)) : [{...(way.after ? lastOf(way.after.stops) : way.start), at: drawn}];
        const stops = [...first, ...stopsOf(way, lastOf(first), id => id === cellId ? end : over.get(id) ?? end, behind)];
        cell.dataset['glides'] = '';
        const frames = framesOf(stops, end, el), run = el.animate(frames, timingOf(stops));
        const passes = way.legs.slice(0, -1).map((leg, i) => ({id: leg.to, at: stops[first.length + i].at}));
        if (joins) passes.unshift({id: way.after!.cellId, at: endOf(way.after!)});
        const passed = passes.filter(({id, at}, i) => at > stops[0].at && !set.some(other => other.cellId === id) && passes.findIndex(other => other.id === id) === i)
          .map(({id, at}) => asItWas(board.cell(id), was.get(id) ?? [], board.lies(id), at - stops[0].at, joins ? stops[0].at : null));
        const one: InAir = {cellId, cell, place, pile, card: way.card, el, frames, run, stops, passed};
        if (joins) run.startTime = stops[0].at;
        else void run.ready.then(() => {
          const later = Number(run.startTime ?? drawn) - stops[0].at;
          one.stops = stops.map(stop => ({...stop, at: stop.at + later}));
        }).catch(() => undefined);
        this.ends(one);
        this.air.push(one);
      }
      requestAnimationFrame(() => setTimeout(() => {
        const seen = performance.now();
        this.draws = measured(this.draws, seen - began);
        this.paints = measured(this.paints, seen - drawn);
      }));
    };
  }

  /**
   * Called before the table is drawn with the turns of this step done: a card that is turned over on its way is still the same
   * card, whatever it is called now. Call what it gives right after: a spread-out cell draws the other side as a new card.
   */
  turn(motions: CardMotion[]): () => void {
    const turned = motions.flatMap(m => {
      const names = namesOf(m), here = (other: CardMotion) => other.kind === CardMotionKind.Move && (other.from === m.from || other.to === m.from);
      // (where cards come and go in the same step its place says nothing: `leave` knows those)
      const one = names && !motions.some(here) ? this.air.find(card => card.cellId === m.from && card.place === m.index && card.card === names.was) : null;
      if (one) one.card = names!.is;
      return one ?? [];
    });
    return () => {
      for (const one of turned) {
        const el = this.air.includes(one) ? (one.pile ? pileCard : placedAt)(one.cell, one.place) : null;
        if (!el || el === one.el) continue;
        const run = el.animate(one.frames, timingOf(one.stops));
        run.startTime = one.run.startTime ?? one.stops[0].at;
        one.run.cancel();
        Object.assign(one, {el, run});
        this.ends(one);
      }
    };
  }

  /** What is drawn for the card at this place, with its middle at `from` on the screen (while it turns over), goes the card's way with it. */
  along(cellId: number, place: number, el: HTMLElement, from: { x: number, y: number }): Animation | null {
    const one = this.air.find(card => card.cellId === cellId && card.place === place), board = one?.cell.parentElement?.getBoundingClientRect();
    if (!one || !board) return null;
    const frames = one.stops.map(stop => ({
      offset: partOf(stop, one.stops),
      translate: `${(board.left + stop.x * board.width - from.x).toFixed(1)}px ${(board.top + stop.y * board.width - from.y).toFixed(1)}px`,
    }));
    const run = el.animate(frames, {...timingOf(one.stops), fill: 'both'});
    run.startTime = one.stops[0].at;
    return run;
  }

  private ends(one: InAir) {
    const {run} = one;
    run.finished.then(() => this.land(other => other === one && other.run === run)).catch(() => undefined);
  }

  /** The table is drawn anew: a card that lies somewhere else now, or nowhere, is no longer on its way to where it was. */
  keep(cells: CellCards[]) {
    if (!this.air.length) return;
    const now = new Map(cells.map(cell => [cell.id, cell]));
    this.land(({cellId, card, place, pile}) => {
      const cell = now.get(cellId), there = cardsOnTable(cell);
      // (a spread-out cell's cards keep their elements wherever they lie in it, a pile's places keep theirs)
      return !!cell && (!card ? there.length <= place : pile ? there[place]?.id !== card : !there.some(one => one.id === card));
    });
  }

  /** They are simply where they go. */
  land(which: (one: InAir) => boolean = () => true) {
    const landed = this.air.filter(which);
    if (!landed.length) return;
    this.air = this.air.filter(one => !landed.includes(one));
    for (const {cell, run, passed} of landed) {
      run.cancel();
      for (const {lies, runs} of passed) {
        runs.forEach(one => one.cancel());
        lies.forEach(one => one.remove());
      }
      if (this.air.some(one => one.cell === cell)) continue;
      cell.querySelectorAll(':scope > [data-under]').forEach(one => one.remove());
      delete cell.dataset['glides'];
    }
  }
}

const lastOf = <T>(list: T[]): T => list[list.length - 1];
const endOf = (one: InAir) => lastOf(one.stops).at;
const timingOf = (stops: Stop[]): KeyframeAnimationOptions => ({duration: lastOf(stops).at - stops[0].at, easing: 'linear', fill: 'backwards'});
/** How much of the whole way is behind it there. */
const partOf = (stop: Stop, stops: Stop[]) => stop === lastOf(stops) ? 1 : (stop.at - stops[0].at) / (lastOf(stops).at - stops[0].at || 1);
const measured = (before: number, now: number) => before + (Math.min(400, now) - before) * (now > before ? .5 : .1);

function middleOf(r: DOMRect, width: number, board: DOMRect): Point {
  return {x: (r.left + r.width / 2 - board.left) / board.width, y: (r.top + r.height / 2 - board.top) / board.width, width: width / board.width};
}

/** Where a card lies (an empty cell: where one would lie, 3:4). A turned one is as wide as it is unturned. */
function pointOf(el: HTMLElement, board: DOMRect): Point {
  const r = el.getBoundingClientRect();
  return middleOf(r, el.dataset['cellId'] ? Math.min(r.width, r.height * 3 / 4) : el.offsetWidth, board);
}

/** Where a card is at that moment. */
export function placeAt(stops: Stop[], at: number): Point {
  const next = stops.findIndex(stop => stop.at > at);
  if (next < 0) return lastOf(stops);
  if (next === 0) return stops[0];
  const [a, b] = [stops[next - 1], stops[next]], part = (at - a.at) / (b.at - a.at);
  return {x: a.x + (b.x - a.x) * part, y: a.y + (b.y - a.y) * part, width: a.width + (b.width - a.width) * part};
}

/** The rest of a way from there on: each update's moves of the card share its time, by how far they go. */
function stopsOf(way: Way, from: Stop, place: (cell: number) => Point, behind: number): Stop[] {
  const stops: Stop[] = [], last = lastOf(way.legs), waits = way.legs.filter((leg, i) => leg.update !== last.update && leg.update !== way.legs[i + 1]?.update).reduce((sum, leg) => sum + leg.ms, 0);
  let at = from.at, was: Point = from;
  for (const update of new Set(way.legs.map(leg => leg.update))) {
    const legs = way.legs.filter(leg => leg.update === update).map(leg => place(leg.to)), ms = wayMs(way.legs.find(leg => leg.update === update)!.ms, behind + waits);
    const far = legs.map((to, i) => distance(i ? legs[i - 1] : was, to)), all = far.reduce((sum, one) => sum + one, 0);
    let gone = 0;
    legs.forEach((to, i) => {
      gone += far[i];
      stops.push({...to, at: at + ms * (all ? gone / all : (i + 1) / legs.length)});
    });
    at += ms;
    was = lastOf(legs);
  }
  return stops;
}

const distance = (a: Point, b: Point) => Math.hypot(a.x - b.x, a.y - b.y);

/** In parts of the card's own size, so a board that takes another size on the way changes nothing. (One that is lifted, because it can be played, stays lifted.) */
function framesOf(stops: Stop[], end: Point, el: HTMLElement): Keyframe[] {
  const width = end.width || 1, tall = el.offsetHeight / (el.offsetWidth || 1) || 4 / 3;
  const [right = '0%', down = '0%'] = getComputedStyle(el).translate.split(' ').map(one => one === 'none' ? '0%' : one);
  const sizes = stops.some(stop => Math.abs(stop.width / width - 1) > .02);
  return stops.map(stop => ({
    offset: partOf(stop, stops),
    translate: `calc(${right} + ${((stop.x - end.x) / width * 100).toFixed(2)}%) calc(${down} + ${((stop.y - end.y) / width / tall * 100).toFixed(2)}%)`,
    ...(sizes ? {scale: (stop.width / width).toFixed(3)} : {}),
  }));
}

/** The cards of a move that may be seen where it goes, with their places here and there. Of a pile's: its last one, which ends on top, and those that have a name for this player. */
function cardsOf(m: CardMotion): { place: number | null, card: number | null, left: number }[] {
  const leaves = (nth: number) => m.places?.[nth] ?? nth;
  if (m.landsAt) return m.landsAt.map((place, i) => ({place, card: m.cards?.[i]?.id || null, left: leaves(i)}));
  if (m.cards) return m.cards.map((card, i) => ({place: null, card: card.id || null, left: leaves(i)})).filter(({card}, i, all) => card || i === all.length - 1);
  return [{place: null, card: m.card?.id || null, left: m.places?.[m.places.length - 1] ?? 0}];
}

/** Pictures of the cards seen on a pile, from the top down, without those that set off there. */
function layOn(cell: HTMLElement | null, pile: CellCards | undefined, away: { card: number | null, left: number }[]): Lay[] {
  if (!cell || pile?.cards) return [];
  return cardsOnTable(pile).flatMap((card, place) => {
    const el = away.some(one => one.card ? one.card === card.id : one.left === place) ? null : pileCard(cell, place);
    if (!el) return [];
    const copy = el.cloneNode(true) as HTMLElement;
    copy.setAttribute('aria-hidden', 'true');
    copy.dataset['under'] = `${card.id}`;
    copy.style.zIndex = '';
    return [{card: card.id, el: copy}];
  });
}

/** The pictures that already lie on a cell until a card has covered it, from the top down. */
const stillLying = (cell: HTMLElement | null): Lay[] =>
  Array.from(cell?.querySelectorAll<HTMLElement>(':scope > [data-under]') ?? [], el => ({card: Number(el.dataset['under']), el})).reverse();

/** Of what lay there, what is no longer seen now stays until the card that comes has covered it. */
function leaveLying(cell: HTMLElement, lay: Lay[], pile: CellCards | undefined): HTMLElement[] {
  const now = cardsOnTable(pile), stay = lay.filter(({card}) => !now.some((one, place) => card ? one.id === card : place > 0 && !one.id)).map(one => one.el);
  stay.forEach(el => cell.insertBefore(el, cell.firstChild));
  return stay;
}

/**
 * This cell is seen for so many ms as it was before the table was drawn. The browser ends it, on the clock of the card that gets
 * there then (`since`: when that one set off; null: now).
 */
function asItWas(cell: HTMLElement | null, was: Lay[], pile: CellCards | undefined, ms: number, since: number | null): Passed {
  if (!cell) return {lies: [], runs: []};
  const fresh = pile?.cards ? [] : cardsOnTable(pile).flatMap((card, place) => was.some(one => card.id ? one.card === card.id : !one.card) ? [] : pileCard(cell, place) ?? []);
  const lies = leaveLying(cell, was, pile), runs = fresh.map(el => el.animate([{opacity: 0}, {opacity: 0}], {duration: ms}));
  for (const el of lies) {
    const run = el.animate([{opacity: 1}, {opacity: 0}], {duration: ms, easing: 'step-end', fill: 'forwards'});
    run.finished.then(() => el.remove()).catch(() => undefined);
    runs.push(run);
  }
  if (since !== null) runs.forEach(run => run.startTime = since);
  return {lies, runs};
}

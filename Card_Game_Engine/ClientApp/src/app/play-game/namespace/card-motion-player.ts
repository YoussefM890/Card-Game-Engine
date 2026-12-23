import {CardMotion, CardMotionKind, CellCards, TableStepView} from "./classes/game";
import {ResolvedAppearance} from "../../shared/services/theme.service";
import {buildFaceElement, buildOwnBackElement} from "../../_reusable-components/card/card-visuals";
import {Card} from "./classes/card";
import {drawValuesOn, ownIds} from "../../shared/card-values/card-values";
import {roomCardShows} from "../../shared/card-values/card-shows";

/*
 * Timing, in milliseconds at normal speed. The server works out the same durations (Models/Global/Classes/
 * CardMotion.cs, MotionTiming) to let bots wait until people have seen the moves: keep the two together.
 */
const SLIDE_MS = 380;
const STAGGER_MS = 70;
/** The longest a step's moves take to set off one after another (a 36-card deal). */
const STAGGER_BUDGET_MS = 1500;
/** Between two cards of one move, and the longest all of them take to set off (a whole hand still lands quickly). */
const CARD_GAP_MS = 40;
const CARD_BUDGET_MS = 400;
const SHUFFLE_MS = 520;
/** A card turning over where it lies (Turn Cards). */
const FLIP_MS = 420;
/** Cards changing places in a cell (Sort Cards): they slide by themselves (cell-cards), the next step waits. */
const SORT_MS = 420;
/** How far a shuffled fan closes: 1 would stack every card exactly on the middle. */
const CLOSE = 0.8;
/** A move to a pile of more cards than this sounds as one stack, not card by card. */
const STACK_OF = 3;
/** A card in the air is this much bigger than on the table, and settles as it lands. */
const LIFT = 1.1;

/** What the moving cards say (the sound service); left out, they move in silence. */
export interface MotionSounds {
  play(event: 'card.slide' | 'card.place' | 'card.gather' | 'card.shuffle', delayMs?: number): void;

  /** Drops what was to sound later: the cards were landed at once. */
  hush(): void;
}

/** The table the moves are played on (the play screen). */
export interface MotionTable {
  /** The element the board is drawn in. */
  board(): HTMLElement | null;

  /** A cell's cards as the board shows them now. */
  cell(id: number): CellCards | undefined;

  /** Draws these cells with these cards, at once. */
  show(cells: CellCards[]): void;

  /** From here on every card keeps showing the values it shows now (v0.55), until they are let go: then they change. */
  holdValues(): void;
  releaseValues(slower: number, atOnce?: boolean): void;

  /** Nothing is in the air: the board may take a new size now (a message wants room), never under a flying card. */
  settle(): Promise<void>;
}

/** "slow" / "normal" / "fast" as a time multiplier (same as the server). */
export function speedFactor(speed: string | null | undefined): number {
  return speed === 'slow' ? 1.6 : speed === 'fast' ? 0.55 : 1;
}

/**
 * Plays an update step by step on a board that is true at every step (v0.55). The board starts as it was before the
 * update; the server sends what each step changed (TableStepView). For each step, one action of the rule chain:
 * - see where the cards that move are now, draw the board as this step leaves it, then fly every moved card in one
 *   layer over the page from where it was to where it is; its real card stays hidden until it lands;
 * - a spread-out cell (fan, row, scatter, ...) changes at once: its other cards slide to their new places by
 *   themselves (cell-cards), and an arriving card already has its place there. A pile shows one card only, so it
 *   changes when its last card has left it or landed on it;
 * - cards turned over turn where they lie, a shuffled cell shuffles, sorted cards slide, a Pause holds still;
 * - values on cards (health, attack) change once the step's cards have landed;
 * - the board only changes its size between two steps (settle).
 * So nothing on the table ever shows something that only happens later. Cards fly face up only when this player sees
 * them where they land, else as they looked where they lay. Cells are found by data-cell-id: a turned board works too.
 */
export class CardMotionPlayer {
  private running = new Set<Animation>();
  private sleeps = new Set<() => void>();
  /** Real cards hidden while a copy of them flies or turns. */
  private hidden = new Set<HTMLElement>();
  /** The one layer everything in the air is drawn in, over the page. */
  private layer: HTMLElement | null = null;
  /** Where the board's first cell stood when the step's cards took off. */
  private stood: DOMRect | null = null;
  private skipping = false;
  private order = 0;

  constructor(private table: MotionTable, private sounds: MotionSounds | null = null) {
  }

  /** The whole board stands somewhere else on the page now: what is in the air goes with it. */
  follow() {
    const now = this.table.board()?.querySelector('[data-cell-id]')?.getBoundingClientRect();
    if (!this.layer || !this.stood || !now) return;
    this.layer.style.translate = `${now.left - this.stood.left}px ${now.top - this.stood.top}px`;
  }

  /** Ends whatever is playing at once; the caller then shows the board as it ends. */
  finish() {
    this.skipping = true;
    this.sounds?.hush();
    this.running.forEach(a => a.finish());
    [...this.sleeps].forEach(wake => wake());
    this.table.releaseValues(1, true);
    this.clear();
  }

  /**
   * Plays an update; onStep(step) is called after each step has played. Resolves when everything has landed (or
   * finish() was called).
   */
  async play(motions: CardMotion[], steps: TableStepView[], look: ResolvedAppearance, speed: number,
             onStep: (step: number) => void = () => undefined): Promise<void> {
    this.skipping = false;
    for (const step of stepsOf(motions, steps)) {
      const board = this.table.board();
      if (!board || this.skipping) break;
      await this.table.settle();
      if (this.skipping) break;
      await this.playStep(board, step, look, speed);
      if (!this.skipping) onStep(step.number);
    }
    this.clear();
  }

  private async playStep(board: HTMLElement, step: Step, look: ResolvedAppearance, speed: number) {
    const moves = step.motions.filter(isMove);
    const flips = step.motions.filter(m => m.kind === CardMotionKind.Flip);
    const shuffles = step.motions.filter(m => m.kind === CardMotionKind.Shuffle);
    const after = new Map(step.cells.map(cell => [cell.id, cell]));

    // Everything is measured on the table as it still is
    this.stood = board.querySelector('[data-cell-id]')?.getBoundingClientRect() ?? null;
    if (this.layer) this.layer.style.translate = '';
    const flights = this.flightsOf(board, moves, speed);
    const turns = flips.map(motion => ({motion, old: this.lying(board, motion.from, motion.index ?? 0)}));

    // A pile that cards leave or reach changes in its own time; everything else is now as this step leaves it
    const piles = new Map<number, { leaves: number, left: number, landings: Promise<void>[] }>();
    for (const flight of flights) {
      for (const id of [flight.from, flight.to]) {
        if (after.has(id) && !after.get(id)!.cards && !piles.has(id)) piles.set(id, {leaves: 0, left: 0, landings: []});
      }
      const source = piles.get(flight.from);
      if (source) source.leaves = Math.max(source.leaves, flight.delay);
    }
    moves.forEach(m => {
      const source = piles.get(m.from);
      if (source) source.left += m.count;
    });
    const reached = new Set(flights.map(flight => flight.to));
    // A card nobody may see has no name: which of them left and which arrived is told by its place
    const places = (list: CardMotion[], of: (m: CardMotion) => number[] | null | undefined) =>
      new Set(list.flatMap(m => of(m) ?? []).filter(place => place >= 0));
    for (const cell of step.cells) {
      if (cell.cards) nameBacks(this.table.cell(cell.id)?.cards, cell.cards,
        places(moves.filter(m => m.from === cell.id), m => m.places), places(moves.filter(m => m.to === cell.id), m => m.landsAt));
    }
    const atOnce = step.cells.filter(cell => {
      const pile = piles.get(cell.id);
      return !pile || (!reached.has(cell.id) && pile.leaves === 0);
    });
    if (step.values) this.table.holdValues();
    if (atOnce.length) this.table.show(atOnce);

    const work: Promise<unknown>[] = [];
    // The places cards land on are only there now. All of them are measured before anything is drawn: a page that
    // changes between two measures is laid out again for each card.
    for (const flight of flights) this.aim(board, flight);
    for (const flight of flights) this.lift(flight, look);
    for (const flight of flights) {
      const landed = this.fly(flight, speed);
      piles.get(flight.to)?.landings.push(landed);
      work.push(landed);
    }
    for (const [id, pile] of piles) {
      const cell = after.get(id)!;
      if (!reached.has(id)) {
        if (pile.leaves > 0) work.push(this.inStep(pile.leaves).then(() => this.showLater([cell])));
        continue;
      }
      // Cards leave this pile and others reach it: once the last one has left, nothing of the old pile may stay
      const old = this.table.cell(id);
      if (old?.topCard && pile.left >= (old.count ?? 1)) {
        const empty = {...old, topCard: null, count: 0};
        work.push((pile.leaves > 0 ? this.inStep(pile.leaves) : Promise.resolve()).then(() => this.showLater([empty])));
      }
      work.push(Promise.all(pile.landings).then(() => {
        this.showLater([cell]);
        flights.filter(flight => flight.to === id).forEach(flight => flight.el?.remove());
      }));
    }

    shuffles.forEach(motion => work.push(this.riffle(board, motion.from, speed)));
    turns.forEach(turn => work.push(this.flip(board, turn.motion, turn.old, look, speed)));
    if (step.sorted && !shuffles.length) work.push(this.sleep(SORT_MS * speed));
    this.startTogether();
    await Promise.all(work);
    if (step.values && !this.skipping) {
      this.table.releaseValues(speed);
      await this.sleep(step.values * speed);
    }
    for (const pause of step.motions.filter(m => m.kind === CardMotionKind.Pause)) await this.sleep(pause.seconds! * 1000);
  }

  private showLater(cells: CellCards[]) {
    if (!this.skipping) this.table.show(cells);
  }

  /**
   * Every card this step flies, with where it is now and how it looks there. A move between two piles flies as a
   * small stack (`flying`, the server's count); any other move flies each of its cards.
   */
  private flightsOf(board: HTMLElement, moves: CardMotion[], speed: number): Flight[] {
    const flights: Flight[] = [];
    const gap = Math.min(STAGGER_MS, STAGGER_BUDGET_MS / Math.max(moves.length, 1)) * speed;
    moves.forEach((motion, i) => {
      if (!this.cell(board, motion.from) || !this.cell(board, motion.to!)) return;
      const flying = Math.max(1, Math.min(motion.flying || motion.count, motion.count));
      const cardGap = Math.min(CARD_GAP_MS, CARD_BUDGET_MS / flying) * speed;
      const spread = !!this.table.cell(motion.from)?.cards;
      const asStack = !motion.landsAt && motion.count > STACK_OF;
      for (let k = 0; k < flying; k++) {
        // In landing order: the last card is the one that ends on top
        const nth = motion.count - flying + k;
        const place = motion.places?.[nth] ?? (spread ? k : 0);
        const last = k === flying - 1;
        flights.push({
          from: motion.from, to: motion.to!, spread, place,
          start: this.lying(board, motion.from, place) ?? {spot: boxSpot(this.cell(board, motion.from)!), look: null},
          landsAt: motion.landsAt?.[nth] ?? null,
          face: motion.cards?.[nth] ?? (nth === motion.count - 1 ? motion.card : null),
          delay: i * gap + k * cardGap,
          takeOff: asStack ? (k === 0 ? 'card.gather' : null) : 'card.slide', lands: !asStack || last,
        });
      }
    });
    return flights;
  }

  /** Where a card lies on the board right now and how it looks: by its place in a spread-out cell, or a pile's card. */
  private lying(board: HTMLElement, cellId: number, place: number): Lying | null {
    const cell = this.cell(board, cellId);
    if (!cell) return null;
    if (this.table.cell(cellId)?.cards) {
      const el = placedAt(cell, place);
      return el && {spot: spotOf(el), look: el.querySelector<HTMLElement>('.card')};
    }
    const card = cell.querySelector<HTMLElement>('app-card .card');
    // Under a pile's top card nothing is known of how a card looks
    return card && {spot: spotOfRect(card.getBoundingClientRect()), look: place === 0 ? card : null};
  }

  /** Finds the place a card lands on, on the board as this step leaves it. */
  private aim(board: HTMLElement, flight: Flight) {
    const cell = this.cell(board, flight.to)!;
    flight.target = flight.landsAt !== null ? placedAt(cell, flight.landsAt) : null;
    flight.end = flight.target ? restSpot(flight.target) : boxSpot(cell);
  }

  /** Draws the card that flies, where it lies now; the real one waits unseen on its new place. */
  private lift(flight: Flight, look: ResolvedAppearance) {
    const target = flight.target;
    if (target) {
      target.classList.add('in-flight');
      this.hidden.add(target);
    }
    // Face up when this player sees it where it lands; else as it looked where it lay, or a card back
    const seen = target?.querySelector<HTMLElement>('.card:not(.back)') ?? null;
    const el = this.cardElement(flight.face?.id ? flight.face : null, look, flight.start.spot, seen ?? (flight.face?.id ? null : flight.start.look));
    // Waiting cards of a spread-out cell lie as they lay there; those of a pile are only seen once they take off
    el.style.zIndex = `${flight.spread ? 100 - flight.place : 0}`;
    if (!flight.spread && flight.delay > 0) el.style.visibility = 'hidden';
    flight.el = el;
  }

  private async fly(flight: Flight, speed: number): Promise<void> {
    const {el, start: {spot: from}, end: to, target, delay} = flight as Required<Flight>;
    const dx = to.x - from.x, dy = to.y - from.y;
    const scale = to.width / Math.max(from.width, 1);
    const turn = shortTurn(from.rotate, to.rotate);
    const tilt = (dx >= 0 ? 1 : -1) * 8;
    const above = {visibility: 'visible', zIndex: 200 + ++this.order};
    const timing: KeyframeAnimationOptions = {duration: SLIDE_MS * speed, delay, easing: 'cubic-bezier(.3,.7,.2,1)', fill: 'forwards'};
    const flight1 = el.animate([
      {...above, transform: `translate(0, 0) rotate(${from.rotate}deg) scale(1)`, offset: 0},
      {...above, transform: `translate(${dx * 0.5}px, ${dy * 0.5 - 24}px) rotate(${from.rotate + turn / 2 + tilt}deg) scale(${(1 + scale) / 2 * LIFT})`, offset: 0.55},
      {...above, transform: `translate(${dx}px, ${dy}px) rotate(${from.rotate + turn}deg) scale(${scale})`, offset: 1},
    ], timing);
    // The deeper shadow of a card in the air
    this.track(el.firstElementChild!.animate([{opacity: 0}, {opacity: 1, offset: 0.4}, {opacity: 0}], timing));
    // Heard taking off and landing (a stack once each). Asked for now, on the sound's own clock: exact however busy
    // the page is, and dropped if everything is landed at once.
    if (flight.takeOff) this.sounds?.play(flight.takeOff, delay);
    if (flight.lands) this.sounds?.play('card.place', delay + SLIDE_MS * speed);
    await this.track(flight1);
    if (target) {
      // Landed on its own place: the real card takes over
      target.classList.remove('in-flight');
      this.hidden.delete(target);
      el.remove();
    } else if (flight.landsAt !== null) {
      el.remove(); // moved on within the same step
    }
    // On a pile it lies until the pile itself shows it (playStep)
  }

  /** One card turning over where it lies: the old side turns to its edge, the new side turns in from the edge. */
  private async flip(board: HTMLElement, motion: CardMotion, old: Lying | null, look: ResolvedAppearance, speed: number) {
    const cell = this.cell(board, motion.from);
    const index = motion.index ?? 0;
    const spread = !!this.table.cell(motion.from)?.cards;
    const real = !cell ? null : spread ? placedAt(cell, index) : index === 0 ? cell.querySelector<HTMLElement>('app-card') : null;
    if (!real || !old || this.skipping) return;
    real.classList.add('in-flight');
    this.hidden.add(real);
    const now = real.querySelector<HTMLElement>('.card');
    const sides = [this.cardElement(null, look, old.spot, old.look), this.cardElement(null, look, old.spot, now)];
    sides[1].style.visibility = 'hidden';
    const half = FLIP_MS * speed / 2;
    const turn = (deg: number) => `perspective(800px) rotate(${old.spot.rotate}deg) rotateY(${deg}deg)`;
    this.sounds?.play('card.slide');
    await this.track(sides[0].animate([{transform: turn(0)}, {transform: turn(90)}], {duration: half, easing: 'ease-in', fill: 'both'}));
    sides[0].remove();
    if (this.skipping) return;
    sides[1].style.visibility = '';
    await this.track(sides[1].animate([{transform: turn(-90)}, {transform: turn(0)}], {duration: half, easing: 'ease-out', fill: 'both'}));
    real.classList.remove('in-flight');
    this.hidden.delete(real);
    sides[1].remove();
  }

  private async riffle(board: HTMLElement, cellId: number, speed: number) {
    const cell = this.cell(board, cellId);
    const spread = cell ? Array.from(cell.querySelectorAll<HTMLElement>('app-cell-cards .placed')) : [];
    const duration = SHUFFLE_MS * speed;
    this.sounds?.play('card.shuffle');
    let animations: Animation[];
    if (spread.length > 1) {
      // A spread-out cell (a fan, a row) closes into a loose stack in its middle and opens again: one smooth
      // move for all its cards. A hand the viewer sees slides to its new order meanwhile (cell-cards), so it
      // opens already shuffled. translate and rotate are their own properties, so the layout's place and turn stay.
      const host = spread[0].parentElement!;
      const turns = spread.map(el => Number(el.getAttribute('data-rotate')) || 0);
      const middle = turns.reduce((sum, turn) => sum + turn, 0) / turns.length;
      animations = spread.map((el, index) => {
        const x = (host.clientWidth / 2 - (parseFloat(el.style.left) + el.offsetWidth / 2)) * CLOSE;
        const y = (host.clientHeight / 2 - (parseFloat(el.style.top) + el.offsetHeight / 2)) * CLOSE;
        const open = {translate: '0px 0px', rotate: '0deg', easing: 'ease-in-out'};
        const closed = {translate: `${x}px ${y}px`, rotate: `${(middle - turns[index]) * CLOSE}deg`, easing: 'ease-in-out'};
        return el.animate([open, {...closed, offset: 0.4}, {...closed, offset: 0.6}, open], {duration});
      });
    } else {
      // A pile shakes its top card.
      const target = cell?.querySelector<HTMLElement>('app-card');
      if (!target) return;
      animations = [target.animate([
        {transform: 'rotate(0) translateX(0)'},
        {transform: 'rotate(-7deg) translateX(-6px)'},
        {transform: 'rotate(6deg) translateX(6px)'},
        {transform: 'rotate(-4deg) translateX(-3px)'},
        {transform: 'rotate(0) translateX(0)'},
      ], {duration, easing: 'ease-in-out'})];
    }
    await Promise.all(animations.map(animation => this.track(animation)));
  }

  /**
   * The browser starts each animation when it gets to it, a frame apart at times. A step's flights and the piles that
   * wait for them run on one clock: all of them start in the next frame drawn.
   */
  private startTogether() {
    const starting = [...this.running];
    requestAnimationFrame(() => starting.filter(a => this.running.has(a) && a.playState === 'running')
      .forEach(a => a.startTime = document.timeline.currentTime));
  }

  /** Waits for an animation's end; finish() ends it at once. */
  private track(animation: Animation): Promise<void> {
    this.running.add(animation);
    return animation.finished.then(() => undefined, () => undefined).finally(() => this.running.delete(animation));
  }

  /**
   * Waits on the clock the flights of this step run on: a pile changes in the very frame its last card takes off
   * (a timer runs a frame or two off, and the card is then nowhere, or twice).
   */
  private inStep(ms: number): Promise<void> {
    return this.track(this.air().animate([], {duration: ms}));
  }

  private sleep(ms: number): Promise<void> {
    if (this.skipping) return Promise.resolve();
    return new Promise(resolve => {
      const wake = () => {
        clearTimeout(timer);
        this.sleeps.delete(wake);
        resolve();
      };
      const timer = setTimeout(wake, ms);
      this.sleeps.add(wake);
    });
  }

  /**
   * A card drawn in the layer at a card's place: a copy of how a card looks (`copy`), else the face of `card`, else a
   * card back.
   */
  private cardElement(card: Card | null, look: ResolvedAppearance, at: Spot, copy: HTMLElement | null = null): HTMLElement {
    // The card itself, and under it the deeper shadow it has in the air (its first child, unseen until it flies)
    const el = document.createElement('div');
    const round = '8% / 6%';
    Object.assign(el.style, {
      position: 'absolute', left: `${at.x - at.width / 2}px`, top: `${at.y - at.height / 2}px`, width: `${at.width}px`,
      height: `${at.height}px`, transform: `rotate(${at.rotate}deg)`,
    } as Partial<CSSStyleDeclaration>);
    const air = document.createElement('div');
    Object.assign(air.style, {position: 'absolute', inset: '0', borderRadius: round, opacity: '0', boxShadow: '0 16px 30px rgba(0,0,0,.5)'} as Partial<CSSStyleDeclaration>);
    const face = document.createElement('div');
    // A back: the player's own pick, else the game's own when it has one, else the game's or the default one
    const ownBack = card || copy ? null : buildOwnBackElement(look.cardBackPicked);
    face.className = 'flying-card' + (card || copy || ownBack ? '' : ` back back-${look.cardBack}`);
    Object.assign(face.style, {
      position: 'absolute', inset: '0', borderRadius: round, overflow: 'hidden', background: '#fdfaf2',
      boxShadow: '0 2px 0 rgba(0,0,0,.18), 0 6px 14px rgba(0,0,0,.3)', boxSizing: 'border-box', containerType: 'inline-size',
    } as Partial<CSSStyleDeclaration>);
    if (copy) {
      const same = copy.cloneNode(true) as HTMLElement;
      ownIds(same);
      Object.assign(same.style, {
        width: '100%', height: '100%', margin: '0', transform: 'none', translate: 'none', rotate: 'none', scale: 'none', transition: 'none', outline: 'none', boxShadow: 'none',
      });
      face.appendChild(same);
    } else if (card) {
      const drawn = buildFaceElement(card, look.cardFace);
      Object.assign(drawn.style, {width: '100%', height: '100%', display: 'block'});
      face.appendChild(drawn);
      if (card.shows?.length) drawValuesOn(face, roomCardShows(), card.shows, at.width);
    } else if (ownBack) {
      face.appendChild(ownBack);
    }
    el.append(air, face);
    this.air().appendChild(el);
    return el;
  }

  /** The layer over the page that flying cards are drawn in. */
  private air(): HTMLElement {
    if (!this.layer) {
      this.layer = document.createElement('div');
      this.layer.className = 'motion-layer';
      Object.assign(this.layer.style, {position: 'fixed', inset: '0', zIndex: '1000', pointerEvents: 'none', isolation: 'isolate'} as Partial<CSSStyleDeclaration>);
      document.body.appendChild(this.layer);
    }
    return this.layer;
  }

  /** Nothing is in the air any more: every real card shows. */
  private clear() {
    this.hidden.forEach(el => el.classList.remove('in-flight'));
    this.hidden.clear();
    this.running.clear();
    this.sleeps.clear();
    this.layer?.remove();
    this.layer = null;
    this.order = 0;
  }

  private cell(board: HTMLElement, id: number): HTMLElement | null {
    return board.querySelector(`[data-cell-id="${id}"]`);
  }
}

/** One step of an update: what moved, and the cells as it leaves them. */
interface Step {
  number: number;
  motions: CardMotion[];
  cells: CellCards[];
  sorted: boolean;
  /** How long its changing values get, once its cards have landed. */
  values: number;
}

/** A card on the board: where it lies and how it looks (null: not known, a card back). */
interface Lying {
  spot: Spot;
  look: HTMLElement | null;
}

/** One card's way through the air. */
interface Flight {
  from: number;
  to: number;
  /** It leaves a spread-out cell, from this place (0 = top). */
  spread: boolean;
  place: number;
  start: Lying;
  /** Its place in a spread-out cell it lands in (null: a pile). */
  landsAt: number | null;
  /** The card when this player sees it where it lands. */
  face: Card | null;
  delay: number;
  takeOff: 'card.slide' | 'card.gather' | null;
  lands: boolean;
  /** Set once the board shows the step: the real card it becomes, where that lies, and the card drawn flying. */
  target?: HTMLElement | null;
  end?: Spot;
  el?: HTMLElement;
}

/** Where a card sits on the page: its centre, its size before turning, and its turn in degrees. */
interface Spot {
  x: number;
  y: number;
  width: number;
  height: number;
  rotate: number;
}

function isMove(m: CardMotion): boolean {
  return m.kind === CardMotionKind.Move && m.to !== null && m.to !== undefined && m.from !== m.to;
}

/** The update's steps in order: those that moved something and those that only changed what a cell shows. */
function stepsOf(motions: CardMotion[], steps: TableStepView[]): Step[] {
  const all = new Map<number, Step>();
  const at = (number: number) => {
    if (!all.has(number)) all.set(number, {number, motions: [], cells: [], sorted: false, values: 0});
    return all.get(number)!;
  };
  motions.forEach(motion => at(motion.step).motions.push(motion));
  steps.forEach(step => Object.assign(at(step.step), {cells: step.cells, sorted: step.sorted, values: step.values ?? 0}));
  return [...all.values()].sort((a, b) => a.number - b.number);
}

let backs = 0;

/**
 * Gives the face-down cards of a cell a name of the browser's own (Card.back), so a card that stays keeps its element
 * and slides, and the one that left is the one that goes. `left`: the places cards left (in `old`); `landed`: the
 * places cards arrived on (in `now`). The cards in between are the same ones in the same order.
 */
export function nameBacks(old: Card[] | null | undefined, now: Card[], left = new Set<number>(), landed = new Set<number>()) {
  const stayed = (old ?? []).filter((_, place) => !left.has(place));
  const here = now.filter((_, place) => !landed.has(place));
  now.forEach((card, place) => {
    if (card.id) return;
    // Counted from the bottom: where more left or arrived than was told, it was on top
    const before = landed.has(place) ? undefined : stayed[stayed.length - here.length + here.indexOf(card)];
    card.back = before && !before.id && before.back ? before.back : `back-${++backs}`;
  });
}

/** The card at a place (0 = top) of a spread-out cell. */
function placedAt(cell: HTMLElement, index: number): HTMLElement | null {
  return cell.querySelector(`app-cell-cards .placed[data-index="${index}"]`);
}

/** Where a card of a spread-out cell is seen now, also while it slides (cell-cards writes its turn in data-rotate). */
function spotOf(placed: HTMLElement): Spot {
  const r = placed.getBoundingClientRect();
  return {
    x: r.left + r.width / 2, y: r.top + r.height / 2, width: placed.offsetWidth, height: placed.offsetHeight,
    rotate: Number(placed.getAttribute('data-rotate')) || 0,
  };
}

/** Where a card of a spread-out cell comes to rest: its place in the layout, however far it has slid. */
function restSpot(placed: HTMLElement): Spot {
  const host = placed.parentElement!.getBoundingClientRect();
  const [left, top, width, height] = [placed.style.left, placed.style.top, placed.style.width, placed.style.height].map(parseFloat);
  return {
    x: host.left + left + width / 2, y: host.top + top + height / 2, width, height,
    rotate: Number(placed.getAttribute('data-rotate')) || 0,
  };
}

function spotOfRect(r: DOMRect): Spot {
  return {x: r.left + r.width / 2, y: r.top + r.height / 2, width: r.width, height: r.height, rotate: 0};
}

/** Where a pile's card lies in its cell: as big as fits, 3:4, in the middle. */
function boxSpot(cell: HTMLElement): Spot {
  const r = cell.getBoundingClientRect();
  const height = Math.min(r.height, r.width * 4 / 3);
  const width = height * 3 / 4;
  return spotOfRect(new DOMRect(r.left + (r.width - width) / 2, r.top + (r.height - height) / 2, width, height));
}

/** The turn from one angle to another the short way round (a card never spins more than half a turn). */
function shortTurn(from: number, to: number): number {
  return ((to - from) % 360 + 540) % 360 - 180;
}

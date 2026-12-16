import {CardMotion, CardMotionKind} from "./classes/game";
import {ResolvedAppearance} from "../../shared/services/theme.service";
import {buildFaceElement, buildOwnBackElement} from "../../_reusable-components/card/card-visuals";
import {Card} from "./classes/card";

/*
 * Timing, in milliseconds at normal speed. The server estimates the same durations (Models/Global/Classes/
 * CardMotion.cs, MotionTiming) to let bots wait until people have seen the moves: keep the two together.
 */
const SLIDE_MS = 380;
const STAGGER_MS = 70;
/** The longest a step's cards take to set off one after another (a 36-card deal); same as the server. */
const STAGGER_BUDGET_MS = 1500;
const SHUFFLE_MS = 520;
/** A card turning over where it lies (Turn Cards); same as the server's MotionTiming.FlipMs. */
const FLIP_MS = 420;
/** How far a shuffled fan closes: 1 would stack every card exactly on the middle. */
const CLOSE = 0.8;
/** More cards than this in one move fly as a small stack, not one by one. */
const MAX_FLYING_PER_MOTION = 3;

/** What the moving cards say (the sound service); left out, they move in silence. */
export interface MotionSounds {
  play(event: 'card.slide' | 'card.place' | 'card.gather' | 'card.shuffle', delayMs?: number): void;

  /** Drops what was to sound later: the cards were landed at once. */
  hush(): void;
}

/** "slow" / "normal" / "fast" as a time multiplier (same as the server). */
export function speedFactor(speed: string | null | undefined): number {
  return speed === 'slow' ? 1.6 : speed === 'fast' ? 0.55 : 1;
}

/**
 * Plays what the server reports, step by step, on a board that already shows the final state:
 * - each step is one action of the rule chain; its moves fly together (staggered), then the next step starts;
 * - a card that lands on a cell it will leave again later in the same update stays there, drawn over the board
 *   (so both battle cards sit on the table during a Pause), and flies on from there;
 * - a pile's final card stays hidden until the last card arriving there has landed;
 * - in a spread-out cell (fan, row, scatter, ...) every card is its own element: an arriving card stays hidden
 *   until its flight lands exactly on its place (same size and turn), a leaving card flies from where it was,
 *   and the cards that stay slide to their new places by themselves (CSS, cell-cards.component.scss);
 * - Pause steps hold everything still; shuffles wiggle the pile;
 * - a card turned over (Turn Cards) is hidden on the board and drawn over it showing its old side until its step,
 *   then turns round its vertical axis: the old side to the edge, the new side from the edge, and the real card
 *   takes over.
 * Cards fly face up only when the server says this player could see them there (else as backs).
 * Cells are found by data-cell-id, so a rotated board works too.
 */
export class CardMotionPlayer {
  private running = new Set<Animation>();
  private sleeps = new Set<() => void>();
  private overlays = new Set<HTMLElement>();
  private skipping = false;
  private cleanup: (() => void) | null = null;
  /** Pictures of what destination cells showed before the update, kept until a card lands there or leaves. */
  private standIns = new Map<number, HTMLElement>();
  /** The cards of each touched spread-out cell as they were before the update, top card first. */
  private before = new Map<number, OldCard[]>();
  /** Cards of spread-out cells kept hidden until their flight lands. */
  private hidden = new Set<HTMLElement>();

  /** Board cards being turned over in this update, kept hidden until their last turn has played. */
  private flipHidden = new Set<HTMLElement>();

  /** Moves still to take cards from each cell in the update being played. */
  private departures = new Map<number, number>();

  constructor(private board: () => HTMLElement | null, private sounds: MotionSounds | null = null) {
  }

  /**
   * Call while the board still shows the previous state: remembers what each cell the moves will touch looks
   * like now, so a cell keeps its look until the moves actually reach it: a destination until a card lands there,
   * a source until its last card takes off (the three cards already on the table stay visible while the fourth
   * is played and during the Pause, until the trick is collected).
   */
  captureStandIns(motions: CardMotion[]) {
    this.clearStandIns();
    const board = this.board();
    if (!board) return;
    const cells = new Set<number>();
    motions.filter(isMove).forEach(m => {
      cells.add(m.from);
      cells.add(m.to!);
    });
    for (const id of cells) {
      const cell = this.cell(board, id);
      if (cell?.querySelector('app-cell-cards')) {
        // A spread-out cell: remember every card (place, turn and look). A card leaving it flies from its own
        // place looking as it did; no picture of the whole cell, so the cards that stay can slide.
        this.before.set(id, placedCards(cell).map(el => ({
          id: Number(el.getAttribute('data-card-id')) || 0,
          spot: spotOf(el),
          look: el.querySelector('.card')?.cloneNode(true) as HTMLElement | null,
          used: false,
        })));
        continue;
      }
      // A pile keeps the look of its top card.
      const card = cell?.querySelector('.card') as HTMLElement | null;
      if (!card) continue;
      const rect = card.getBoundingClientRect();
      const copy = card.cloneNode(true) as HTMLElement;
      Object.assign(copy.style, {
        position: 'fixed', left: `${rect.left}px`, top: `${rect.top}px`, width: `${rect.width}px`,
        height: `${rect.height}px`, margin: '0', zIndex: '999', pointerEvents: 'none', transition: 'none',
      } as Partial<CSSStyleDeclaration>);
      document.body.appendChild(copy);
      this.standIns.set(id, copy);
    }
  }

  private clearStandIn(id: number) {
    this.standIns.get(id)?.remove();
    this.standIns.delete(id);
  }

  private clearStandIns() {
    this.standIns.forEach(el => el.remove());
    this.standIns.clear();
    this.before.clear();
  }

  /** Ends whatever is playing at once: every card lands, every pause ends. */
  finish() {
    this.skipping = true;
    this.sounds?.hush();
    this.running.forEach(a => a.finish());
    this.sleeps.forEach(wake => wake());
    this.cleanup?.();
  }

  /**
   * Plays the motions; onStep(step) is called after each step has played. Resolves when everything has landed
   * (or finish() was called).
   */
  async play(motions: CardMotion[], look: ResolvedAppearance, speed: number,
             onStep: (step: number) => void = () => undefined): Promise<void> {
    const board = this.board();
    if (!board || motions.length === 0) {
      this.clearStandIns();
      return;
    }
    this.skipping = false;

    const steps = groupBySteps(motions);
    const moves = motions.filter(isMove);

    // Arrivals per cell: the cell's final card shows once the last one has landed.
    const arrivals = new Map<number, number>();
    moves.forEach(m => arrivals.set(m.to!, (arrivals.get(m.to!) ?? 0) + 1));
    // Departures per cell: its old picture stays until the last move taking cards from it starts.
    this.departures.clear();
    moves.forEach(m => this.departures.set(m.from, (this.departures.get(m.from) ?? 0) + 1));
    for (const id of arrivals.keys()) this.cell(board, id)?.classList.add('arriving');
    const targets = this.hideArrivals(board, moves);
    const ghosts = this.placeGhosts(board, moves, look);
    const flips = this.prepareFlips(board, motions.filter(isFlip), look);

    // Cards resting on a cell (drawn over the board) until a later step moves them on.
    const parked = new Map<number, HTMLElement[]>();

    let done = false;
    this.cleanup = () => {
      if (done) return;
      done = true;
      board.querySelectorAll('.arriving').forEach(el => el.classList.remove('arriving'));
      this.hidden.forEach(el => el.classList.remove('in-flight'));
      this.hidden.clear();
      this.flipHidden.forEach(el => el.style.visibility = '');
      this.flipHidden.clear();
      this.overlays.forEach(el => el.remove());
      this.overlays.clear();
      this.clearStandIns();
      this.running.clear();
      this.sleeps.clear();
      this.cleanup = null;
    };

    for (let s = 0; s < steps.length && !this.skipping; s++) {
      const {step, motions: stepMotions} = steps[s];
      const later = steps.slice(s + 1).flatMap(x => x.motions);
      const pauses = stepMotions.filter(m => m.kind === CardMotionKind.Pause);
      const shuffles = stepMotions.filter(m => m.kind === CardMotionKind.Shuffle);
      const stepMoves = stepMotions.filter(isMove);

      const work: Promise<void>[] = [];
      // Every card gets its own turn: 70 ms apart, closer together when there are many (same as the server)
      const gap = Math.min(STAGGER_MS, STAGGER_BUDGET_MS / Math.max(stepMoves.length, 1));
      stepMoves.forEach((motion, i) => {
        const delay = i * gap * speed;
        // The card stays on its new cell if a later step takes cards from there again.
        const stays = later.some(m => isMove(m) && m.from === motion.to);
        work.push(this.fly(board, motion, look, delay, speed, parked, stays, targets.get(motion) ?? null,
          ghosts.get(motion) ?? null).then(() => {
          const left = (arrivals.get(motion.to!) ?? 1) - 1;
          arrivals.set(motion.to!, left);
          if (left <= 0 && !stays) this.cell(board, motion.to!)?.classList.remove('arriving');
        }));
      });
      shuffles.forEach(m => work.push(this.riffle(board, m.from, parked, speed)));
      // Cards turned over in this step turn together, alongside the step's moves.
      stepMotions.filter(isFlip).forEach(m => work.push(this.flip(m, flips, look, speed)));
      await Promise.all(work);
      for (const pause of pauses) await this.sleep(pause.seconds * 1000);
      if (!this.skipping) onStep(step);
    }

    this.cleanup?.();
  }

  /**
   * Hides every card arriving on a spread-out cell until its flight lands, and says which element each flight
   * lands on. A face-up card is found by its id; face-down cards all look the same, so they take the cell's
   * face-down places from the top (cards arrive on top), the first to land deepest.
   */
  private hideArrivals(board: HTMLElement, moves: CardMotion[]): Map<CardMotion, (HTMLElement | null)[]> {
    const targets = new Map<CardMotion, (HTMLElement | null)[]>();
    const faceDown = new Map<number, HTMLElement[]>();
    for (const motion of moves) {
      if (!motion.cards?.length) continue;
      const cell = this.cell(board, motion.to!);
      if (!cell?.querySelector('app-cell-cards')) continue;
      if (!faceDown.has(motion.to!)) {
        const arriving = moves.filter(m => m.to === motion.to)
          .reduce((n, m) => n + (m.cards ?? []).filter(c => !c.id).length, 0);
        const backs = placedCards(cell).filter(el => !el.hasAttribute('data-card-id'));
        faceDown.set(motion.to!, backs.slice(0, arriving).reverse());
      }
      const list = motion.cards.map(card => card.id
        ? cell.querySelector<HTMLElement>(`.placed[data-card-id="${card.id}"]`)
        : faceDown.get(motion.to!)!.shift() ?? null);
      list.forEach(el => {
        if (!el) return;
        el.classList.add('in-flight');
        this.hidden.add(el);
      });
      targets.set(motion, list);
    }
    return targets;
  }

  /**
   * Cards leaving a spread-out cell are already gone from the board: each one is drawn where it was, looking as
   * it did, until its flight takes off (at once for the first step, later for the next ones).
   */
  private placeGhosts(board: HTMLElement, moves: CardMotion[], look: ResolvedAppearance): Map<CardMotion, (Ghost | null)[]> {
    const ghosts = new Map<CardMotion, (Ghost | null)[]>();
    // Cards this viewer could name before and can't see in the cell any more: the ones that left.
    const gone = new Map<number, Set<number>>();
    for (const [cellId, cards] of this.before) {
      const cell = this.cell(board, cellId);
      const still = new Set(cell ? placedCards(cell).map(el => Number(el.getAttribute('data-card-id')) || 0) : []);
      gone.set(cellId, new Set(cards.filter(c => c.id && !still.has(c.id)).map(c => c.id)));
    }
    for (const motion of moves) {
      const old = this.before.get(motion.from);
      if (!old?.length) continue;
      const cards = this.flyingCards(motion);
      // The card itself when the viewer could name it there, else the place the server says it lay at, else one
      // that left, else a face-down one (they look alike). A card found none of these ways came and went within
      // this update: it flies from the cell's top place.
      const places = motion.places?.length === cards.length ? motion.places : null;
      const list = cards.map((card, i) => {
        // The card the server says was taken from place N (0 = top, as `old` is ordered) flies from that very
        // place: a card back, and also a card the viewer names only where it lands (a card taken face down from
        // someone's hand into one's own), unless that place showed another card.
        const placed = places ? old[places[i]] : undefined;
        const from = (card?.id ? old.find(c => !c.used && c.id === card.id) : undefined)
          ?? (placed && !placed.used && (!placed.id || !card?.id || placed.id === card.id) ? placed : undefined)
          ?? old.find(c => !c.used && c.id && gone.get(motion.from)!.has(c.id))
          ?? old.find(c => !c.used && !c.id);
        if (!from) return null;
        from.used = true;
        return {spot: from.spot, look: from.look, el: this.cardElement(null, look, from.spot, from.look)};
      });
      if (list.some(ghost => ghost)) ghosts.set(motion, list);
    }
    return ghosts;
  }

  /**
   * The cards one move shows flying, in landing order: every card onto a spread-out cell, else a small stack
   * whose last card is the one that ends on top (null: a card back).
   */
  private flyingCards(motion: CardMotion): (Card | null)[] {
    if (motion.cards?.length) return motion.cards.map(card => card.id ? card : null);
    const count = Math.min(Math.max(motion.count, 1), MAX_FLYING_PER_MOTION);
    return Array.from({length: count}, (_, i) => i === count - 1 ? motion.card : null);
  }

  private async fly(board: HTMLElement, motion: CardMotion, look: ResolvedAppearance, delay: number, speed: number,
                    parked: Map<number, HTMLElement[]>, stays: boolean, targets: (HTMLElement | null)[] | null,
                    ghosts: (Ghost | null)[] | null): Promise<void> {
    const toCell = this.cell(board, motion.to!);
    if (!toCell) return;
    // Cards resting on the source cell leave from there; else from the cell's card spot.
    const resting = parked.get(motion.from) ?? [];
    const fromCell = this.cell(board, motion.from);
    const start = resting.length ? spotOfRect(resting[resting.length - 1].getBoundingClientRect())
      : fromCell ? cellSpot(fromCell) : null;
    const end = cellSpot(toCell);

    const cards = this.flyingCards(motion);
    // The last cards leave the source: its old picture is out of date now (the board shows what's left there).
    const departing = (this.departures.get(motion.from) ?? 1) - 1;
    this.departures.set(motion.from, departing);
    if (departing <= 0) this.clearStandIn(motion.from);
    // The ones lifted off a resting pile disappear from it as they take off.
    resting.splice(Math.max(0, resting.length - cards.length)).forEach(el => this.dropOverlay(el));

    // Many cards of one move set off closer together, so a whole hand still lands quickly.
    const gap = Math.min(40, 400 / cards.length) * speed;
    const flights: Promise<HTMLElement>[] = [];
    // A stack moved as one (a pile, a collected trick) sounds as one; else every card is heard taking off
    const stack = !motion.cards?.length && motion.count > MAX_FLYING_PER_MOTION;
    if (stack) this.sounds?.play('card.gather', delay);
    cards.forEach((card, i) => {
      const ghost = ghosts?.[i];
      const from = ghost?.spot ?? start;
      if (!from) return;
      const target = targets?.[i] ?? null;
      const to = target ? spotOf(target) : end;
      // The face when the viewer sees the card where it lands, else the card as it looked where it left from.
      // (The waiting copy flies itself, unless the card turns face up on the way.)
      if (ghost && card) this.dropOverlay(ghost.el);
      const el = ghost && !card ? ghost.el : this.cardElement(card, look, from);
      const dx = to.x - from.x;
      const dy = to.y - from.y;
      const scale = to.width / Math.max(from.width, 1);
      const turn = shortTurn(from.rotate, to.rotate);
      const tilt = (dx >= 0 ? 1 : -1) * 8;
      const animation = el.animate([
        {transform: `translate(0, 0) rotate(${from.rotate}deg) scale(1)`, offset: 0},
        {transform: `translate(${dx * 0.5}px, ${dy * 0.5 - 24}px) rotate(${from.rotate + turn / 2 + tilt}deg) scale(${(1 + scale) / 2 * 1.06})`, offset: 0.55},
        {transform: `translate(${dx}px, ${dy}px) rotate(${from.rotate + turn}deg) scale(${scale})`, offset: 1},
      ], {duration: SLIDE_MS * speed, delay: delay + i * gap, easing: 'cubic-bezier(.3,.7,.2,1)', fill: 'both'});
      this.running.add(animation);
      // Heard taking off and landing (a stack lands once, with its last card). Both are asked for now, on the
      // sound's own clock: exact however busy the page is, and dropped if everything is landed at once.
      if (!stack) this.sounds?.play('card.slide', delay + i * gap);
      if (!stack || i === cards.length - 1) this.sounds?.play('card.place', delay + i * gap + SLIDE_MS * speed);
      flights.push(animation.finished.then(() => el, () => el).finally(() => {
        this.running.delete(animation);
        if (!target) return;
        // Landed on its own place in the layout: the real card takes over at once.
        target.classList.remove('in-flight');
        this.hidden.delete(target);
        this.dropOverlay(el);
      }));
    });

    const landed = (await Promise.all(flights)).filter((_, i) => !targets?.[i]);
    // The new card is on top of the pile now.
    this.clearStandIn(motion.to!);
    if (stays && !this.skipping && landed.length) {
      // Rest on the new cell (only the top card is worth keeping).
      landed.slice(0, -1).forEach(el => this.dropOverlay(el));
      const top = landed[landed.length - 1];
      top.getAnimations().forEach(a => a.cancel());
      Object.assign(top.style, {
        left: `${end.x - end.width / 2}px`, top: `${end.y - end.height / 2}px`, width: `${end.width}px`,
        height: `${end.height}px`, transform: `rotate(${end.rotate}deg)`,
      });
      parked.set(motion.to!, [...(parked.get(motion.to!) ?? []), top]);
    } else {
      landed.forEach(el => this.dropOverlay(el));
    }
  }

  /**
   * The board already shows every turned card's new side: hide each one and draw its old side in its place until
   * its step plays. A card turned more than once in one update is drawn once, turning each time.
   */
  private prepareFlips(board: HTMLElement, flips: CardMotion[], look: ResolvedAppearance): Map<CardMotion, FlipCard> {
    const byMotion = new Map<CardMotion, FlipCard>();
    const byElement = new Map<HTMLElement, FlipCard>();
    for (const motion of flips) {
      const cell = this.cell(board, motion.from);
      if (!cell) continue;
      const index = motion.index ?? 0;
      let real: HTMLElement | null;
      let spot: Spot | null = null;
      if (cell.querySelector('app-cell-cards')) {
        // A spread-out cell draws only some of its cards: a card past those isn't on the board to turn.
        real = placedCards(cell)[index] ?? null;
        if (real) spot = spotOf(real);
      } else {
        // A pile shows its top card only.
        real = index === 0 ? cell.querySelector<HTMLElement>('app-card') : null;
        const face = real?.querySelector<HTMLElement>('.card') ?? real;
        if (face) spot = spotOfRect(face.getBoundingClientRect());
      }
      if (!real || !spot) continue;
      let entry = byElement.get(real);
      if (!entry) {
        // The side seen before the turn: the back when it turns face up, else the face.
        const shown = this.flipSide(motion.faceUp ? null : motion.card, look, spot);
        entry = {real, spot, shown, left: 0};
        byElement.set(real, entry);
        real.style.visibility = 'hidden';
        this.flipHidden.add(real);
      }
      entry.left++;
      byMotion.set(motion, entry);
    }
    return byMotion;
  }

  /** One turn: the old side turns to its edge, the new side turns in from the edge; the last turn hands over. */
  private async flip(motion: CardMotion, flips: Map<CardMotion, FlipCard>, look: ResolvedAppearance, speed: number) {
    const entry = flips.get(motion);
    if (!entry || this.skipping) return;
    const half = FLIP_MS * speed / 2;
    const turn = (deg: number) => `perspective(800px) rotate(${entry.spot.rotate}deg) rotateY(${deg}deg)`;
    this.sounds?.play('card.slide');
    const out = entry.shown.animate([{transform: turn(0)}, {transform: turn(90)}],
      {duration: half, easing: 'ease-in', fill: 'both'});
    this.running.add(out);
    await out.finished.then(() => undefined, () => undefined);
    this.running.delete(out);
    // Landed at once (finish()): the cleanup shows the board as it is now.
    if (this.skipping) return;
    this.dropOverlay(entry.shown);
    entry.shown = this.flipSide(motion.faceUp ? motion.card : null, look, entry.spot);
    const back = entry.shown.animate([{transform: turn(-90)}, {transform: turn(0)}],
      {duration: half, easing: 'ease-out', fill: 'both'});
    this.running.add(back);
    await back.finished.then(() => undefined, () => undefined);
    this.running.delete(back);
    if (--entry.left > 0 || this.skipping) return;
    // Its last turn: the real card (already the new side) takes over.
    entry.real.style.visibility = '';
    this.flipHidden.delete(entry.real);
    this.dropOverlay(entry.shown);
  }

  /** A card side drawn over the board for a turn: lying on the table, so only a light shadow. */
  private flipSide(card: Card | null, look: ResolvedAppearance, spot: Spot): HTMLElement {
    const el = this.cardElement(card, look, spot);
    el.style.boxShadow = '0 1px 4px rgba(0,0,0,.35)';
    return el;
  }

  private async riffle(board: HTMLElement, cellId: number, parked: Map<number, HTMLElement[]>, speed: number) {
    const resting = parked.get(cellId) ?? [];
    const cell = this.cell(board, cellId);
    const spread = resting.length || !cell ? [] : placedCards(cell);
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
      const target = (resting[resting.length - 1] ?? cell?.querySelector('app-card')) as HTMLElement | null;
      if (!target) return;
      animations = [target.animate([
        {transform: 'rotate(0) translateX(0)'},
        {transform: 'rotate(-7deg) translateX(-6px)'},
        {transform: 'rotate(6deg) translateX(6px)'},
        {transform: 'rotate(-4deg) translateX(-3px)'},
        {transform: 'rotate(0) translateX(0)'},
      ], {duration, easing: 'ease-in-out'})];
    }
    animations.forEach(animation => this.running.add(animation));
    await Promise.all(animations.map(animation => animation.finished.then(() => undefined, () => undefined)));
    animations.forEach(animation => this.running.delete(animation));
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
   * A card drawn over the page at a card's place: the face of `card`, else a copy of how a card looked (`copy`),
   * else a card back.
   */
  private cardElement(card: Card | null, look: ResolvedAppearance, at: Spot, copy: HTMLElement | null = null): HTMLElement {
    const el = document.createElement('div');
    // A back: the player's own pick, else the game's own when it has one, else the game's or the default one
    const ownBack = card || copy ? null : buildOwnBackElement(look.cardBackPicked);
    el.className = 'flying-card' + (card || copy || ownBack ? '' : ` back back-${look.cardBack}`);
    Object.assign(el.style, {
      position: 'fixed', left: `${at.x - at.width / 2}px`, top: `${at.y - at.height / 2}px`, width: `${at.width}px`,
      height: `${at.height}px`, transform: `rotate(${at.rotate}deg)`,
      zIndex: '1000', pointerEvents: 'none', borderRadius: '8% / 6%', overflow: 'hidden', background: '#fdfaf2',
      boxShadow: '0 10px 24px rgba(0,0,0,.45)', boxSizing: 'border-box', containerType: 'inline-size',
    } as Partial<CSSStyleDeclaration>);
    if (card) {
      const face = buildFaceElement(card, look.cardFace);
      Object.assign(face.style, {width: '100%', height: '100%', display: 'block'});
      el.appendChild(face);
    } else if (copy) {
      const face = copy.cloneNode(true) as HTMLElement;
      Object.assign(face.style, {width: '100%', height: '100%', margin: '0', transform: 'none', transition: 'none'});
      el.appendChild(face);
    } else if (ownBack) {
      el.appendChild(ownBack);
    }
    document.body.appendChild(el);
    this.overlays.add(el);
    return el;
  }

  private dropOverlay(el: HTMLElement) {
    el.remove();
    this.overlays.delete(el);
  }

  private cell(board: HTMLElement, id: number): HTMLElement | null {
    return board.querySelector(`[data-cell-id="${id}"]`);
  }
}

function isMove(m: CardMotion): boolean {
  return m.kind === CardMotionKind.Move && m.to !== null && m.to !== undefined && m.from !== m.to;
}

function isFlip(m: CardMotion): boolean {
  return m.kind === CardMotionKind.Flip;
}

/** A board card being turned over: the real element (hidden meanwhile), where it lies, the side drawn now. */
interface FlipCard {
  real: HTMLElement;
  spot: Spot;
  shown: HTMLElement;
  /** Turns still to play. */
  left: number;
}

/** The motions in step order (the server sends them in the order they happened). */
function groupBySteps(motions: CardMotion[]): { step: number, motions: CardMotion[] }[] {
  const steps: { step: number, motions: CardMotion[] }[] = [];
  for (const motion of motions) {
    const last = steps[steps.length - 1];
    if (last && last.step === motion.step) last.motions.push(motion);
    else steps.push({step: motion.step, motions: [motion]});
  }
  return steps;
}

/** Where a card sits on the page: its centre, its size before turning, and its turn in degrees. */
interface Spot {
  x: number;
  y: number;
  width: number;
  height: number;
  rotate: number;
}

/** A card of a spread-out cell as it was before the update. */
interface OldCard {
  id: number;
  spot: Spot;
  look: HTMLElement | null;
  used: boolean;
}

/** A card that left a spread-out cell: where it was and how it looked. */
interface Ghost {
  spot: Spot;
  look: HTMLElement | null;
  /** The card drawn where it was, waiting for its flight. */
  el: HTMLElement;
}

/** The card elements of a spread-out cell, top card first (cell-cards gives the top card the highest z-index). */
function placedCards(cell: HTMLElement): HTMLElement[] {
  return Array.from(cell.querySelectorAll<HTMLElement>('app-cell-cards .placed'))
    .sort((a, b) => Number(b.style.zIndex) - Number(a.style.zIndex));
}

/** Where a card of a spread-out cell sits (cell-cards writes its turn in data-rotate). */
function spotOf(placed: HTMLElement): Spot {
  const r = placed.getBoundingClientRect();
  return {
    x: r.left + r.width / 2, y: r.top + r.height / 2, width: placed.offsetWidth, height: placed.offsetHeight,
    rotate: Number(placed.getAttribute('data-rotate')) || 0,
  };
}

function spotOfRect(r: DOMRect): Spot {
  return {x: r.left + r.width / 2, y: r.top + r.height / 2, width: r.width, height: r.height, rotate: 0};
}

/** The turn from one angle to another the short way round (a card never spins more than half a turn). */
function shortTurn(from: number, to: number): number {
  return ((to - from) % 360 + 540) % 360 - 180;
}

/**
 * Where a cell's top card sits: the top card of a spread-out cell, a pile's card, else a 3:4 box centred in the
 * cell.
 */
function cellSpot(cell: HTMLElement): Spot {
  const top = cell.querySelector<HTMLElement>('app-cell-cards .placed[data-top]');
  if (top) return spotOf(top);
  const card = cell.querySelector('.card') as HTMLElement | null;
  if (card) return spotOfRect(card.getBoundingClientRect());
  const r = cell.getBoundingClientRect();
  const height = Math.min(r.height, r.width * 4 / 3);
  const width = height * 3 / 4;
  return spotOfRect(new DOMRect(r.left + (r.width - width) / 2, r.top + (r.height - height) / 2, width, height));
}

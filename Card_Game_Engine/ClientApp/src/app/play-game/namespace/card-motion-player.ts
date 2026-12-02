import {CardMotion, CardMotionKind} from "./classes/game";
import {ResolvedAppearance} from "../../shared/services/theme.service";
import {buildFaceElement} from "../../_reusable-components/card/card-visuals";

/*
 * Timing, in milliseconds at normal speed. The server estimates the same durations (Models/Global/Classes/
 * CardMotion.cs, MotionTiming) to let bots wait until people have seen the moves: keep the two together.
 */
const SLIDE_MS = 380;
const STAGGER_MS = 70;
/** The longest a step's cards take to set off one after another (a 36-card deal); same as the server. */
const STAGGER_BUDGET_MS = 1500;
const SHUFFLE_MS = 520;
/** More cards than this in one move fly as a small stack, not one by one. */
const MAX_FLYING_PER_MOTION = 3;

/** "slow" / "normal" / "fast" as a time multiplier (same as the server). */
export function speedFactor(speed: string | null | undefined): number {
  return speed === 'slow' ? 1.6 : speed === 'fast' ? 0.55 : 1;
}

/**
 * Plays what the server reports, step by step, on a board that already shows the final state:
 * - each step is one action of the rule chain; its moves fly together (staggered), then the next step starts;
 * - a card that lands on a cell it will leave again later in the same update stays there, drawn over the board
 *   (so both battle cards sit on the table during a Pause), and flies on from there;
 * - a cell's final card stays hidden until the last card arriving there has landed;
 * - Pause steps hold everything still; shuffles wiggle the pile.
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
  /** Moves still to take cards from each cell in the update being played. */
  private departures = new Map<number, number>();

  constructor(private board: () => HTMLElement | null) {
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
      const card = this.cell(board, id)?.querySelector('.card') as HTMLElement | null;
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
  }

  /** Ends whatever is playing at once: every card lands, every pause ends. */
  finish() {
    this.skipping = true;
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

    // Cards resting on a cell (drawn over the board) until a later step moves them on.
    const parked = new Map<number, HTMLElement[]>();

    let done = false;
    this.cleanup = () => {
      if (done) return;
      done = true;
      board.querySelectorAll('.arriving').forEach(el => el.classList.remove('arriving'));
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
        work.push(this.fly(board, motion, look, delay, speed, parked, stays).then(() => {
          const left = (arrivals.get(motion.to!) ?? 1) - 1;
          arrivals.set(motion.to!, left);
          if (left <= 0 && !stays) this.cell(board, motion.to!)?.classList.remove('arriving');
        }));
      });
      shuffles.forEach(m => work.push(this.riffle(board, m.from, parked, speed)));
      await Promise.all(work);
      for (const pause of pauses) await this.sleep(pause.seconds * 1000);
      if (!this.skipping) onStep(step);
    }

    this.cleanup?.();
  }

  private async fly(board: HTMLElement, motion: CardMotion, look: ResolvedAppearance, delay: number, speed: number,
                    parked: Map<number, HTMLElement[]>, stays: boolean): Promise<void> {
    const toCell = this.cell(board, motion.to!);
    if (!toCell) return;
    // Cards resting on the source cell leave from there; else from the cell's card spot.
    const resting = parked.get(motion.from) ?? [];
    const fromCell = this.cell(board, motion.from);
    const start = resting.length ? resting[resting.length - 1].getBoundingClientRect() : fromCell ? cardRect(fromCell) : null;
    if (!start) return;
    const end = cardRect(toCell);

    const count = Math.min(Math.max(motion.count, 1), MAX_FLYING_PER_MOTION);
    // The last cards leave the source: its old picture is out of date now (the board shows what's left there).
    const departing = (this.departures.get(motion.from) ?? 1) - 1;
    this.departures.set(motion.from, departing);
    if (departing <= 0) this.clearStandIn(motion.from);
    // The ones lifted off a resting pile disappear from it as they take off.
    resting.splice(Math.max(0, resting.length - count)).forEach(el => this.dropOverlay(el));

    const flights: Promise<HTMLElement>[] = [];
    for (let i = 0; i < count; i++) {
      // Only the card that ends on top shows its face; cards under it fly as backs.
      const face = i === count - 1 ? motion.card : null;
      const el = this.cardElement(face, look, start);
      const dx = end.left - start.left;
      const dy = end.top - start.top;
      const scale = end.width / Math.max(start.width, 1);
      const tilt = (dx >= 0 ? 1 : -1) * 8;
      const animation = el.animate([
        {transform: 'translate(0, 0) rotate(0deg) scale(1)', offset: 0},
        {transform: `translate(${dx * 0.5}px, ${dy * 0.5 - 24}px) rotate(${tilt}deg) scale(${(1 + scale) / 2 * 1.06})`, offset: 0.55},
        {transform: `translate(${dx}px, ${dy}px) rotate(0deg) scale(${scale})`, offset: 1},
      ], {duration: SLIDE_MS * speed, delay: delay + i * 40 * speed, easing: 'cubic-bezier(.3,.7,.2,1)', fill: 'both'});
      this.running.add(animation);
      flights.push(animation.finished.then(() => el, () => el).finally(() => this.running.delete(animation)));
    }

    const landed = await Promise.all(flights);
    // The new card is on top of the pile now.
    this.clearStandIn(motion.to!);
    if (stays && !this.skipping) {
      // Rest on the new cell (only the top card is worth keeping).
      landed.slice(0, -1).forEach(el => this.dropOverlay(el));
      const top = landed[landed.length - 1];
      top.getAnimations().forEach(a => a.cancel());
      Object.assign(top.style, {left: `${end.left}px`, top: `${end.top}px`, width: `${end.width}px`, height: `${end.height}px`});
      parked.set(motion.to!, [...(parked.get(motion.to!) ?? []), top]);
    } else {
      landed.forEach(el => this.dropOverlay(el));
    }
  }

  private async riffle(board: HTMLElement, cellId: number, parked: Map<number, HTMLElement[]>, speed: number) {
    const resting = parked.get(cellId) ?? [];
    const target = (resting[resting.length - 1] ?? this.cell(board, cellId)?.querySelector('app-card')) as HTMLElement | null;
    if (!target) return;
    const animation = target.animate([
      {transform: 'rotate(0) translateX(0)'},
      {transform: 'rotate(-7deg) translateX(-6px)'},
      {transform: 'rotate(6deg) translateX(6px)'},
      {transform: 'rotate(-4deg) translateX(-3px)'},
      {transform: 'rotate(0) translateX(0)'},
    ], {duration: SHUFFLE_MS * speed, easing: 'ease-in-out'});
    this.running.add(animation);
    await animation.finished.then(() => undefined, () => undefined);
    this.running.delete(animation);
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

  /** A card drawn over the page at a card position. */
  private cardElement(card: CardMotion['card'], look: ResolvedAppearance, at: DOMRect): HTMLElement {
    const el = document.createElement('div');
    el.className = 'flying-card' + (card ? '' : ` back back-${look.cardBack}`);
    Object.assign(el.style, {
      position: 'fixed', left: `${at.left}px`, top: `${at.top}px`, width: `${at.width}px`, height: `${at.height}px`,
      zIndex: '1000', pointerEvents: 'none', borderRadius: '8% / 6%', overflow: 'hidden', background: '#fdfaf2',
      boxShadow: '0 10px 24px rgba(0,0,0,.45)', boxSizing: 'border-box', containerType: 'inline-size',
    } as Partial<CSSStyleDeclaration>);
    if (card) {
      const face = buildFaceElement(card, look.cardFace);
      Object.assign(face.style, {width: '100%', height: '100%', display: 'block'});
      el.appendChild(face);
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

/** Where a card sits in a cell: the card's own box when there is one, else a 3:4 box centred in the cell. */
function cardRect(cell: HTMLElement): DOMRect {
  const card = cell.querySelector('.card') as HTMLElement | null;
  if (card) return card.getBoundingClientRect();
  const r = cell.getBoundingClientRect();
  const height = Math.min(r.height, r.width * 4 / 3);
  const width = height * 3 / 4;
  return new DOMRect(r.left + (r.width - width) / 2, r.top + (r.height - height) / 2, width, height);
}

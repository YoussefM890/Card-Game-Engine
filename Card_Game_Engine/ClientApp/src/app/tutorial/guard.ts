import {findPlace, placeOf, splitPlace, wholeSelector} from '../shared/places/places';
import {partsOf} from './gifts';
import {Rights} from './walk';

/**
 * v0.63: in a chapter only what the step needs works, so nothing can go wrong that Sam knows nothing about. Every press of the
 * player comes by here before the app gets it; what Sam's own hands do on the page passes. Nothing that is held back stays without
 * an answer: `said` tells the runner what it was.
 */

/** What the runner knows when something is pressed. */
export interface Now {
  /** Null: something is on its way (a card flies, Sam writes), and nothing works for the moment. */
  rights: Rights | null;
  /** Why the thing (its data-focus mark), or a button that adds to it, is not to be touched: mostly it was finished before this step. */
  heldThing(thing: string, adds: boolean): Held | null;
  /** So was this cell, for the tool that is held. */
  cellHeld(cell: number): Held | null;
  /** The tool that is held draws over cells. (Pick would move them.) */
  draws: boolean;
  /** Sam's own button at the table, as a place. */
  hisButton: string;
}

/** Why something doesn't work: not its turn, finished already, Sam keeps him off it, the cell of the deck, Sam's own button or chair, or only for a moment. */
export type Held = 'first' | 'finished' | 'off' | 'deck' | 'button' | 'chair' | 'her-chair' | 'moment';

/** Sam himself, and what a person needs whatever the step is. */
const SAMS = '.sam-strip, app-sam-stage, .sam-end', ASIDE = 'app-sam-sound, .sam-aside', WRITING = '.sam-strip.writes', FREE = '.mat-mdc-snack-bar-container, .cdk-overlay-backdrop';
/** In the top bar: these have their steps; the rest of it (Leave, Look & feel, the guide, the sound) is free. */
const HAVE_STEPS = '[data-place="bar.build"], [data-place="bar.play"], .invite-split, .builder-bar, app-variants-bar, .lobby-variants';
/** Puts a dialog or a message away. */
const CLOSES = '[mat-dialog-close], .mat-mdc-dialog-close, app-dialog-header button, [aria-label^="Close"], [data-place="table.see"]';
/** These only open a page, so they work whatever the step is: the menu, the button of the checks that stands above every page, and the way from a mistake to its place. */
export const OPENS = ['menu', 'builder.checks', 'checks.go'];
const WAYS = OPENS.map(id => wholeSelector(placeOf(id)!)).join(', ');
/** On a page of the builder: only looking. */
const LOOKS = '.fold-btn, .rule .summary, .variable-summary, summary';
/** How big the board is: finished, but for the step that names it. */
const SIZE = '[data-place="board.size"]';
/** Pressed often, one press after the other. Everywhere else a double click is one click: it must not switch something on and off. */
const OFTEN = '[aria-label^="Fewer"], [aria-label^="More"]';
const COPIES = '[aria-label^="Duplicate"]';
/** Something one can press or write in. (Else a click is only a click: nothing happens, and nobody says anything.) */
const CONTROLS = 'button, a, input, textarea, select, label, summary, mat-select, mat-option, mat-checkbox, mat-slide-toggle, [role=button], [role=option], [role=menuitem], [contenteditable=true]';
const HANDS = ['pointer', 'grab', 'crosshair', 'not-allowed'];
const WRITES = 'input, textarea, select, mat-select, [contenteditable=true]';
const OVERLAY = '.cdk-overlay-container, .formula-complete';
const THING = '[data-focus^="/"], [data-focus^="player:"], [data-focus^="button:"], [data-focus^="variable:"], [data-focus^="permission:"], [data-focus^="timer:"]';

/** Is it this place, or in it? (Of several that look the same, the one that lights up.) */
const isIn = (ref: string, target: Element) => (placeOf(ref)?.last && !splitPlace(ref).which ? [findPlace(ref)] : partsOf(ref)).some(part => part?.contains(target));

const BOARD = 'app-board-page app-grid, app-board-page .overlay', CELL = '[data-place^="board.cell:"]';
const cellOf = (element: Element | null) => Number(element?.closest<HTMLElement>(CELL)?.dataset['place']!.split(':')[1] ?? NaN);

const PRESSES = ['pointerdown', 'mousedown', 'touchstart', 'pointerup', 'click', 'dblclick'] as const;

export class Guard {
  /** What opened the list or the dialog that is open now: the page the player builds on, or the top bar (then all of it works). */
  private fromPage = false;
  /** Where the press that was held back began: answered when it ends there. */
  private down: { x: number, y: number } | null = null;
  private answered = 0;
  /** He draws over the cells of the board. */
  private drawing = false;
  /** The press that is under way, and works. */
  private going: number | null = null;

  constructor(private readonly now: () => Now | null, private readonly acted: () => void, private readonly said: (why: Held) => void) {
    PRESSES.forEach(kind => window.addEventListener(kind, this.press, {capture: true, passive: false}));
    window.addEventListener('pointermove', this.move, true);
    window.addEventListener('keydown', this.key, true);
    window.addEventListener('beforeinput', this.key, true);
  }

  stop() {
    window.removeEventListener('pointermove', this.move, true);
    PRESSES.forEach(kind => window.removeEventListener(kind, this.press, true));
    window.removeEventListener('keydown', this.key, true);
    window.removeEventListener('beforeinput', this.key, true);
  }

  private readonly press = (event: Event) => {
    const target = event.target, begins = event.type === 'pointerdown';
    if (!event.isTrusted || !(target instanceof Element)) return;
    if ((event as MouseEvent).detail > 1 && ['click', 'mousedown'].includes(event.type) && (this.now() || target.closest(SAMS)) && !target.closest(`${WRITES}, ${OFTEN}`)) {
      event.preventDefault();
      return event.stopImmediatePropagation();
    }
    const why = event.type === 'pointerup' && this.dropsWrong(event as PointerEvent) || this.held(target, begins);
    if (!why) {
      // (whoever clicks at Sam while he writes wants to read the whole line)
      if (begins && !target.closest(ASIDE) && !(target.closest(WRITING) && !target.closest(CONTROLS))) this.acted();
      if (begins) this.going = (event as PointerEvent).pointerId;
      if (event.type === 'pointerup') this.drawing = false;
      if (begins && target.closest(BOARD)) {
        const now = this.now();
        this.drawing = !now || !!now.rights?.page && now.draws;
        // (else a cell is only pressed, never pulled: that would move it to another place)
        if (!this.drawing) event.stopImmediatePropagation();
      }
      return;
    }
    // (a finger may still scroll the page from here)
    if (event.cancelable && event.type !== 'touchstart' && (event as PointerEvent).pointerType !== 'touch') event.preventDefault();
    event.stopImmediatePropagation();
    // A card that was pulled to where it doesn't belong goes back to where it lies
    if (event.type === 'pointerup' && this.going === (event as PointerEvent).pointerId) {
      document.dispatchEvent(new PointerEvent('pointercancel', {pointerId: this.going, bubbles: true}));
      if (target.closest('app-play-game')) this.said(why);
    }
    if (begins || event.type === 'pointerup') this.going = null;
    const at = event as MouseEvent;
    if (begins) this.down = {x: at.clientX, y: at.clientY};
    const ends = event.type === 'pointerup' && !!this.down && Math.hypot(at.clientX - this.down.x, at.clientY - this.down.y) < 12;
    // (a click with no press before it came from the keyboard)
    if (!ends && !(event.type === 'click' && performance.now() - this.answered > 500 && !at.detail)) return;
    this.answered = performance.now();
    this.down = null;
    this.said(why);
  };

  /** What he draws goes around the cells that are finished. */
  private readonly move = (event: PointerEvent) => {
    if (!this.drawing || !event.isTrusted) return;
    const cell = cellOf(document.elementFromPoint(event.clientX, event.clientY));
    if (!isNaN(cell) && this.now()?.cellHeld(cell)) event.stopImmediatePropagation();
  };

  private readonly key = (event: Event) => {
    const target = event.target;
    if (!event.isTrusted || !(target instanceof Element)) return;
    const {key, ctrlKey, metaKey} = event as KeyboardEvent, writes = target.closest(WRITES);
    const stop = () => {
      event.preventDefault();
      event.stopImmediatePropagation();
    };
    // Undo outside of a box would take finished things back
    if (!writes && (ctrlKey || metaKey) && /^[zy]$/i.test(key ?? '')) return this.now() ? stop() : undefined;
    if (!writes || ['Tab', 'Escape', 'Shift', 'Control', 'Alt', 'Meta'].includes(key) || (ctrlKey || metaKey) && /^[ca]$/i.test(key)) return;
    const why = this.held(target, false);
    if (!why) return this.acted();
    stop();
    if (event.type === 'keydown') this.said(why);
  };

  /** A card is pulled over a cell that isn't its place now. */
  private dropsWrong({pointerId}: PointerEvent): Held | null {
    const over = this.going === pointerId ? document.querySelector('app-play-game .drop-over')?.closest('[data-cell-id]') : null, now = over && this.now();
    return !now ? null : !now.rights ? 'moment' : now.rights.places.some(ref => isIn(ref, over!)) ? null : 'first';
  }

  /** Null: it works. */
  private held(target: Element, begins: boolean): Held | null {
    const now = this.now();
    if (!now || target.closest(SAMS)) return null;
    if (!target.closest(CONTROLS) && !HANDS.includes(getComputedStyle(target).cursor)) return null;
    const overlay = target.closest(OVERLAY);
    if (target.closest(FREE) || overlay && target.closest(CLOSES)) return null;
    if (!overlay && target.closest('app-nav') && !target.closest(HAVE_STEPS)) {
      if (begins) this.fromPage = true;
      return null;
    }
    const {rights} = now;
    if (!rights) return 'moment';
    const lit = rights.places.some(ref => isIn(ref, target));
    if (begins && !overlay) this.fromPage = rights.page;
    if (lit || overlay && this.fromPage) return null;
    if (overlay) return 'first';
    if (target.closest('[data-seat="-2"]')) return 'chair';
    if (target.closest('[data-seat="-3"]')) return 'her-chair';
    if (isIn(now.hisButton, target)) return 'button';
    if (target.closest(WAYS)) return null;
    if (target.closest(HAVE_STEPS)) return 'first';
    if (target.closest(LOOKS)) return null;
    // (a cell of the small board in a line is a part of that line)
    const cell = target.closest('[data-focus^="permission:"]') ? NaN : cellOf(target);
    if (!isNaN(cell)) return now.cellHeld(cell) ?? (rights.page ? null : 'first');
    if (target.closest(SIZE)) return 'finished';
    const why = this.heldThing(target, now);
    if (why) return why;
    return rights.page ? null : 'first';
  }

  /** The thing the control belongs to was made before. (A copy of it can always be made, where copying was handed out.) */
  private heldThing(target: Element, now: Now): Held | null {
    if (target.closest(COPIES)) return null;
    // (the bin and the handle of a rule stand beside it)
    const rule = target.closest('.rule-item'), adds = target.closest('.add-steps');
    const thing = (adds?.parentElement ?? target).closest(THING) ?? (rule?.contains(target) ? rule.querySelector('[data-focus^="/rules/"]') : null);
    return thing ? now.heldThing(thing.getAttribute('data-focus')!, !!adds) : null;
  }
}

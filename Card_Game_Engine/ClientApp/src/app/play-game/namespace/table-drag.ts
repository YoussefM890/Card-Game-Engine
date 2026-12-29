import {EarlyCard} from './card-motion-player';

/** Somewhere a card may be dropped: a cell, or a card lying in it (index). `shown`: the table may light it up. */
export interface DropTarget {
  cell: number;
  index: number | null;
  shown: boolean;
  /** The player chooses the card's place among those already there. */
  places: boolean;
}

/** What the drag asks of the table (the play screen). */
export interface DragTable {
  board(): HTMLElement | null;
  /** Where the card at this place may be dropped now (empty: it can't be dragged). */
  targets(cell: number, index: number): DropTarget[];
  /** The cell moves its own cards while the finger stays over it (its own order). */
  ordersItself(cell: number): boolean;
  /** Takes the card into the hand (null: it can't be drawn). */
  take(cell: number, index: number): EarlyCard | null;
  /** The place a card held here would take in this cell; the cards there make room for it. */
  placeAt(cell: number, x: number, y: number): number;
  /** No cell makes room any more. */
  closeUp(): void;
  drop(target: DropTarget, place: number | null, card: EarlyCard): void;
  /** Dropped nowhere. */
  dropNowhere(card: EarlyCard): void;
  /** The game moved the card out of the hand meanwhile: nothing is held any more. */
  taken(): void;
}

/** A pointer that moved this far (px) drags; less is still a tap or a long press. */
const MOUSE_MOVED = 6;
const FINGER_MOVED = 10;
/** A finger covers what it holds: the card floats this much of its height above it. */
const ABOVE_FINGER = .35;

/** Whether a point is outside a box by more than `by` px: a card dragged that far leaves its cell. */
export function outOf(box: DOMRect, x: number, y: number, by = 14): boolean {
  return x < box.left - by || x > box.right + by || y < box.top - by || y > box.bottom + by;
}

/**
 * v0.56: dragging a card from its cell to another one. Tapping stays as it was: it only begins once the pointer has moved,
 * so a tap still picks and holding still shows the card big (CardZoomService, which then keeps the moves to itself).
 * What may be dragged where comes from the server (DragTable); a card that can be dragged doesn't scroll the page
 * (touch-action in the styles), everything around it still does.
 */
export class TableDrag {
  /** `dx`, `dy`: from the pointer to the middle of the card, taken at once (a hand that is being reordered moves the card itself). */
  private press: { id: number, x: number, y: number, dx: number, dy: number, cell: number, index: number, touch: boolean } | null = null;
  private held: { card: EarlyCard, dx: number, dy: number, targets: DropTarget[], over: DropTarget | null, place: number | null } | null = null;
  private lit = new Set<Element>();
  private noClickUntil = 0;
  private readonly stop = new AbortController();

  constructor(private table: DragTable) {
    const on = <K extends keyof DocumentEventMap>(type: K, act: (event: DocumentEventMap[K]) => void) =>
      document.addEventListener(type, act, {signal: this.stop.signal});
    on('pointerdown', event => this.onDown(event));
    on('pointermove', event => this.onMove(event));
    on('pointerup', event => this.onUp(event));
    on('pointercancel', event => event.pointerId === this.press?.id && this.cancel());
    on('keydown', event => event.key === 'Escape' && this.cancel());
    // The click that ends a drag is no tap
    window.addEventListener('click', event => {
      if (performance.now() >= this.noClickUntil) return;
      this.noClickUntil = 0;
      event.stopPropagation();
      event.preventDefault();
    }, {capture: true, signal: this.stop.signal});
  }

  /** A card is in the hand. */
  get holding(): boolean {
    return !!this.held;
  }

  destroy() {
    this.cancel();
    this.stop.abort();
  }

  /** The card goes back where it lies. */
  cancel() {
    const held = this.held;
    this.end();
    if (held?.card.gone) this.table.taken();
    else if (held) this.table.dropNowhere(held.card);
  }

  private onDown(event: PointerEvent) {
    this.noClickUntil = 0;
    if (this.press || event.button !== 0 || !event.isPrimary) return;
    const at = this.cardAt(event.target);
    if (!at) return;
    const {clientX: x, clientY: y} = event, box = at.drawn.getBoundingClientRect();
    this.press = {id: event.pointerId, x, y, dx: box.left + box.width / 2 - x, dy: box.top + box.height / 2 - y, touch: event.pointerType !== 'mouse', cell: at.cell, index: at.index};
  }

  private onMove(event: PointerEvent) {
    const press = this.press;
    if (press?.id !== event.pointerId) return;
    const {clientX: x, clientY: y} = event;
    if (!this.held) {
      if (Math.hypot(x - press.x, y - press.y) < (press.touch ? FINGER_MOVED : MOUSE_MOVED)) return;
      const box = this.cellOf(press.cell)?.getBoundingClientRect();
      if (!box || (this.table.ordersItself(press.cell) && !outOf(box, x, y))) return;
      const targets = this.table.targets(press.cell, press.index);
      const card = targets.length ? this.table.take(press.cell, press.index) : null;
      if (!card) {
        this.press = null; // nothing to drag here: it stays a tap that slipped
        return;
      }
      const lay = card.spot();
      const within = (away: number, size: number) => Math.max(-size / 2, Math.min(size / 2, away));
      card.held = true;
      this.held = {card, dx: within(press.dx, lay.width), dy: within(press.dy, lay.height) - (press.touch ? lay.height * ABOVE_FINGER : 0), targets, over: null, place: null};
      for (const target of targets) if (target.shown) this.light(this.drawn(target), 'drop-here');
    }
    const held = this.held;
    if (held.card.gone) {
      this.end();
      return this.table.taken();
    }
    held.card.follow(x + held.dx, y + held.dy);
    this.over(x, y);
  }

  private onUp(event: PointerEvent) {
    if (this.press?.id !== event.pointerId) return;
    const held = this.held;
    if (held && !held.card.gone) this.over(event.clientX, event.clientY);
    this.end();
    if (!held) return;
    if (held.card.gone) return this.table.taken();
    this.noClickUntil = performance.now() + 300;
    if (held.over) this.table.drop(held.over, held.place, held.card);
    else this.table.dropNowhere(held.card);
  }

  /** What the held card is over now: what lies under the pointer, else under the middle of the card. */
  private over(x: number, y: number) {
    const held = this.held!;
    const target = this.targetAt(x, y) ?? this.targetAt(x + held.dx, y + held.dy);
    if (held.place !== null && !(target?.places && target.cell === held.over?.cell)) this.table.closeUp();
    held.place = target?.places ? this.table.placeAt(target.cell, x + held.dx, y + held.dy) : null;
    if (target === held.over) return;
    if (held.over) this.drawn(held.over)?.classList.remove('drop-over');
    held.over = target;
    if (target) this.light(this.drawn(target), 'drop-over');
  }

  private targetAt(x: number, y: number): DropTarget | null {
    for (const el of document.elementsFromPoint(x, y)) {
      const at = this.cardAt(el) ?? this.cellAt(el);
      if (!at) continue;
      const here = this.held!.targets.filter(target => target.cell === at.cell);
      return here.find(target => target.index !== null && target.index === at.index) ?? here.find(target => target.index === null) ?? null;
    }
    return null;
  }

  private light(el: Element | null, name: string) {
    if (!el) return;
    el.classList.add(name);
    this.lit.add(el);
  }

  private end() {
    this.press = null;
    this.held = null;
    this.lit.forEach(el => el.classList.remove('drop-here', 'drop-over'));
    this.lit.clear();
    this.table.closeUp();
  }

  private drawn(target: DropTarget): Element | null {
    const cell = this.cellOf(target.cell);
    return target.index === null ? cell : cell?.querySelector(`.placed[data-index="${target.index}"]`) ?? cell;
  }

  private cellOf(id: number): HTMLElement | null {
    return this.table.board()?.querySelector<HTMLElement>(`[data-cell-id="${id}"]`) ?? null;
  }

  private cellAt(target: EventTarget | null): { cell: number, index: number | null } | null {
    const cell = (target as Element | null)?.closest?.<HTMLElement>('[data-cell-id]');
    return cell && this.table.board()?.contains(cell) ? {cell: Number(cell.dataset['cellId']), index: null} : null;
  }

  /** The card under a point: its cell and its place there (0 = the top, a pile's card). */
  private cardAt(target: EventTarget | null): { cell: number, index: number, drawn: Element } | null {
    const at = this.cellAt(target);
    if (!at) return null;
    const placed = (target as Element).closest<HTMLElement>('.placed');
    if (placed) return {cell: at.cell, index: Number(placed.dataset['index']), drawn: placed};
    const pile = this.cellOf(at.cell)?.querySelector('app-cell-cards') ? null : (target as Element).closest('app-card');
    return pile ? {cell: at.cell, index: 0, drawn: pile} : null;
  }
}

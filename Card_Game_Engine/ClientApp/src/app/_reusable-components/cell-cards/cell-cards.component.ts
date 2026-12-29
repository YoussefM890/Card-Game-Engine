import {Component, ElementRef, NgZone, OnDestroy, OnInit, computed, effect, inject, input, output, signal, untracked} from '@angular/core';
import {CardComponent} from "../card/card.component";
import {Card} from "../../play-game/namespace/classes/card";
import {looksEmpty, shownAlone} from "../card/card-visuals";
import {clipsOf} from "./cell-clip";
import {jumpingCards} from "./cell-jumps";
import {CardPlace, Facing, placeCards} from "./cell-layouts";
import {LastPainted, sameKeys} from "./last-painted";
import {toSignal} from "@angular/core/rxjs-interop";
import {map} from "rxjs";
import {ThemeService} from "../../shared/services/theme.service";
import {outOf} from "../../play-game/namespace/table-drag";

/** How long cards take to slide to new places when a cell is put in order (the scss uses the same time). */
const REORDER_MS = 420;

/** These cards and one more, whichever: only how many there are counts for their places. */
const withOneMore = (cards: Card[]): Card[] => [...cards, {id: 0} as Card];

interface PlacedCard {
  card: Card;
  /** Index in the cell, 0 = top (newest). */
  index: number;
  place: CardPlace;
  /** Stacking order: the top card above the others. */
  z: number;
  /** Keeps a card's element between updates: its id, or for a face-down card its name on this screen. */
  key: string | number;
}

/**
 * The cards of one cell drawn with its layout (pile, scatter, fan, row, grid, cascade). Measures its own size and
 * places the cards with the layout functions. Looks only: which cards may be picked comes from the server
 * (pickable), and a click on a card is reported to the board.
 */
@Component({
  selector: 'app-cell-cards',
  imports: [CardComponent],
  template: `
    @for (item of drawn(); track item.key) {
      <div class="placed" [attr.data-card-id]="item.card.id || null" [attr.data-index]="item.index"
           [attr.data-rotate]="item.place.rotate" [attr.data-key]="item.key" [class.reordering]="reordering().has(item.card.id ?? 0)" [class.quick]="quick()"
           [class.shows-now]="showsNow().has(item.key)"
           [class.pickable]="isPickable(item)" [class.not-pickable]="isNotPickable(item)"
           [class.picked]="isPicked(item)"
           [class.chosen]="chosenOrder(item) !== null"
           [class.can-drag]="canDrag(item) || !!leaves()?.has(item.index)" [class.dragged]="dragged(item)"
           [style.left.px]="left(item)" [style.top.px]="top(item)"
           [style.width.px]="item.place.width" [style.height.px]="item.place.height"
           [style.transform]="turn(item)"
           [style.z-index]="level(item)"
           (pointerenter)="onPoint(item.card, $event)" (pointerleave)="onPointAway(item.card)"
           (pointerdown)="onDown(item, $event)" (pointermove)="onMove($event)" (pointerup)="onUp($event)"
           (pointercancel)="onCancel()" (click)="onClick(item, $event)">
        <app-card class="max" [card]="item.card" [style.clip-path]="clips().get(item.key) ?? null"></app-card>
        @if (chosenOrder(item); as order) {
          <span class="pick-badge" aria-hidden="true">{{ order }}</span>
        }
      </div>
    }
    @if (shownFully(); as item) {
      <div class="shown-fully" [class.pickable]="isPickable(item)" [class.not-pickable]="isNotPickable(item)"
           [class.picked]="isPicked(item)"
           [class.chosen]="chosenOrder(item) !== null"
           [style.left.px]="item.place.x - item.place.width / 2" [style.top.px]="item.place.y - item.place.height / 2"
           [style.width.px]="item.place.width" [style.height.px]="item.place.height"
           [style.transform]="turn(item)">
        <app-card class="max" [card]="item.card"></app-card>
        @if (chosenOrder(item); as order) {
          <span class="pick-badge" aria-hidden="true">{{ order }}</span>
        }
      </div>
    }
    @if (showCount()) {
      <span class="count" [attr.title]="count() + ' cards'"
            [style.right.px]="countAt().right" [style.bottom.px]="countAt().bottom">{{ count() }}</span>
    }
  `,
  styleUrl: './cell-cards.component.scss',
})
export class CellCardsComponent implements OnInit, OnDestroy {
  private host = inject(ElementRef<HTMLElement>);

  /** The cards to draw, from the top down (the server sends as many as the layout shows). */
  readonly cards = input<Card[]>([]);
  readonly layout = input<string | null>(null);
  /** v0.61: the last card of a scatter lies anywhere: each card says where (card.at). */
  readonly anywhere = input<boolean>(false);
  /** How many cards the cell holds (may be more than are drawn). */
  readonly count = input<number>(0);
  /** Cards the viewer may pick from this cell now (null: picking single cards doesn't apply here). */
  readonly pickable = input<Set<number> | null>(null);
  /** The card picked up from this cell, if any. */
  readonly picked = input<number | null>(null);
  /** The same for a card the viewer can't see (it has no id): its place in the cell. */
  readonly pickedIndex = input<number | null>(null);
  /** Cards the viewer can't see but may take, by their place in the cell (another player's fanned hand). */
  readonly takeable = input<Set<number> | null>(null);
  /** How many squares of the board the cell spans (a merged cell), and which way its cards face. */
  readonly span = input<{ cols: number, rows: number }>({cols: 1, rows: 1});
  readonly facing = input<Facing>('up');
  /** v0.39: cards in a row across the cell (true) or sideways (false), decided by the board; null = by the cell's shape. */
  readonly across = input<boolean | null>(null);
  /** v0.39: one middle square of the board in px, the size a single card keeps (null = the cell's own squares). */
  readonly unit = input<{ width: number, height: number } | null>(null);
  /** v0.39: the table's one card size (height in px), or null for no limit (your own hand, older boards). */
  readonly maxCard = input<number | null>(null);
  /** v0.42: the viewer picks from this cell (their own hand): a crowded fan or row may wrap into two rows. */
  readonly wrap = input<boolean>(false);
  /**
   * Player actions (v0.38): the places of the cards that glow because they can be clicked to start an action or
   * picked for one (they look like cards that can be picked up; the others look as usual, never dimmed).
   */
  readonly glow = input<Set<number> | null>(null);
  /** Player actions: the cards picked so far, by place in the cell, with their order (1, 2, 3...) for the badge. */
  readonly chosen = input<Map<number, number> | null>(null);
  /** A card was clicked: its id (0 for a face-down card) and its place in the cell (0 = the top card). */
  readonly cardClick = output<{ cardId: number, index: number, event: MouseEvent }>();
  /** v0.39: the viewer may drag this cell's cards into their own order (the cell lets players reorder). */
  readonly reorder = input<boolean>(false);
  /** v0.39: a card was dragged to another place in the cell (toIndex: its new place, 0 = the top). */
  readonly cardMove = output<{ cardId: number, toIndex: number }>();

  /** v0.56: the cards that may be dragged to another cell, by their place (table-drag.ts). */
  readonly cell = input<number | null>(null);
  readonly leaves = input<Set<number> | null>(null);
  /** v0.56: the place a card from another cell is held over: the cards make room for it there. */
  readonly gap = signal<number | null>(null);

  private size = signal({width: 0, height: 0});
  private observer: ResizeObserver | null = null;

  /** The cards in the order the viewer sees when nothing is dragged: the cell's, or the order just dropped (until
   * the server's answer arrives). Every drag counts places in this order. */
  private shown = computed<Card[]>(() => inOrder(this.cards() ?? [], this.dropped()));

  /** The cards in the order they are drawn: the shown order, or the order being dragged. */
  private ordered = computed<Card[]>(() => {
    const cards = this.shown();
    const drag = this.drag();
    return drag?.moved && drag.to !== drag.from ? inOrder(cards, moved(ids(cards), drag.from, drag.to)) : cards;
  });

  /** The places of the shown cards: where a dragged card would go is measured on these. */
  private basePlaces = computed(() => this.layOut(this.shown()));

  readonly placed = computed<PlacedCard[]>(() => {
    const cards = this.ordered();
    const gap = this.gap();
    const places = gap === null ? this.layOut(cards) : this.layOut(withOneMore(cards)).filter((_, place) => place !== gap);
    // Face-down cards go by the name the play screen gave them, else they are counted from the bottom, so a card
    // arriving on top is a new element.
    return places.length ? cards.map((card, index) => ({
      card, index, place: places[index], z: cards.length - index, key: card.id || card.back || `back-${cards.length - 1 - index}`,
    })) : [];
  });

  /** One of these cards is held over this place, or was dropped there (`stays`: until the server's answer): it lies there now. */
  orderAs(cardId: number, place: number, stays: boolean) {
    const order = ids(this.cards() ?? []), from = order.indexOf(cardId);
    if (from < 0) return;
    if (this.droppedTimer) clearTimeout(this.droppedTimer);
    this.droppedTimer = stays ? setTimeout(() => this.endDropped(), DROPPED_MS) : null;
    this.dropped.set(moved(order, from, place));
  }

  /** Nobody holds a card over these any more. */
  closeUp() {
    this.gap.set(null);
    if (this.dropped() && !this.droppedTimer) this.dropped.set(null);
  }

  /** The place nearest to a point of the screen, for a card that joins these (or, `among`, is one of them). */
  placeAt(x: number, y: number, among = false): number {
    const box = (this.host.nativeElement as HTMLElement).getBoundingClientRect();
    const places = this.layOut(among ? this.shown() : withOneMore(this.shown()));
    const far = places.map(place => Math.hypot(place.x - (x - box.left), place.y - (y - box.top)));
    return Math.max(0, far.indexOf(Math.min(...far)));
  }

  private layOut(cards: Card[]) {
    const {width, height} = this.size();
    if (!cards.length || !width || !height) return [];
    const {cols, rows} = this.span();
    return placeCards(this.layout(), cards.length, width, height, cards.map(c => c.id ?? 0),
      {
        unitWidth: this.unit()?.width ?? width / Math.max(1, cols),
        unitHeight: this.unit()?.height ?? height / Math.max(1, rows),
        facing: this.facing(),
        across: this.across() ?? undefined,
        square: cols === 1 && rows === 1,
        maxCard: this.maxCard() ?? undefined,
        wrap: this.wrap(),
        spots: this.anywhere() ? cards.map(card => card.at) : undefined,
      });
  }

  /**
   * v0.39, dragging a card into another place (cells that let players reorder): the card follows the pointer
   * and the others make room. It only starts once the pointer has moved a little, so a tap or a click still picks.
   */
  readonly drag = signal<{ id: number, from: number, to: number, startX: number, startY: number, x: number, y: number,
    moved: boolean, pointer: number } | null>(null);
  /** The order just dropped, kept until the server's answer arrives (then the cell's own order counts again). */
  private dropped = signal<number[] | null>(null);
  private droppedTimer: ReturnType<typeof setTimeout> | null = null;
  private dragJustEnded = false;

  /**
   * The cards in the order their elements stand in the page: always the same order (by key), whatever the order
   * in the cell. An element that changes place in the page restarts, so it would jump instead of sliding; z-index
   * alone says which card lies on top.
   */
  readonly drawn = computed<PlacedCard[]>(() =>
    [...this.placed()].sort((a, b) => String(a.key) < String(b.key) ? -1 : 1));

  /** Added to the z-index of a card that jumps over others, so it passes in front of every card that stays. */
  readonly LIFTED = 100;

  /**
   * Cards jumping over others while the same cards stay (Sort Cards, a shuffled hand): they lift and pass in
   * front while they slide. The cards that keep their order among themselves only slide aside underneath, and
   * cards already in place don't move.
   */
  readonly reordering = signal<Set<number>>(new Set());
  /** v0.61: the game shows it fast: in half the time. */
  readonly quick = signal(false);
  private lastOrder: number[] = [];
  private reorderTimer: ReturnType<typeof setTimeout> | null = null;

  /**
   * The player's own choice (Look & feel): the card under the mouse is shown fully. A copy of it is drawn over
   * the cell's cards and lets the mouse through, so the cards keep reacting where they always did: a raised card
   * never stands in the way of the next one. Only where cards overlap in order (not a pile or a scatter), only
   * cards the viewer sees, and not while cards are changing places.
   */
  private showHovered = toSignal(inject(ThemeService).appearance$.pipe(map(look => look.showHoveredCard)),
    {initialValue: false});
  private pointedAt = signal<number | null>(null);
  readonly shownFully = computed<PlacedCard | null>(() => {
    const id = this.pointedAt();
    if (!id || !this.showHovered() || this.reordering().size || this.drag()?.moved || !this.spreadInOrder()) return null;
    return this.placed().find(item => item.card.id === id && item.card.isFaceUp) ?? null;
  });
  private spreadInOrder = computed(() => !['pile', 'scatter', null, undefined].includes(this.layout()));

  /**
   * v0.39: the count stands at the bottom-right corner of the cards themselves, not of the cell: with Fill the
   * table a card is often much smaller than its cell. Px from the cell's right and bottom edges.
   */
  readonly countAt = computed(() => {
    const {width, height} = this.size();
    let right = 0, bottom = 0;
    for (const {place} of this.placed()) {
      const turn = place.rotate * Math.PI / 180;
      const cos = Math.abs(Math.cos(turn)), sin = Math.abs(Math.sin(turn));
      right = Math.max(right, place.x + (place.width * cos + place.height * sin) / 2);
      bottom = Math.max(bottom, place.y + (place.width * sin + place.height * cos) / 2);
    }
    const inside = (edge: number, size: number) => Math.max(2, Math.min(size - edge - 6, size - 24));
    return {right: inside(right, width), bottom: inside(bottom, height)};
  });

  /** A hand-like layout shows how many cards it holds (most useful for someone else's hand). */
  readonly showCount = computed(() => this.count() > 1 && !['pile', 'scatter', null, undefined].includes(this.layout())
    && !looksEmpty({cards: this.cards(), count: this.count()}));

  /** How high a card lies: the top card above the others, one that jumps over them, is picked or is dragged above all. */
  level(item: PlacedCard): number {
    return item.z + (this.reordering().has(item.card.id ?? 0) || this.chosenOrder(item) !== null || this.dragged(item) ? this.LIFTED : 0);
  }

  // ---- v0.57: cards the table shows through never show the cards under them (cell-clip.ts)
  private backPicked = toSignal(inject(ThemeService).appearance$.pipe(map(look => look.cardBackPicked)), {initialValue: false});
  private alone = computed(() => new Map(this.placed().map(item => [item.key, shownAlone(item.card, this.backPicked())])));
  private anyAlone = computed(() => [...this.alone().values()].some(alone => alone && alone !== 'nothing'));
  /** v0.61: cards nobody sees now, and those nobody saw when the page was last painted (it works its cards out several times in between). */
  private unseen = computed(() => new Set([...this.alone()].filter(([, alone]) => alone === 'nothing').map(([key]) => key)), {equal: sameKeys});
  private wasUnseen = new LastPainted<Set<string | number>>(new Set());
  /** v0.61: cards that showed nothing until this change: they are simply where they lie now, nothing of them slides there. */
  readonly showsNow = computed(() => new Set(this.placed().map(item => item.key).filter(key => this.wasUnseen.seen.has(key))));
  /** Cards still on their way here: what lies under them shows until they land (the play screen marks them). */
  private onTheWay = signal<Set<string>>(new Set());
  private landings: MutationObserver | null = null;
  /** What is drawn of each card, by its key; empty in a cell where every card has a card behind it. */
  readonly clips = computed<Map<string | number, string | null>>(() => {
    const items = this.placed();
    if (items.length < 2 || !this.anyAlone()) return new Map();
    const sorted = [...items].sort((a, b) => this.level(b) - this.level(a)), full = this.shownFully(), away = this.onTheWay();
    const byKey = (clips: (string | null)[]) => new Map(sorted.map((item, i) => [item.key, clips[i]]));
    const lying = sorted.map(item => ({
      place: item.place, alone: this.alone().get(item.key) ?? null, away: this.dragged(item) || away.has(String(item.key)),
      lift: this.isPicked(item) || this.chosenOrder(item) !== null ? 0.18 : this.isPickable(item) ? 0.08 : 0,
    }));
    const heap = this.layout() === 'scatter';
    if (!full) return byKey(clipsOf(lying, heap));
    // The card under the mouse, drawn once more over the others: they make room for it, itself stays whole
    const whole = {...lying[sorted.findIndex(item => item.key === full.key)], away: false};
    return byKey(clipsOf([whole, ...lying], heap).slice(1)).set(full.key, null);
  });

  private watchLandings() {
    const host = this.host.nativeElement as HTMLElement;
    const look = () => {
      const now = new Set(Array.from(host.querySelectorAll<HTMLElement>('.placed.in-flight')).map(el => el.dataset['key'] ?? ''));
      const known = untracked(() => this.onTheWay());
      if (now.size !== known.size || [...now].some(key => !known.has(key))) this.onTheWay.set(now);
    };
    this.landings = new MutationObserver(look);
    this.landings.observe(host, {subtree: true, childList: true, attributes: true, attributeFilter: ['class']});
    look();
  }

  constructor() {
    const zone = inject(NgZone);
    effect(() => {
      const unseen = this.unseen();
      zone.runOutsideAngular(() => this.wasUnseen.next(unseen));
    });
    effect(() => {
      const needed = this.anyAlone();
      if (needed && !this.landings) this.watchLandings();
      if (needed || !this.landings) return;
      this.landings.disconnect();
      this.landings = null;
      this.onTheWay.set(new Set());
    });
    // The server's answer ends a dropped order: the cell in that order, or other cards in it. An older state that
    // arrives first (bots' moves still showing) keeps it; a refused move shows the cell's order after a while.
    effect(() => {
      const order = ids(this.cards() ?? []);
      const dropped = untracked(() => this.dropped());
      if (dropped) {
        const same = order.length === dropped.length && order.every((id, i) => id === dropped[i]);
        const others = order.length !== dropped.length || order.some(id => !dropped.includes(id));
        if (same || others) untracked(() => this.endDropped());
        // the viewer's own drop already stands where the server puts it (or still shows): nothing lifts
        if (!others) {
          this.lastOrder = order;
          return;
        }
      }
      const last = this.lastOrder;
      this.lastOrder = order;
      // (one nobody sees, or saw until now, doesn't lift: it would lie over the others and take their clicks)
      const jumping = jumpingCards(last, order, untracked(() => new Set([...this.unseen(), ...this.showsNow()])));
      // (v0.61: the play screen says how this change is shown, card-motion-player: 0: they simply lie in their new order)
      const pace = Number((this.host.nativeElement as HTMLElement).dataset['pace'] ?? 1);
      if (!jumping.length || !pace) return;
      untracked(() => {
        this.quick.set(pace < 1);
        this.reordering.set(new Set(jumping));
      });
      if (this.reorderTimer) clearTimeout(this.reorderTimer);
      this.reorderTimer = setTimeout(() => this.reordering.set(new Set()), REORDER_MS * pace);
    });
  }

  ngOnInit(): void {
    this.measure();
    if (typeof ResizeObserver !== 'undefined') {
      this.observer = new ResizeObserver(() => this.measure());
      this.observer.observe(this.host.nativeElement);
    }
  }

  /** Lays the cards out for the size the cell has now (by itself a frame after it changed; the board may ask sooner). */
  measure() {
    const {clientWidth: width, clientHeight: height} = this.host.nativeElement as HTMLElement;
    const size = untracked(() => this.size());
    if (size.width !== width || size.height !== height) this.size.set({width, height});
  }

  ngOnDestroy(): void {
    this.observer?.disconnect();
    this.landings?.disconnect();
    if (this.reorderTimer) clearTimeout(this.reorderTimer);
    if (this.droppedTimer) clearTimeout(this.droppedTimer);
  }

  isPickable(item: PlacedCard): boolean {
    return (!!item.card.id && !!this.pickable()?.has(item.card.id)) || !!this.glow()?.has(item.index) ||
      (!item.card.id && !!this.takeable()?.has(item.index));
  }

  isPicked(item: PlacedCard): boolean {
    return item.card.id ? this.picked() === item.card.id : this.pickedIndex() !== null && this.pickedIndex() === item.index;
  }

  /** Dimmed: a cell where single cards may be taken, and this one may not (and nothing else makes it clickable). */
  isNotPickable(item: PlacedCard): boolean {
    return this.pickable() !== null && !this.isPickable(item);
  }

  /** The card's order among the picked ones (null: not picked). */
  chosenOrder(item: PlacedCard): number | null {
    return this.chosen()?.get(item.index) ?? null;
  }

  /**
   * The card's turn in the layout, then its lift (--lift, set by the stylesheet: a card that may be played rises
   * a little, a picked one more) along its own turn, so a tilted card in a fan rises out of the fan, not straight up
   * the screen.
   */
  turn(item: PlacedCard): string {
    return `rotate(${item.place.rotate}deg) translateY(var(--lift, 0%))`;
  }

  /**
   * The mouse is over a card. A finger has nothing to point with: a tap picks the card, and holding it shows it big
   * (CardZoomService).
   */
  onPoint(card: Card, event: PointerEvent) {
    if (event.pointerType === 'mouse' && card.id) this.pointedAt.set(card.id);
  }

  onPointAway(card: Card) {
    if (this.pointedAt() === card.id) this.pointedAt.set(null);
  }

  /** Every card reports its click, face-down ones too (by their place: they have no id). */
  onClick(item: PlacedCard, event: MouseEvent) {
    if (this.dragJustEnded) {
      this.dragJustEnded = false; // the click that ends a drag is not a pick
      return;
    }
    this.cardClick.emit({cardId: item.card.id ?? 0, index: item.index, event});
  }

  canDrag(item: PlacedCard): boolean {
    return this.reorder() && !!item.card.id && (this.cards()?.length ?? 0) > 1;
  }

  dragged(item: PlacedCard): boolean {
    const drag = this.drag();
    return !!drag?.moved && drag.id === item.card.id;
  }

  /** A dragged card's corner follows the pointer; the others stand at their places. */
  left(item: PlacedCard): number {
    const drag = this.drag();
    const x = this.dragged(item) ? drag!.x : item.place.x;
    return x - item.place.width / 2;
  }

  top(item: PlacedCard): number {
    const drag = this.drag();
    const y = this.dragged(item) ? drag!.y : item.place.y;
    return y - item.place.height / 2;
  }

  onDown(item: PlacedCard, event: PointerEvent) {
    if (!this.canDrag(item) || event.button !== 0) return;
    const at = this.pointAt(event);
    // the card keeps the pointer from the press on: a quick swipe that leaves it at once still drags it
    (event.currentTarget as HTMLElement | null)?.setPointerCapture?.(event.pointerId);
    this.drag.set({id: item.card.id!, from: item.index, to: item.index, startX: at.x, startY: at.y,
      x: item.place.x, y: item.place.y, moved: false, pointer: event.pointerId});
  }

  onMove(event: PointerEvent) {
    const drag = this.drag();
    if (!drag || drag.pointer !== event.pointerId) return;
    // Dragged out of its cell, the card is the table's (table-drag.ts)
    if (this.leaves()?.has(drag.from) && outOf(this.host.nativeElement.getBoundingClientRect(), event.clientX, event.clientY)) {
      this.drag.set(null);
      return;
    }
    const at = this.pointAt(event);
    const far = Math.hypot(at.x - drag.startX, at.y - drag.startY) > (event.pointerType === 'mouse' ? 6 : 10);
    if (!drag.moved && !far) return;
    const base = this.basePlaces();
    const start = base[drag.from];
    // The card keeps the spot under the pointer where it was grabbed; it goes to the nearest place
    const x = (start?.x ?? at.x) + at.x - drag.startX, y = (start?.y ?? at.y) + at.y - drag.startY;
    let to = drag.from, best = Infinity;
    base.forEach((place, i) => {
      const d = Math.hypot(place.x - x, place.y - y);
      if (d < best) [best, to] = [d, i];
    });
    this.drag.set({...drag, moved: true, x, y, to});
  }

  onUp(event: PointerEvent) {
    const drag = this.drag();
    if (!drag || drag.pointer !== event.pointerId) return;
    this.drag.set(null);
    if (!drag.moved) return;
    this.dragJustEnded = true;
    setTimeout(() => this.dragJustEnded = false, 0);
    if (drag.to === drag.from) return;
    this.dropped.set(moved(ids(this.shown()), drag.from, drag.to));
    if (this.droppedTimer) clearTimeout(this.droppedTimer);
    this.droppedTimer = setTimeout(() => this.endDropped(), DROPPED_MS);
    this.cardMove.emit({cardId: drag.id, toIndex: drag.to});
  }

  onCancel() {
    this.drag.set(null);
  }

  private endDropped() {
    if (this.droppedTimer) clearTimeout(this.droppedTimer);
    this.droppedTimer = null;
    this.dropped.set(null);
  }

  /** The pointer in the cell's own px. */
  private pointAt(event: PointerEvent): { x: number, y: number } {
    const box = (this.host.nativeElement as HTMLElement).getBoundingClientRect();
    return {x: event.clientX - box.left, y: event.clientY - box.top};
  }
}

/** How long a dropped order waits for the server's answer (bots' moves may show first). */
const DROPPED_MS = 8000;

function ids(cards: Card[]): number[] {
  return cards.map(c => c.id ?? 0);
}

/** The cards in the given order of ids (the cards as they are when the order doesn't fit them). */
function inOrder(cards: Card[], order: number[] | null): Card[] {
  if (!order || order.length !== cards.length) return cards;
  const byId = new Map(cards.map(c => [c.id ?? 0, c]));
  const result = order.map(id => byId.get(id));
  return result.every(c => !!c) ? result as Card[] : cards;
}

/** The ids with the one at `from` taken out and put at `to`. */
function moved(ids: number[], from: number, to: number): number[] {
  const result = [...ids];
  const [id] = result.splice(from, 1);
  result.splice(to, 0, id);
  return result;
}

import {Component, ElementRef, OnDestroy, OnInit, computed, effect, inject, input, output, signal, untracked} from '@angular/core';
import {CardComponent} from "../card/card.component";
import {Card} from "../../play-game/namespace/classes/card";
import {CardPlace, Facing, placeCards} from "./cell-layouts";
import {toSignal} from "@angular/core/rxjs-interop";
import {map} from "rxjs";
import {ThemeService} from "../../shared/services/theme.service";

/** How long cards take to slide to new places when a cell is put in order (the scss uses the same time). */
const REORDER_MS = 420;

interface PlacedCard {
  card: Card;
  /** Index in the cell, 0 = top (newest). */
  index: number;
  place: CardPlace;
  /** Stacking order: the top card above the others. */
  z: number;
  /** Keeps a card's element between updates: its id, or for a face-down card its place counted from the bottom. */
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
      <div class="placed" [attr.data-card-id]="item.card.id || null" [attr.data-top]="item.index === 0 ? '' : null"
           [attr.data-rotate]="item.place.rotate" [class.reordering]="reordering().has(item.card.id ?? 0)"
           [class.pickable]="isPickable(item)" [class.not-pickable]="isNotPickable(item)"
           [class.picked]="picked() !== null && picked() === item.card.id"
           [class.chosen]="chosenOrder(item) !== null"
           [style.left.px]="item.place.x - item.place.width / 2" [style.top.px]="item.place.y - item.place.height / 2"
           [style.width.px]="item.place.width" [style.height.px]="item.place.height"
           [style.transform]="turn(item)"
           [style.z-index]="item.z + (reordering().has(item.card.id ?? 0) || chosenOrder(item) !== null ? LIFTED : 0)"
           (pointerenter)="onPoint(item.card, $event)" (pointerleave)="onPointAway(item.card)"
           (click)="onClick(item, $event)">
        <app-card class="max" [card]="item.card"></app-card>
        @if (chosenOrder(item); as order) {
          <span class="pick-badge" aria-hidden="true">{{ order }}</span>
        }
      </div>
    }
    @if (shownFully(); as item) {
      <div class="shown-fully" [class.pickable]="isPickable(item)" [class.not-pickable]="isNotPickable(item)"
           [class.picked]="picked() !== null && picked() === item.card.id"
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
      <span class="count" [attr.title]="count() + ' cards'">{{ count() }}</span>
    }
  `,
  styleUrl: './cell-cards.component.scss',
})
export class CellCardsComponent implements OnInit, OnDestroy {
  private host = inject(ElementRef<HTMLElement>);

  /** The cards to draw, from the top down (the server sends as many as the layout shows). */
  readonly cards = input<Card[]>([]);
  readonly layout = input<string | null>(null);
  /** How many cards the cell holds (may be more than are drawn). */
  readonly count = input<number>(0);
  /** Cards the viewer may pick from this cell now (null: picking single cards doesn't apply here). */
  readonly pickable = input<Set<number> | null>(null);
  /** The card picked up from this cell, if any. */
  readonly picked = input<number | null>(null);
  /** How many squares of the board the cell spans (a merged cell), and which way its cards face. */
  readonly span = input<{ cols: number, rows: number }>({cols: 1, rows: 1});
  readonly facing = input<Facing>('up');
  /**
   * Player actions (v0.38): the places of the cards that glow because they can be clicked to start an action or
   * picked for one (they look like cards that can be picked up; the others look as usual, never dimmed).
   */
  readonly glow = input<Set<number> | null>(null);
  /** Player actions: the cards picked so far, by place in the cell, with their order (1, 2, 3...) for the badge. */
  readonly chosen = input<Map<number, number> | null>(null);
  /** A card was clicked: its id (0 for a face-down card) and its place in the cell (0 = the top card). */
  readonly cardClick = output<{ cardId: number, index: number, event: MouseEvent }>();

  private size = signal({width: 0, height: 0});
  private observer: ResizeObserver | null = null;

  readonly placed = computed<PlacedCard[]>(() => {
    const cards = this.cards() ?? [];
    const {width, height} = this.size();
    if (!cards.length || !width || !height) return [];
    const {cols, rows} = this.span();
    const places = placeCards(this.layout(), cards.length, width, height, cards.map(c => c.id ?? 0),
      {unitWidth: width / Math.max(1, cols), unitHeight: height / Math.max(1, rows), facing: this.facing()});
    // Face-down cards are counted from the bottom, so a card arriving on top is a new element.
    return cards.map((card, index) => ({
      card, index, place: places[index], z: cards.length - index, key: card.id || `back-${cards.length - 1 - index}`,
    }));
  });

  /**
   * The cards in the order their elements stand in the page: always the same order (by key), whatever the order
   * in the cell. An element that changes place in the page restarts, so it would jump instead of sliding; z-index
   * alone says which card lies on top.
   */
  readonly drawn = computed<PlacedCard[]>(() =>
    [...this.placed()].sort((a, b) => String(a.key).localeCompare(String(b.key), undefined, {numeric: true})));

  /** Added to the z-index of a card that jumps over others, so it passes in front of every card that stays. */
  readonly LIFTED = 100;

  /**
   * Cards jumping over others while the same cards stay (Sort Cards, a shuffled hand): they lift and pass in
   * front while they slide. The cards that keep their order among themselves only slide aside underneath, and
   * cards already in place don't move.
   */
  readonly reordering = signal<Set<number>>(new Set());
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
    if (!id || !this.showHovered() || this.reordering().size || !this.spreadInOrder()) return null;
    return this.placed().find(item => item.card.id === id && item.card.isFaceUp) ?? null;
  });
  private spreadInOrder = computed(() => !['pile', 'scatter', null, undefined].includes(this.layout()));

  /** A hand-like layout shows how many cards it holds (most useful for someone else's hand). */
  readonly showCount = computed(() => this.count() > 1 && !['pile', 'scatter', null, undefined].includes(this.layout()));

  constructor() {
    effect(() => {
      const order = (this.cards() ?? []).map(card => card.id ?? 0);
      const last = this.lastOrder;
      this.lastOrder = order;
      const known = order.filter(id => id);
      if (known.length < 2 || order.length !== last.length || !known.every(id => last.includes(id))) return;
      // A card that ends where it was never lifts, even when the cards around it jumped.
      const jumping = jumpers(known.map(id => last.indexOf(id)))
        .filter(i => order.indexOf(known[i]) !== last.indexOf(known[i]));
      if (!jumping.length) return;
      untracked(() => this.reordering.set(new Set(jumping.map(i => known[i]))));
      if (this.reorderTimer) clearTimeout(this.reorderTimer);
      this.reorderTimer = setTimeout(() => this.reordering.set(new Set()), REORDER_MS);
    });
  }

  ngOnInit(): void {
    const el = this.host.nativeElement as HTMLElement;
    const measure = () => this.size.set({width: el.clientWidth, height: el.clientHeight});
    measure();
    if (typeof ResizeObserver !== 'undefined') {
      this.observer = new ResizeObserver(measure);
      this.observer.observe(el);
    }
  }

  ngOnDestroy(): void {
    this.observer?.disconnect();
    if (this.reorderTimer) clearTimeout(this.reorderTimer);
  }

  isPickable(item: PlacedCard): boolean {
    return (!!item.card.id && !!this.pickable()?.has(item.card.id)) || !!this.glow()?.has(item.index);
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
   * The card's turn in the layout; a picked card is also raised a little towards the viewer, along its own turn
   * (so a tilted card in a fan rises out of the fan, not straight up the screen).
   */
  turn(item: PlacedCard): string {
    const rotate = `rotate(${item.place.rotate}deg)`;
    return this.chosenOrder(item) !== null ? `${rotate} translateY(-14%) scale(1.06)` : rotate;
  }

  /** The mouse is over a card (a finger isn't: a tap picks the card, there is nothing to point with). */
  onPoint(card: Card, event: PointerEvent) {
    if (event.pointerType === 'mouse' && card.id) this.pointedAt.set(card.id);
  }

  onPointAway(card: Card) {
    if (this.pointedAt() === card.id) this.pointedAt.set(null);
  }

  /** Every card reports its click, face-down ones too (by their place: they have no id). */
  onClick(item: PlacedCard, event: MouseEvent) {
    this.cardClick.emit({cardId: item.card.id ?? 0, index: item.index, event});
  }
}

/**
 * Which cards jump: given each card's old place, listed in the new order, the indexes outside the longest run
 * that kept its order (those only slide). One card moved across a sorted hand is one jumper.
 */
function jumpers(oldPlaces: number[]): number[] {
  const n = oldPlaces.length;
  const length = new Array<number>(n).fill(1);
  const previous = new Array<number>(n).fill(-1);
  let best = -1;
  for (let i = 0; i < n; i++) {
    for (let j = 0; j < i; j++) {
      if (oldPlaces[j] < oldPlaces[i] && length[j] + 1 > length[i]) {
        length[i] = length[j] + 1;
        previous[i] = j;
      }
    }
    if (best < 0 || length[i] > length[best]) best = i;
  }
  const staying = new Set<number>();
  for (let i = best; i >= 0; i = previous[i]) staying.add(i);
  return oldPlaces.map((_, i) => i).filter(i => !staying.has(i));
}

/** A card under a point of the table, and what a tap on it would do now: the action it starts (null: it goes to the picks under way). */
export interface PressedCard {
  cell: number;
  index: number;
  cardId: number;
  actionId: number | null;
}

/** When and where a tap was made. */
export interface TapSpot {
  down: number;
  up: number;
  x: number;
  y: number;
}

/** What the taps ask of the table (the play screen). */
export interface TapTable {
  /** The card there, if one tap on it does one thing for a player action; null: anything else. */
  pressed(at: Element | null): PressedCard | null;
  /** The number of the card there (null: none, or one this player doesn't see). */
  cardAt(at: Element | null): { cell: number, index: number, cardId: number | null } | null;
  /** A card is being dragged. */
  dragging(): boolean;
  tap(card: PressedCard, spot: TapSpot): void;
}

/** A pointer that moved less than this (px) stayed where it was. */
const STAYED = 14;
/** A finger that stays longer looks at the card (CardZoomService): no tap, neither on it nor on the square it has left. */
const HOLD_MS = 500;

/**
 * v0.61: a tap on a card that moves. For the browser it is only a click when the same thing lies under the pointer from the
 * press to the release, 0.1 s later; in a game that goes on by itself the card has often gone on by then. So when the table has
 * moved under the pointer (and not the pointer over the table), the tap counts for the card that was pressed. Whether it still
 * does something, the server says. A table that stands still never comes here: its clicks are the browser's, as ever.
 */
export class MovingTaps {
  private press: { id: number, touch: boolean, x: number, y: number, at: number, card: PressedCard } | null = null;
  /** The browser may still send a click for that press: it goes nowhere. */
  private noClick = false;
  private readonly stop = new AbortController();

  constructor(private table: TapTable, private under = (x: number, y: number) => document.elementFromPoint(x, y)) {
    const on = <K extends keyof DocumentEventMap>(type: K, act: (event: DocumentEventMap[K]) => void) =>
      document.addEventListener(type, act, {capture: true, signal: this.stop.signal});
    on('pointerdown', event => this.onDown(event));
    on('pointerup', event => this.onUp(event));
    on('pointercancel', () => this.press = null);
    on('click', event => {
      if (!this.noClick || event.detail === 0) return; // (0: a key pressed a button, that is no click of this tap)
      this.noClick = false;
      event.stopPropagation();
      event.preventDefault();
    });
  }

  destroy() {
    this.stop.abort();
  }

  private onDown(event: PointerEvent) {
    this.noClick = false;
    this.press = null;
    if (event.button !== 0 || !event.isPrimary) return;
    const card = this.table.pressed(event.target as Element | null);
    if (card) this.press = {id: event.pointerId, touch: event.pointerType !== 'mouse', x: event.clientX, y: event.clientY, at: event.timeStamp, card};
  }

  private onUp(event: PointerEvent) {
    const press = this.press;
    if (press?.id !== event.pointerId) return;
    this.press = null;
    if (this.table.dragging()) return;
    const {clientX: x, clientY: y} = event, there = this.table.cardAt(this.under(press.x, press.y));
    if (there?.cell === press.card.cell && there.index === press.card.index && there.cardId === press.card.cardId) return;
    // A mouse that goes along with the card has moved, but it is still on it; a finger that moved wipes
    if (Math.hypot(x - press.x, y - press.y) > STAYED && (press.touch || this.table.cardAt(this.under(x, y))?.cardId !== press.card.cardId)) return;
    this.noClick = true;
    if (!press.touch || event.timeStamp - press.at < HOLD_MS) this.table.tap(press.card, {down: press.at, up: event.timeStamp, x, y});
  }
}

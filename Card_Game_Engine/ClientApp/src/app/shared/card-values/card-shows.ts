import {signal} from "@angular/core";
import {CardShowView, ShownValue} from "./model";
import {CardValues} from "./card-values";
import {ReadyShow, readyShow} from "./settings";

/** The values on the cards of the game in the room: the server tells once how they look; each card brings its numbers. */
export const roomCardShows = signal<ReadyShow[]>([]);

export function receiveCardShows(views: CardShowView[] | null) {
  roomCardShows.set((views ?? []).map(readyShow));
}

/**
 * When the values on the table change. While a step's cards still move, every card keeps showing what it showed; once
 * they have landed, all of them change together. A card that moved is another element on the page by then, so what each
 * card showed is remembered by its id.
 */
class ValuesOnTable {
  private before: Map<number, ShownValue[]> | null = null;
  private waiting = new Map<CardValues, { shows: ReadyShow[], values: ShownValue[] }>();

  /** From here on cards keep showing these values. */
  hold(cards: Map<number, ShownValue[]>) {
    this.before = cards;
  }

  /** What this card keeps showing for now (undefined: nothing is held, or it was not seen before). */
  heldFor(card: number | undefined): ShownValue[] | undefined {
    return card ? this.before?.get(card) : undefined;
  }

  wait(drawing: CardValues, shows: ReadyShow[], values: ShownValue[]) {
    this.waiting.set(drawing, {shows, values});
  }

  forget(drawing: CardValues) {
    this.waiting.delete(drawing);
  }

  /** The cards have landed: every value that changed is seen changing (or, landed at once, simply is there). Says whether one is another one now. */
  release(slower: number, atOnce = false): boolean {
    let changes = false;
    const waiting = [...this.waiting];
    this.before = null;
    this.waiting.clear();
    for (const [drawing, {shows, values}] of waiting) {
      if (atOnce) drawing.set(shows, values); else if (drawing.play(shows, values, slower)) changes = true;
    }
    return changes;
  }
}

export const valuesOnTable = new ValuesOnTable();

/** The same numbers and words on a card. */
export function sameValues(a: ShownValue[], b: ShownValue[]): boolean {
  return a.length === b.length && a.every((v, i) => v.id === b[i].id && v.number === b[i].number && v.text === b[i].text &&
    v.normal === b[i].normal && v.full === b[i].full && v.empty === b[i].empty);
}

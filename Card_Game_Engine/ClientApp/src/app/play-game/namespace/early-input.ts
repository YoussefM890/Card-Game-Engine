// What a player does while cards are still moving (v0.61: taps; v0.62: keys too): it counts as soon as they lie, in the order it was done.

/** What came longer before the cards lay is over: nobody waits for it any more. */
const COUNTS_FOR_MS = 800;

export type EarlyThing<Tap> = { at: number, tap: Tap } | { at: number, key: string };

export class EarlyInput<Tap> {
  private things: EarlyThing<Tap>[] = [];

  get hasTap(): boolean {
    return this.things.some(thing => 'tap' in thing);
  }

  add(thing: EarlyThing<Tap>) {
    this.things.push(thing);
  }

  /** What still counts now, the first one first. Nothing waits afterwards. */
  take(now: number): EarlyThing<Tap>[] {
    const counts = this.things.filter(thing => now - thing.at <= COUNTS_FOR_MS).sort((a, b) => a.at - b.at);
    this.things = [];
    return counts;
  }
}

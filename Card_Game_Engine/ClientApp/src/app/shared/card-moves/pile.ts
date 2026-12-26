/** How far a pile's edge shows under its top card, in percent of the card's height (one card: nothing). */
export const pileEdge = (count: number): number => count < 2 ? 0 : Math.min(4.5, .7 + count * .085);

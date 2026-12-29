/**
 * The cards that jump over others when the same cards lie in a new order (Sort Cards, a shuffled hand), by id. Cards without one
 * (0), and v0.61 the unseen ones, count for nothing: nobody sees them jump, or another card jump over them.
 */
export function jumpingCards(last: number[], order: number[], unseen: ReadonlySet<string | number> = new Set()): number[] {
  const known = order.filter(id => id);
  if (known.length < 2 || order.length !== last.length || !known.every(id => last.includes(id))) return [];
  const watched = known.filter(id => !unseen.has(id));
  // A card that ends where it was never lifts, even when the cards around it jumped.
  return jumpers(watched.map(id => last.indexOf(id))).map(i => watched[i]).filter(id => order.indexOf(id) !== last.indexOf(id));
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

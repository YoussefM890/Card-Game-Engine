/** v0.63: where on the table something can lie without covering a cell, a button or something else (all in px). */
export interface Box {
  left: number;
  top: number;
  right: number;
  bottom: number;
}

/** So far (px) it keeps from the edge of the table (its rim is 16 wide), and from whatever lies there; how close it looks. */
const EDGE = 24, APART = 12, STEP = 6;

/**
 * The free spot nearest to where it would like to lie (`wish`: its left and top), or null when there is none. `table`: how big it is,
 * and how round its corners are.
 */
export function freeSpot(table: { w: number, h: number, round: number }, size: { w: number, h: number }, wish: { left: number, top: number }, taken: readonly Box[]): { left: number, top: number } | null {
  const round = Math.max(0, table.round - EDGE);
  /** This corner of it lies on the table, not over the round of its edge. */
  const inside = (x: number, y: number) => {
    const over = [Math.max(EDGE + round - x, x - (table.w - EDGE - round)), Math.max(EDGE + round - y, y - (table.h - EDGE - round))];
    return over.some(it => it <= 0) || Math.hypot(...over) <= round;
  };
  let best: { left: number, top: number } | null = null, nearest = Infinity;
  for (let top = EDGE; top + size.h <= table.h - EDGE; top += STEP) for (let left = EDGE; left + size.w <= table.w - EDGE; left += STEP) {
    const far = Math.hypot(left - wish.left, top - wish.top), [right, bottom] = [left + size.w, top + size.h];
    if (far >= nearest || !inside(left, top) || !inside(right, top) || !inside(left, bottom) || !inside(right, bottom)) continue;
    if (taken.some(it => left < it.right + APART && right > it.left - APART && top < it.bottom + APART && bottom > it.top - APART)) continue;
    [best, nearest] = [{left, top}, far];
  }
  return best;
}

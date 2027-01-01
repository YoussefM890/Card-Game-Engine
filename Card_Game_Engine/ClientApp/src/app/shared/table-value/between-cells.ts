/** What it grows by on each side while it pulses (a part of its size; clock-face.component.scss). */
const GROWS = 0.07;

/**
 * v0.63: where something in the middle of the board stands (its middle, from above). Two rows are seldom as high as each other, so
 * it moves up or down as far as it must to cover no card, if it fits between them at all. `boxes`: the cells above and below it; on
 * one of them it stays.
 */
export function betweenCells(middle: number, size: number, boxes: readonly { top: number, bottom: number }[]): number {
  const over = Math.max(-Infinity, ...boxes.filter(box => box.top < middle).map(box => box.bottom)), under = Math.min(Infinity, ...boxes.filter(box => box.top >= middle).map(box => box.top));
  const space = Math.min(size * GROWS, (under - over - size) / 2);
  return over > middle || space < 0 ? middle : Math.min(Math.max(middle, over + space + size / 2), under - space - size / 2);
}

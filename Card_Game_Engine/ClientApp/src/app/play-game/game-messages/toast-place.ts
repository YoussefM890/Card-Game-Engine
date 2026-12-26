/** A rectangle on the table, in px from the table's top-left corner. */
export interface Box { left: number, top: number, right: number, bottom: number }

/**
 * Where small messages may stand: with the turn bar ("Your move"), where no card lies (v0.54, PO: they lay over the
 * first row of cards, and showing the cards on top would hide the words).
 * - beside: a computer, the room at the bar's left;
 * - above: a phone upright, the corner row over the bar (one message at a time);
 * - under: a phone on its side, the column the bar stands in;
 * - free: no bar (the game ended, or the player moved it): the top of the table, as wide as it is; while the player has the
 *   bar elsewhere, on a phone upright under the corner buttons, which reach its middle.
 */
export interface ToastLane { spot: 'beside' | 'above' | 'under' | 'free', box: Box }

/** Between a message and what it stands beside. */
const GAP = 8;
/** The table's rim: a message keeps off it. */
const RIM = 16;
/** Less room than this beside the bar gives a tower of short lines: the message takes the bar's place instead. */
const NARROWEST = 130;

/**
 * @param table The table's size.
 * @param bar The turn bar.
 * @param taken What a message must not cover: cards, cells, names and plates.
 * @param corner The buttons in the table's top right corner.
 * @param moved The player has the bar elsewhere on the table.
 */
export function toastLane(table: { width: number, height: number }, bar: Box | null, taken: Box[], corner: Box | null, moved = false): ToastLane {
  const upright = table.width < 600 && table.height > table.width;
  if (!bar) return {spot: 'free', box: {left: RIM, top: moved && upright && corner ? corner.bottom + GAP : 30, right: table.width - RIM, bottom: table.height - RIM}};

  // A phone on its side: the bar is a small column at the left
  if (bar.right < table.width * 0.3 && bar.left < 30) {
    return {spot: 'under', box: {left: bar.left - 2, top: bar.bottom + GAP, right: Math.max(bar.right, bar.left + 86), bottom: table.height - RIM}};
  }
  // A phone upright: the bar stands under the row of corner buttons
  if (bar.top >= 40) {
    return {spot: 'above', box: {left: 12, top: 5, right: Math.min(corner?.left ?? Infinity, table.width - 12) - GAP, bottom: bar.top - 4}};
  }
  const left = RIM + 20, right = bar.left - GAP - 2;
  const floor = Math.min(...taken.filter(t => t.left < right && t.right > left && t.top > bar.top).map(t => t.top), table.height / 2);
  return {spot: 'beside', box: {left, top: RIM + 2, right, bottom: Math.max(floor - 6, bar.bottom)}};
}

/** Whether what is in the lane fits it: `height` is what the messages take there, `count` how many they are. */
export function fitsLane(lane: ToastLane, height: number, count: number): boolean {
  if (lane.spot === 'free') return true;
  if (lane.spot === 'above' && count > 1) return false;
  if (lane.spot === 'beside' && lane.box.right - lane.box.left < NARROWEST) return false;
  return height <= lane.box.bottom - lane.box.top;
}

/** The top edge of messages that fit their lane: level with the bar beside it, in the middle of the row above it. */
export function topInLane(lane: ToastLane, bar: Box | null, height: number, firstRow: number): number {
  const {top, bottom} = lane.box;
  if (!bar || lane.spot === 'free' || lane.spot === 'under') return top;
  if (lane.spot === 'above') return top + (bottom - top - height) / 2;
  const level = (bar.top + bar.bottom - firstRow) / 2;
  return Math.max(top, Math.min(level, bottom - height));
}

/** A message too long for its lane takes the bar's place (the bar comes back after it): its left, right and widest. */
export function overBar(lane: ToastLane, table: { width: number }, corner: Box | null = null): { left: number, right: number } {
  if (lane.spot === 'under') return {left: lane.box.left, right: table.width - lane.box.right};
  // On a computer it stays between the corner buttons and as far from the other side, so its middle is the table's
  const side = lane.spot === 'above' ? 10 : Math.max(70, corner ? table.width - corner.left + GAP : 0);
  return {left: side, right: side};
}

/**
 * The top edge of a message in the bar's place: over its middle, never down into the cards while there is room above,
 * and under the corner buttons where it fits there.
 */
export function topOverBar(bar: Box, taken: Box[], height: number, lane: ToastLane, corner: Box | null = null): number {
  if (lane.spot === 'under') return bar.top;
  const floor = Math.min(...taken.filter(t => t.top > bar.top).map(t => t.top - 4), Infinity);
  const top = Math.max(4, Math.min((bar.top + bar.bottom - height) / 2, floor - height));
  const under = lane.spot === 'above' && corner ? corner.bottom + 3 : top;
  return under > top && under + height <= floor ? under : top;
}

/** Whether something may stand there that has no right to cover anything: no card, cell, plate, bar or button. */
export function hidesNothing(box: Box, others: (Box | null)[]): boolean {
  return others.every(other => !other || !cross(box, other));
}

/** Whether two boxes share any room. */
export function cross(a: Box, b: Box): boolean {
  return a.left < b.right && a.right > b.left && a.top < b.bottom && a.bottom > b.top;
}

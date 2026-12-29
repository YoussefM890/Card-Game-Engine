/*
 * v0.56: how long every move takes, in milliseconds at normal speed. The server knows the same numbers
 * (Models/Global/Classes/MotionTiming.cs), so bots and the next update wait until people have seen a move: the test
 * MotionTimingTests reads this file and compares.
 */
export const MOVE_MS = {
  /** One card's flight from one place to another. */
  slide: 380,
  /** Before it flies, the top card of a pile slides off the one under it. */
  slideOff: 150,
  /** Between two moves of one step, and the longest all of them take to set off (a 36-card deal). */
  stagger: 70,
  staggerBudget: 1500,
  /** Between two cards of one move, and the longest all of them take to set off (a whole hand still lands quickly). */
  cardGap: 40,
  cardBudget: 400,
  /** A pile: it splits in two, then its cards weave back one by one. A spread-out cell closes and opens in the same time. */
  split: 240,
  weave: 620,
  /** A card turning over where it lies, and cards changing places in a cell (Sort Cards). */
  flip: 420,
  sort: 420,
  /** Cards from several places: they meet, wait a moment, then leave as one stack (slide). */
  gather: 260,
  gathered: 110,
  /**
   * Dealing: cards for hands that were empty set off one after the other, round the table (so much a card, the longest all
   * of them take). Those that lie in a hand make room, so long before the next one lands.
   */
  dealGap: 130,
  dealBudget: 1740,
  dealRoom: 240,
  /** One card picks up the others: it lifts, goes round (so much a card, never longer than the budget), then flies on (slide). */
  pickLift: 110,
  pickEach: 260,
  pickBudget: 980,
  /**
   * Shown big: each card comes up before the eyes, one a little after the other (so much a card, never longer than the
   * budget), they stay (shorter when they burn there: that can still be read), then they go on the same way.
   */
  bigIn: 680,
  bigGap: 70,
  bigGapBudget: 420,
  bigStay: 950,
  bigStayBurns: 520,
  bigOut: 470,
  bigOutGap: 45,
  bigOutBudget: 260,
  /** Cards that burn up there catch fire one here, one there. */
  catchGap: 90,
  catchBudget: 420,
  /** Two cards passing each other. */
  swap: 560,
  /** How a card goes where it doesn't slide off, and how it comes in where it doesn't slide in. */
  fade: 340,
  burn: 1350,
  shatter: 620,
  slam: 260,
  appear: 260,
  /** A player looked at a card: the others see it lift, wait and lie down again. */
  peek: 1100,
} as const;

/** v0.61: so long a card glides that no timer made move, in ms at normal speed (MoveTiming.GlideMs). Nothing waits for it. */
export const GLIDE_MS = 300;

/** "slow" / "normal" / "fast" as a time multiplier (same as the server). */
export function speedFactor(speed: string | null | undefined): number {
  return speed === 'slow' ? 1.6 : speed === 'fast' ? 0.55 : 1;
}

/** A card that shatters trembles for this share of its time, then it breaks. */
export const BREAKS_AT = .2;
/** Nothing is left of a burning card after this share of its time. Then the light goes out and the last sparks fly. */
export const BURNT_AT = .84;

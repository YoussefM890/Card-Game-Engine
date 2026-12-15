/** When a test's formula is checked during Simulate (same numbers as the server's GameTestKindEnum). */
export enum GameTestKindEnum {
  /** True after every move in every game. */
  Always = 0,
  /** Never true after any move. */
  Never = 1,
  /** True at least once in some game (shows a situation can happen). */
  Sometimes = 2,
  /** True when each game ends. */
  AtEnd = 3,
  /** Not pass/fail: a number or text worked out when each game ends, counted across games (e.g. who won). */
  Measure = 4,
}

/** A creator's check on the game, run by Simulate. Formulas use the same language as rules. */
export interface GameTest {
  name: string;
  kind: GameTestKindEnum;
  formula: string;
  /** A table's name: the test runs once for each of its rows (kept as written, no editor yet). */
  each?: string;
}

export enum TriggerEnum {
  GameStart = 0,
  CardMoved = 1,
  DeckCardCount = 2,
  // 3, 5 and 6 (score triggers) and 4 (Formula) are retired: use the Variable or the Condition trigger. Do not reuse.
  Variable = 7,
  /** v0.58: a player left during the game, came back, or a bot plays on. */
  SeatChanges = 9,
  /** v0.60: a timer's time is over. */
  TimerEnds = 12,
  /** v0.60: a timer has so much time left. */
  TimeLeft = 13,
}

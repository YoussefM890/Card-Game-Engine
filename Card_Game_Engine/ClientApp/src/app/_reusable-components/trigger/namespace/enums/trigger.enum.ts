export enum TriggerEnum {
  GameStart = 0,
  CardMoved = 1,
  DeckCardCount = 2,
  // 3, 5 and 6 (score triggers) are retired: use the Variable trigger.
  Formula = 4,
  Variable = 7,
  /** v0.58: a player left during the game, came back, or a bot plays on. */
  SeatChanges = 9,
}

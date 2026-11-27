export enum TriggerEnum {
  GameStart = 0,
  CardMoved = 1,
  DeckCardCount = 2,
  // 3, 5 and 6 (score triggers) are retired: use the Variable trigger.
  Formula = 4,
  Variable = 7,
}

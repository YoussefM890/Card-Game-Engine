export enum ActionEnum {
  MoveCard = 2,
  ShuffleDeck = 3,
  // 4 and 5 (AddScore, SetScore) are retired: scores are variables now.
  SetVariable = 6,
  ChangeVariable = 7,
  SortCards = 13,
  ChangeVisibility = 14,
  SwapCards = 17,
  /** v0.60 */
  StartTimer = 30,
  ChangeTimer = 31,
}

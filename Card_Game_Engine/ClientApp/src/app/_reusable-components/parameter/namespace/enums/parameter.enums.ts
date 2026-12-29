export enum TriggerParameterEnum {
  CardCount = 0,
  FromPosition = 1,
  ToPosition = 2,
  Positions = 3,
  By = 4,
  LessThan = 5,
  GreaterThan = 6,
  EqualTo = 7,
  NotEqualTo = 8,
  PositionsRelation = 9,
  ScoreMode = 10,
  TriggerBehavior = 11,
  Filter = 12,
  Condition = 13,
  PlayerA = 14,
  PlayerB = 15,
  Aggregate = 16,
  Player = 17,
  Players = 18,
  Variable = 19,
  Team = 20,
  /** v0.60: which timer's end. */
  Timer = 70,
  /** v0.60: how much time it has left, in seconds or percent. */
  TimeLeft = 87,
  TimeUnit = 88,
}

export enum ActionParameterEnum {
  CardCount = 0,
  FromPosition = 1,
  ToPosition = 2,
  ShuffleCount = 3,
  Visibility = 4,
  AtPositions = 5,
  AllCards = 6,
  FromPositions = 7,
  ToPositions = 8,
  Value = 9,
  Players = 10,
  VisibleTo = 11,
  /** The card a hand move takes, by id (cells where any card may be taken). */
  Card = 21,
  Leave = 22,
  Which = 23,
  By = 24,
  ThenBy = 25,
  Direction = 26,
  /** v0.60: Start Timer's other time, Change Timer's time to add. */
  Seconds = 20,
  Timer = 70,
  TimerChange = 71,
  TimeLimit = 72,
  /** v0.56: the place in the other cell a card dragged there was dropped at. */
  Place = 37,
  /** v0.58: who won, on End Game (only one of the three). */
  Winners = 45,
  WinningTeams = 46,
  NoWinner = 47,
  /** The variable a step changes (Set Variable, Add To Variable). */
  Variable = 12,
  /** v0.56: how the cards of a step leave, travel and land. v0.57: the sound it names. */
  Leaves = 31,
  Travels = 32,
  Lands = 33,
  Sound = 42,
  /** v0.61: how a step shows what it does: as the game, normal, fast, glow, none. */
  CardAnimation = 90,
  /** v0.59: a step's effect, and the animation of Show Animation. */
  Effect = 50,
  Animation = 55,
  /** v0.59: a question's Back button. */
  Back = 60,
  /** v0.60: how a vote is counted, and who sees the votes. */
  Passes = 73,
  CallerSaysYes = 74,
  NoAnswer = 75,
  ShowVotes = 77,
  Tie = 78,
  VoteOn = 79,
  LeaveOut = 80,
}


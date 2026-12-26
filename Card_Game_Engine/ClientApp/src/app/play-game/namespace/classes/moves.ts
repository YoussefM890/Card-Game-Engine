/** A cell a card may be put on, and the visibility choices there (null = any). */
export interface MoveTarget {
  to: number;
  visibilities: number[] | null;
}

/** A cell the player may take a card from, and where it may go. */
export interface MoveSource {
  from: number;
  targets: MoveTarget[];
  /** A cell where any card may be taken: the cards (ids) the player may pick; null = the top card. */
  cardIds?: number[] | null;
  /**
   * The takeable cards of that cell the player can't see (another player's fanned hand), by their place in the
   * cell, 0 being the top card: a card they can't see comes without an id.
   */
  positions?: number[] | null;
}

/** What a bot would do next (the backend's BotIntention). kind: 0 move, 1 button. */
export interface BotIntention {
  kind: number;
  text: string;
  from: number;
  to: number;
  visibility: number;
  buttonId: number;
  /** The card a move takes from a cell where any card may be taken. */
  cardId?: number | null;
}

export enum BotModeEnum {
  Manual = 0,
  Auto = 1,
  Paused = 2,
}

export interface BotState {
  playerId: number;
  playerName: string;
  mode: BotModeEnum;
  delaySeconds: number;
  /** What it will do next, or null when it has nothing to do, is still thinking, or a host who plays too may not know. */
  intention: string | null;
  /** It has chosen what to do next. */
  ready: boolean;
  /** v0.58: how well it plays (a BotLevel's key). */
  level: string;
  thinking: boolean;
}

/** v0.58: a level bots can have, as the server offers them (from the weakest to the strongest). */
export interface BotLevel {
  key: string;
  name: string;
  about: string;
}

export interface BotPanel {
  bots: BotState[];
  autoMovesInARow: number;
  /** Moves bots make in a row before they wait for the host (null: they never stop), and whether they do now. */
  autoMoveCap: number | null;
  stopped: boolean;
  levels: BotLevel[];
  /** The level a new bot gets. */
  newLevel: string;
  /** Several players act at once in this game: bots play at random whatever their level. */
  noTurns: boolean;
  /** ... and the game says what counts: they do what stands best right after it (else they play at random). */
  byWhatCounts: boolean;
  /** The host plays too: the panel doesn't tell what the bots will do next. */
  nextHidden: boolean;
}

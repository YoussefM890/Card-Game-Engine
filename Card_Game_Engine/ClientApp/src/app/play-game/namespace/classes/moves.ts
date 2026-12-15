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
  /** What it will do next, or null when it has nothing to do. */
  intention: string | null;
}

export interface BotPanel {
  bots: BotState[];
  autoMovesInARow: number;
  autoMoveCap: number;
}

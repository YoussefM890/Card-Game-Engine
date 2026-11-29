/** A cell a card may be put on, and the visibility choices there (null = any). */
export interface MoveTarget {
  to: number;
  visibilities: number[] | null;
}

/** A cell the player may take the top card from, and where it may go. */
export interface MoveSource {
  from: number;
  targets: MoveTarget[];
}

/** What a bot would do next (the backend's BotIntention). kind: 0 move, 1 button. */
export interface BotIntention {
  kind: number;
  text: string;
  from: number;
  to: number;
  visibility: number;
  buttonId: number;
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

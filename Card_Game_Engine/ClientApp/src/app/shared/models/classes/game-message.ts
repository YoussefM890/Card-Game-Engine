/** Mirrors the backend MessageStyleEnum. */
export enum MessageStyleEnum {
  /** Small, fades away by itself. */
  Toast = 0,
  /** Stays at the top of the board until the next banner or until closed; an empty banner clears it. */
  Banner = 1,
  /** Big and centred, stays until closed (game over, you won). */
  Title = 2,
  /** Very big text in the middle of the table for a moment, then it goes away (new round, level reached). */
  Splash = 3,
  /** A speech bubble at a player's seat for a moment, as if that player said it (the message's speakerId). */
  Bubble = 4,
  /** v0.60: one line right across the table for a moment, in its own color. */
  Strip = 5,
}

/** A message a rule sent to this player (Show Message action, SignalR "ReceiveGameMessage"). */
export interface GameMessage {
  /** v0.61: which message of the room it is; one number is one message for good. */
  number?: number;
  /** The engine step that sent it: shown once the board's animation reaches that step. */
  step?: number;
  title?: string | null;
  text: string;
  style: MessageStyleEnum;
  /** Speech bubble only: the player who says it. */
  speakerId?: number | null;
  /** v0.57: its own color (#rrggbb), drawing (shared/card-values/figures.ts) and sound (a name, or "none"). */
  color?: string | null;
  icon?: string | null;
  sound?: string | null;
  /** v0.60: a vote that is over, where players may read who voted what. */
  vote?: VoteShown | null;
}

/** v0.60: what a player voted: yes or no, or the choice they took (nothing: no vote, or not yet). */
export interface VoteGiven {
  player: number;
  yes: boolean | null;
  choice?: string | null;
  /** The choice is this player. */
  chosen?: number | null;
  /** Their choice won. */
  won?: boolean;
}

/** v0.60: a vote that is over (result null: the game's own rules say it). */
export interface VoteShown {
  question: string;
  result: 'passed' | 'declined' | 'tie' | null;
  yes: number;
  no: number;
  votes: VoteGiven[];
  /** A vote on own choices or players: what came out ("Hide", "A tie"). */
  outcome?: string | null;
}

/** v0.57: a sound a rule plays, by its name (a file of the game's or one of the app's). */
export interface GameSound {
  sound: string;
  step?: number;
}

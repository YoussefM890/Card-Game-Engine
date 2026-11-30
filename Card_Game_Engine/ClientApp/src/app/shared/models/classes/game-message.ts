/** Mirrors the backend MessageStyleEnum. */
export enum MessageStyleEnum {
  /** Small, fades away by itself. */
  Toast = 0,
  /** Stays at the top of the board until the next banner or until closed. */
  Banner = 1,
  /** Big and centred, stays until closed (game over, you won). */
  Title = 2,
}

/** A message a rule sent to this player (Show Message action, SignalR "ReceiveGameMessage"). */
export interface GameMessage {
  title?: string | null;
  text: string;
  style: MessageStyleEnum;
}

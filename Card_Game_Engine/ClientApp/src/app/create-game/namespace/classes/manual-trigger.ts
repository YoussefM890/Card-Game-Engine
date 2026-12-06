/** Mirrors the backend ButtonWhenUnavailableEnum. */
export enum ButtonWhenUnavailableEnum {
  GreyOut = 0,
  Hide = 1,
}

/** Mirrors the backend ButtonBotsPressEnum: when a bot presses a button it could press. */
export enum ButtonBotsPressEnum {
  AnyTime = 0,
  LastResort = 1,
}

/** Most buttons a game can have (the checker and the AI use the same limit). */
export const MAX_MANUAL_TRIGGERS = 20;

export class ManualTrigger {
  id: number;
  name: string;
  description: string;
  visibleTo: number[];
  /** Formula that must hold for the button to work, e.g. "[Current] = me". Empty = always. */
  availableWhen?: string | null;
  /** Optional: the button is only shown while this formula is true (e.g. [Phase] = Bidding). */
  shownWhen?: string | null;
  /** While availableWhen is false: grey the button out, or hide it. */
  whenUnavailable?: ButtonWhenUnavailableEnum;
  /** Bots (test seats and Simulate): press it like anything else, or only when there's nothing else to do. */
  botsPress?: ButtonBotsPressEnum;
  /** From the server during play: whether the button works for this player right now. */
  available?: boolean | null;
}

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

/** Mirrors the backend ActionStartEnum (v0.38): what starts a player action. */
export enum ActionStartEnum {
  /** A button in the dock (every button before v0.38). */
  Button = 0,
  /** A click on a card its first pick accepts. */
  Click = 1,
  /** A double click on a card its first pick accepts. */
  DoubleClick = 2,
}

/**
 * One thing a player action asks for before its rules run (the backend CardPick): cards or one cell, as its
 * variable's type says. The rules read the pick by that variable's name, e.g. game.Played.
 */
export class CardPick {
  /** The id of the Cards variable (the player picks cards) or Cell variable (the player picks a cell) it fills. */
  variable?: number | null;
  /** The cells to pick from; empty = any cell. */
  from?: (number | string)[];
  /** A condition per card (or cell): `here` is the one being clicked. Empty = any. */
  which?: string | null;
  /** Cards only: at least this many (default 1). */
  min?: number;
  /** Cards only: at most this many (default 1); 0 = no limit. */
  max?: number;
  /** What the player reads while this pick is open; {formulas} are filled in. */
  prompt?: string | null;
  /** v0.56: what the player reads who taps a card this pick doesn't take; {formulas} are filled in. */
  reason?: string | null;
  /** Show the player which cards (or cells) can be picked (default true). */
  glow?: boolean;
}

/** v0.62 (the backend ActionKey): a key that does the action on a computer; `taps`: the cells it taps (none: wherever the pick is from). */
export interface ActionKey {
  key: string;
  taps?: (number | string)[];
}

export class ManualTrigger {
  id: number;
  name: string;
  description: string;
  /** v0.49: made at once for a missing name, until someone approves it (absent = as before). */
  madeForYou?: boolean;
  /** Player ids; text such as "me.Hand" is kept as written. */
  visibleTo: (number | string)[];
  /** A table's name: the button is made once for each of its rows (kept as written, no editor yet). */
  each?: string;
  /** Formula that must hold for the button to work, e.g. "game.Current = me". Empty = always. */
  availableWhen?: string | null;
  /** Optional: the button is only shown while this formula is true (e.g. game.Phase = Bidding). */
  shownWhen?: string | null;
  /** While availableWhen is false: grey the button out, or hide it. */
  whenUnavailable?: ButtonWhenUnavailableEnum;
  /** Bots (test seats and Simulate): press it like anything else, or only when there's nothing else to do. */
  botsPress?: ButtonBotsPressEnum;
  /** From the server during play: whether the button works for this player right now. */
  available?: boolean | null;
  /** v0.38: a button (default), or an action started by clicking / double clicking a card. */
  startsWith?: ActionStartEnum;
  /** v0.62: the keys that do it on a computer. */
  keys?: ActionKey[];
  /** v0.62: the keys don't stand on the table (a button always shows its key). */
  hideKeys?: boolean;
  /** v0.38: what the action asks for before its rules run. Empty = a plain button. */
  picks?: CardPick[];
  /** v0.38: a formula over the picks; empty = every pick has its minimum. */
  readyWhen?: string | null;
  /** v0.38: never finish by itself; the player confirms with a button. */
  alwaysConfirm?: boolean;
}

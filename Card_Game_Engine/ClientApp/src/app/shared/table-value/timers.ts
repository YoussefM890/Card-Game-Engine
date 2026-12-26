/** v0.60: a timer of a game, as its file has it (Engine/Timers/TimerDefinition.cs). */
export interface TimerDefinition {
  id: number;
  name: string;
  shownAs?: string | null;
  /** Seconds: a number or a formula. */
  time?: string | null;
  /** One for each player. */
  each?: boolean;
  hostSets?: boolean | null;
  place?: string | null;
  cell?: number | null;
  look?: string | null;
  size?: number | null;
  colors?: string[] | null;
  shape?: string | null;
  icon?: string | null;
  last?: number | null;
  lastColor?: string | null;
  lastPulse?: boolean | null;
  lastSound?: string | null;
}

/** A timer as the room shows it: seconds is how long it runs here (null: a formula says it; 0: no limit). */
export interface TimerView {
  timer: TimerDefinition;
  name: string;
  place: TimerPlace;
  seconds: number | null;
  gameSeconds: number | null;
  hostSets: boolean;
  /** The steps that start it say how long it runs: the host can only choose no limit. */
  onlyOff?: boolean;
}

/** A started timer at the moment the server sent it (ms); startsIn: until its time passes, null: it stands still. */
export interface ClockView {
  id: number;
  player: number | null;
  left: number;
  length: number;
  runs: boolean;
  startsIn: number | null;
  forMe: boolean;
}

/** Where a timer is shown (the engine has the same words: TimerPlaces). */
export const TIMER_PLACES = ['turn bar', 'middle', 'cell', 'player', 'hidden'] as const;
export type TimerPlace = typeof TIMER_PLACES[number];

export const USUAL_LOOK = 'ring';
export const USUAL_LAST = 5;
export const LAST_COLOR = '#e23b4e';
export const LAST_SOUND = 'tick';

/** Where it is when the game doesn't say: one for each player at its player, else in the turn bar. */
export const placeOf = (timer: TimerDefinition): TimerPlace =>
  TIMER_PLACES.find(p => p === timer.place?.trim().toLowerCase()) ?? (timer.each ? 'player' : 'turn bar');

/** "42" under a minute, else "1:05", "1:02:05". */
export function clockText(seconds: number): string {
  const s = Math.max(0, Math.ceil(seconds - 0.001));
  if (s < 60) return String(s);
  const two = (n: number) => String(n).padStart(2, '0');
  const h = Math.floor(s / 3600), m = Math.floor(s / 60) % 60;
  return h ? `${h}:${two(m)}:${two(s % 60)}` : `${m}:${two(s % 60)}`;
}

/** What is left of a clock (ms) at `now`, received at `since` (both by this device's own clock). */
export const leftOf = (clock: ClockView, since: number, now: number): number =>
  !clock.runs || clock.startsIn === null ? clock.left : Math.max(0, clock.left - Math.max(0, now - since - clock.startsIn));

/** The clock as it is at `now`, and standing there until the server tells it anew (not pale: the time stands only while something plays). */
export const heldAt = (clock: ClockView, since: number, now: number): ClockView =>
  ({...clock, left: leftOf(clock, since, now), startsIn: clock.startsIn === null ? null : Infinity});

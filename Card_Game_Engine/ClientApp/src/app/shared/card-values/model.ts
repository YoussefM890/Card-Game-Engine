/** How a value of the cards is shown (cardShows in the game file): what is left out is what its look comes with. */
export interface CardShow {
  id: number;
  /** A formula about the card: this.Health. */
  value: string;
  name?: string | null;
  /** What it normally is (empty: what the card started with), and what a full bar stands for (empty: the variable's Max, else Normal). */
  normal?: string | null;
  full?: string | null;
  /** What an empty bar stands for (empty: the variable's Min, else 0). */
  empty?: string | null;
  /** Empty: always; "not normal"; or a condition about the card. */
  when?: string | null;
  /** v0.61: the names of the cards it is drawn on (left out: every card). */
  cards?: string[] | null;
  look?: string | null;
  at?: string | null;
  /** Away from its place, in hundredths of the card's width and height. */
  x?: number | null;
  y?: number | null;
  size?: number | null;
  /** The number's own size (left out: as big as the rest), and where it sits. */
  numberSize?: number | null;
  numberAt?: string | null;
  strength?: number | null;
  /** From full to empty. */
  colors?: string[] | null;
  colorMode?: string | null;
  shape?: string | null;
  icon?: string | null;
  /** What a word look says: above full, full, half, low and empty. */
  words?: string[] | null;
  number?: boolean | null;
  mark?: boolean | null;
  blink?: boolean | null;
  higher?: string | null;
  travel?: string | null;
  down?: string[] | null;
  up?: string[] | null;
  duration?: number | null;
  force?: number | null;
}

/** One value on one card right now, as the server worked it out. */
export interface ShownValue {
  id: number;
  number: number | null;
  /** A choice's name, or Yes / No. */
  text: string | null;
  normal: number | null;
  full: number | null;
  /** What empty stands for (missing: 0). */
  empty?: number | null;
}

/** What the server tells once about each value: the setting, and the name players read. */
export interface CardShowView {
  show: CardShow;
  name: string;
  /** v0.61: how the game shows a change of it (card-moves/animations.ts, card.value); left out: as the value itself says. */
  animation?: string | null;
}

export const WHEN_NOT_NORMAL = 'not normal';
/** The same as the server (CardShow.Most): more can't be read on a phone. */
export const MOST_VALUES = 4;
/** v0.59: and this many states (frozen, asleep), as the server (CardShow.MostStates). */
export const MOST_STATES = 6;
export const MOST_EFFECTS = 3;

export const PLACES = ['top left', 'top', 'top right', 'left', 'center', 'right', 'bottom left', 'bottom', 'bottom right'] as const;
export type Place = typeof PLACES[number];
export type ColorMode = 'blend' | 'steps' | 'one';
export type Higher = 'good' | 'bad' | 'neither';
/** Where the number sits: on the shape, in its corner, or beside it. */
export const SEATS = ['on', 'corner', 'beside'] as const;
export type Seat = typeof SEATS[number];

/** A value's settings with nothing left out. */
export interface ShowSettings {
  look: string;
  at: Place;
  x: number;
  y: number;
  size: number;
  numberSize: number;
  numberAt: Seat;
  strength: number;
  colors: [string, string, string];
  colorMode: ColorMode;
  shape: string;
  icon: string;
  words: string[];
  number: boolean;
  mark: boolean;
  blink: boolean;
  higher: Higher;
  travel: string;
  down: string[];
  up: string[];
  duration: number;
  force: number;
}

/** What a card says of itself, from above full to empty, and how long such a word may be. */
export const LEVEL_WORDS = ['Mighty', 'Strong', 'Hurt', 'Critical', 'Gone'];
export const LONGEST_WORD = 14;

export type Palette = [string, string, string];
export const PALETTES: Record<string, Palette> = {
  Health: ['#2fae62', '#f2b01e', '#e5344b'], Fire: ['#ffcf3f', '#ff8a2b', '#d92b1c'], Ice: ['#bfeaff', '#5fbdf0', '#2457a8'],
  Blood: ['#e5344b', '#b3162f', '#6b0d1d'], Royal: ['#f3c94b', '#b07de0', '#5b2a86'], Sea: ['#35c9b5', '#1b8fb0', '#1c4f86'],
  'Color-safe': ['#2f7de0', '#f0b429', '#d9480f'], Mono: ['#ffffff', '#b9b1b5', '#6a5f66'],
};

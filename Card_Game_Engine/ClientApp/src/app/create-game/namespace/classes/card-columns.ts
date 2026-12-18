import {CardValueException} from "./variable";

/*
 * The card variables every game starts with: Rank, Suit and Color. A game may rename them, give them other
 * choices and numbers, or switch one off ("cardColumns" in the game JSON). Mirrors the server's CardColumns
 * (Engine/Variables/CardValues.cs): keep the two together.
 */

/** One choice of Rank, Suit or Color. Cards store the id, so renaming or renumbering never touches a card. */
export interface CardOption {
  id: number;
  name: string;
  /** What the choice counts as in formulas and where it sorts (Ace = 14). Left out = see resolveColumns. */
  number?: number | null;
}

/** A game's changes to one default card variable. Everything left out stays standard. */
export interface CardColumn {
  name?: string | null;
  /** v0.50: what players see instead of the name (optional). Empty: the name, with _ as spaces. */
  shownAs?: string | null;
  /** The whole list of choices, in order. Left out or empty = the standard ones. */
  options?: CardOption[] | null;
  /** The game doesn't use this variable. */
  off?: boolean;
  /** Players don't see its value when they point at a card. */
  hidden?: boolean;
  /** Color only: its value for every card and the exceptions, like a card variable of the game's own. */
  initialValue?: string | null;
  exceptions?: CardValueException[] | null;
}

export interface CardColumnSettings {
  rank?: CardColumn | null;
  suit?: CardColumn | null;
  color?: CardColumn | null;
}

export type ColumnKey = 'rank' | 'suit' | 'color';
export const COLUMN_KEYS: ColumnKey[] = ['rank', 'suit', 'color'];

/** The ids rules and filters know them by (the server's CardBuiltIns). */
export const COLUMN_IDS: Record<ColumnKey, number> = {rank: -101, suit: -102, color: -103};
export const STANDARD_NAMES: Record<ColumnKey, string> = {rank: 'Rank', suit: 'Suit', color: 'Color'};

const numbered = (names: string[]): CardOption[] => names.map((name, i) => ({id: i + 1, name, number: i + 1}));

export const STANDARD_OPTIONS: Record<ColumnKey, CardOption[]> = {
  rank: numbered(['Ace', '2', '3', '4', '5', '6', '7', '8', '9', '10', 'Jack', 'Queen', 'King', 'Joker']),
  suit: numbered(['Hearts', 'Diamonds', 'Clubs', 'Spades', 'Other']),
  color: numbered(['Red', 'Black', 'None']),
};

/** A game's own choices get ids from here on, so they never clash with a standard one. */
export const FIRST_OWN_OPTION_ID = 101;
/** The suit of a card without one (a Joker, a Wild). */
export const NO_SUIT_ID = 5;
/** The Joker's rank id: a card of no suit. */
export const JOKER_ID = 14;

/** How the standard Color is worked out, written as the exceptions a game may then change. */
export const STANDARD_COLOR_RULE = {
  initialValue: 'None',
  exceptions: [
    {when: 'this.Suit = Hearts or this.Suit = Diamonds', value: 'Red'},
    {when: 'this.Suit = Clubs or this.Suit = Spades', value: 'Black'},
  ] as CardValueException[],
};

/** A default card variable as a game has it: every field filled in. */
export interface ResolvedColumn {
  key: ColumnKey;
  id: number;
  standardName: string;
  name: string;
  /** v0.50: what players see instead of the name ('' = the name, with _ as spaces). */
  shownAs: string;
  /** Every choice with its number. */
  options: CardOption[];
  off: boolean;
  hidden: boolean;
  /** The choices are the game's own list (not the standard one). */
  ownOptions: boolean;
  initialValue: string | null;
  exceptions: CardValueException[];
}

export type ResolvedColumns = Record<ColumnKey, ResolvedColumn>;

/**
 * Fills in the numbers a list of choices leaves out, as the server does: a standard choice counts as before
 * (its id: Ace 1, King 13), a game's own as the next number after the highest so far.
 */
export function withNumbers(key: ColumnKey, options: CardOption[]): CardOption[] {
  const standardCount = STANDARD_OPTIONS[key].length;
  const given = (o: CardOption) => o.number !== null && o.number !== undefined && !Number.isNaN(Number(o.number));
  let highest = Math.max(0,
    ...options.filter(o => o.id <= standardCount).map(o => given(o) ? Number(o.number) : o.id),
    ...options.filter(given).map(o => Number(o.number)));
  return options.map(o => ({
    id: o.id, name: o.name,
    number: given(o) ? Number(o.number) : o.id <= standardCount ? o.id : ++highest,
  }));
}

export function resolveColumn(key: ColumnKey, column: CardColumn | null | undefined): ResolvedColumn {
  const ownOptions = !!column?.options?.length;
  return {
    key,
    id: COLUMN_IDS[key],
    standardName: STANDARD_NAMES[key],
    name: column?.name?.trim() || STANDARD_NAMES[key],
    shownAs: column?.shownAs?.trim() ?? '',
    options: withNumbers(key, ownOptions ? column.options : STANDARD_OPTIONS[key]),
    off: !!column?.off,
    hidden: !!column?.hidden,
    ownOptions,
    initialValue: column?.initialValue ?? null,
    exceptions: column?.exceptions ?? [],
  };
}

export function resolveColumns(settings: CardColumnSettings | null | undefined): ResolvedColumns {
  return {
    rank: resolveColumn('rank', settings?.rank),
    suit: resolveColumn('suit', settings?.suit),
    color: resolveColumn('color', settings?.color),
  };
}

/** "Queen of Spades", "Skip of Crimson", "Joker": the name of a card that has none of its own (as the server). */
export function autoCardName(value: number, suit: number, columns: ResolvedColumns): string {
  const rank = columns.rank.off ? null : columns.rank.options.find(o => o.id === value)?.name ?? null;
  let suitName = columns.suit.off || suit === NO_SUIT_ID ? null
    : columns.suit.options.find(o => o.id === suit)?.name ?? null;
  if (value === JOKER_ID) suitName = null;
  if (rank === null) return suitName ?? 'Card';
  return suitName === null ? rank : `${rank} of ${suitName}`;
}

export function cardNameOf(card: { value: number, suit: number, name?: string | null }, columns: ResolvedColumns): string {
  return card.name?.trim() || autoCardName(card.value, card.suit, columns);
}

function sameOptions(a: CardOption[], b: CardOption[]): boolean {
  return a.length === b.length && a.every((o, i) => o.id === b[i].id && o.name === b[i].name && o.number === b[i].number);
}

/**
 * What to write into the game JSON for a column: only what differs from standard, so a game that changed
 * nothing has no entry at all (null).
 */
export function columnToSettings(column: ResolvedColumn): CardColumn | null {
  const out: CardColumn = {};
  if (column.name !== column.standardName) out.name = column.name;
  if (column.shownAs.trim()) out.shownAs = column.shownAs.trim();
  const options = withNumbers(column.key, column.options);
  if (!sameOptions(options, STANDARD_OPTIONS[column.key])) out.options = options;
  if (column.off) out.off = true;
  if (column.hidden) out.hidden = true;
  if (column.key === 'color' && (column.initialValue?.trim() || column.exceptions.length)) {
    out.initialValue = column.initialValue ?? '';
    out.exceptions = column.exceptions;
  }
  return Object.keys(out).length ? out : null;
}

export function columnsToSettings(columns: ResolvedColumns): CardColumnSettings | null {
  const out: CardColumnSettings = {};
  for (const key of COLUMN_KEYS) {
    const column = columnToSettings(columns[key]);
    if (column) out[key] = column;
  }
  return Object.keys(out).length ? out : null;
}

/** Keeps only what CGE knows of an imported "cardColumns" block; anything unusable is dropped. */
export function normalizeCardColumns(value: any): CardColumnSettings | null {
  if (!value || typeof value !== 'object') return null;
  const out: CardColumnSettings = {};
  for (const key of COLUMN_KEYS) {
    const column = value[key];
    if (!column || typeof column !== 'object') continue;
    const options: CardOption[] = Array.isArray(column.options)
      ? column.options.filter((o: any) => Number.isInteger(o?.id)).map((o: any) => ({
        id: o.id, name: String(o.name ?? ''),
        ...(Number.isFinite(o.number) ? {number: Math.round(o.number)} : {}),
      }))
      : [];
    const resolved = resolveColumn(key, {
      name: typeof column.name === 'string' ? column.name : null,
      shownAs: typeof column.shownAs === 'string' ? column.shownAs : null,
      options,
      off: column.off === true,
      hidden: column.hidden === true,
      initialValue: column.initialValue == null ? null : String(column.initialValue),
      exceptions: Array.isArray(column.exceptions)
        ? column.exceptions.filter((e: any) => typeof e?.when === 'string')
          .map((e: any) => ({when: e.when, value: String(e.value ?? '')}))
        : [],
    });
    const kept = columnToSettings(resolved);
    if (kept) out[key] = kept;
  }
  return Object.keys(out).length ? out : null;
}

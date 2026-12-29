import {resolveColumns} from '../../create-game/namespace/classes/card-columns';

/**
 * v0.49, "one name, one thing" (PO, 2026-12-17): a name a formula reads after a dot means one thing in the whole
 * game. Variables of every scope, card variables (Rank, Suit and Color under the names the game gives them too),
 * tables, table columns and the game's own functions share one set of names, compared ignoring case, spaces and _
 * (v0.50). v0.50: a name is one word of letters, digits and _ (`nameFormProblem`). Choices, players and sides are not in it (a choice is read against its own variable, so two
 * Choice variables may both have None).
 *
 * This is the builder's one rule: every page where such a name is typed asks it (through
 * `NameUsesService.nameTakenBy`, or `nameTakenBy` below on a game file it already has), and the small "create"
 * form of a missing name does too. The engine's checker says the same for imported and AI games.
 */

/** One name the rule covers: where it is in the game file (a JSON pointer) and what it is, in words. */
export interface NameHolder {
  name: string;
  /** "/variables/3", "/tables/0/columns/2", "/functions/1", "/cardColumns/rank". */
  at: string;
  /** "the player variable Score". */
  words: string;
  /** A variable (game.Side, this.Side, me.Side, Red.Side say whose): it may share a column's name (v0.50: a game variable too). */
  scoped?: boolean;
  /**
   * Read after a player or side (me.Side): a player or side variable, or a column of a table found by its key. Two
   * such may not share a name, as both would be me.Side (the engine's NameHolder.ByOwner).
   */
  byOwner?: boolean;
}

/**
 * Columns of two different tables may have one name (Spades' Seats and Sides both have Team, and every new table
 * starts with a Name column): `tables.Seats.Team` says which. Within one table, and against everything else, a column's
 * name is taken like any other. Kept as one switch so the builder follows the engine if that changes.
 */
export const COLUMNS_MAY_REPEAT_ACROSS_TABLES = true;

/**
 * A column may share its name with a variable (PO, 2026-12-17: "a same name in different scope shouldn't be an
 * issue"): game.Side, this.Side, me.Side and row.Side say which (v0.50: every name has what it belongs to before its
 * dot, so a game variable may too), except a player or side variable and a column of a table found by its key.
 */
export const SCOPED_VARIABLES_MAY_SHARE_A_COLUMNS_NAME = true;

/** Two names are the same name when they are equal ignoring case, spaces and _ ("Lead_Suit" = "leadSuit"). */
export function sameName(a: unknown, b: unknown): boolean {
  return key(a) === key(b);
}

const key = (name: unknown) => String(name ?? '').replace(/[\s_]+/g, '').toLowerCase();

/** v0.50: the words formulas use themselves (the engine's Expression.LanguageWords; v0.51: made from its list of words, FormulaWordsService). */
export const LANGUAGE_WORDS = new Set(['game', 'row', 'tables', 'owner', 'me', 'this', 'here', 'moved', 'changed', 'and', 'or', 'not', 'true',
  'false', 'yes', 'no', 'top']);

/** v0.50: words formulas read after a dot whatever the game holds (the engine's Expression.DotWords). */
export const DOT_WORDS = new Set(['players', 'teams', 'name', 'next', 'previous']);

/** v0.50: the words every list has (the engine's list members; v0.51: from its list of words): a player, side or card variable or a column can't be one. */
export const LIST_WORDS = new Set(['count', 'first', 'last', 'at', 'has', 'where', 'any', 'all', 'map', 'sum', 'max',
  'min', 'sort', 'reverse', 'distinct', 'take', 'skip', 'plus', 'without', 'flat', 'cards']);

/** v0.50: a space typed in a name field becomes _ (Lead Suit: Lead_Suit). */
export const asNameForm = (typed: string): string => typed.replace(/ /g, '_');

/**
 * v0.50: why a name can't be a variable's, column's, table's or function's (the engine's Expression.NameProblem),
 * or null: one word of letters, digits and _, not starting with a digit, not a word formulas use, and (for what is
 * read across a list: a player, side or card variable, a column) not a list's own word.
 */
export function nameFormProblem(name: unknown, readFromLists = true): string | null {
  const text = String(name ?? '').trim();
  if (!text) return null;
  if (!/^[\p{L}_][\p{L}\p{N}_]*$/u.test(text)) return 'A name is one word of letters, digits and _, not starting with a digit (Lead_Suit).';
  const lower = text.toLowerCase();
  if (LANGUAGE_WORDS.has(lower)) return `${lower} is a word formulas use (${lower}.): choose another name.`;
  if (DOT_WORDS.has(lower)) return `${lower} is a word formulas already read after a dot (game.players, me.name, row.next): choose another name.`;
  if (readFromLists && LIST_WORDS.has(lower)) return `${lower} is a word every list has (game.players.${lower} would not read this): choose another name.`;
  return null;
}

const SCOPE_WORDS: Record<number, string> = {0: 'game variable', 1: 'player variable', 2: 'team variable', 3: 'card variable'};

/** Every name of a game file the rule covers, with its place and words. */
export function namesHeld(game: any): NameHolder[] {
  const held: NameHolder[] = [];
  const add = (name: unknown, at: string, words: string, after = '', scoped = false, byOwner = false) => {
    const text = String(name ?? '').trim();
    if (text) held.push({name: text, at, words: `${words} ${text}${after}`, ...(scoped ? {scoped} : {}), ...(byOwner ? {byOwner} : {})});
  };
  (game?.variables ?? []).forEach((v: any, i: number) =>
    add(v?.name, `/variables/${i}`, `the ${SCOPE_WORDS[Number(v?.scope)] ?? 'variable'}`, '', Number(v?.scope ?? 0) !== 0,
      [1, 2].includes(Number(v?.scope ?? 0))));
  const columns = resolveColumns(game?.cardColumns);
  for (const column of [columns.rank, columns.suit, columns.color]) {
    if (!column.off) add(column.name, `/cardColumns/${column.key}`, `the card's own`, '', true);
  }
  (game?.tables ?? []).forEach((t: any, i: number) => {
    add(t?.name, `/tables/${i}`, 'the table');
    const table = String(t?.name ?? '').trim();
    const keyed = !!String(t?.key ?? '').trim();
    (t?.columns ?? []).forEach((c: any, j: number) =>
      add(c?.name, `/tables/${i}/columns/${j}`, 'the column', table ? ` of ${table}` : '', false, keyed));
  });
  (game?.functions ?? []).forEach((f: any, i: number) => add(f?.name, `/functions/${i}`, 'the function'));
  (game?.timers ?? []).forEach((t: any, i: number) => add(t?.name, `/timers/${i}`, 'the timer')); // v0.60: game.Turn_Clock
  return held;
}

/**
 * What already has this name in the game, in words ("the player variable Score"), or null when it is free.
 * `place`: where the name is or goes (a JSON pointer, as `NameHolder.at`): the thing there doesn't clash with
 * itself. A new thing's place ends in "-" ("/variables/-", "/tables/2/columns/-"), so a new column knows its table.
 * `scope`: a new variable's scope (0 game, 1 player, 2 team, 3 card); an existing one's is read at its place.
 */
export function nameTakenBy(game: any, name: unknown, place?: string | null, scope?: number | null): string | null {
  if (!key(name)) return null;
  const table = /^\/tables\/(\d+)\/columns\//.exec(place ?? '')?.[1];
  const variable = /^\/variables\/(\d+|-)$/.exec(place ?? '')?.[1];
  const isColumn = (at: string) => /^\/tables\/\d+\/columns\//.test(at);
  // The thing being named is a variable (it may share a column's name), or a card's own Rank, Suit or Color, read like a card variable
  const myScope = variable === undefined ? null
    : Number(variable === '-' ? scope ?? 0 : game?.variables?.[Number(variable)]?.scope ?? scope ?? 0);
  const isVariable = myScope !== null || /^\/cardColumns\//.test(place ?? '');
  // Read after a player or side (me.Side): a player or side variable, or a column of a table found by its key
  const meByOwner = myScope !== null ? myScope === 1 || myScope === 2
    : table !== undefined && !!String(game?.tables?.[Number(table)]?.key ?? '').trim();
  const holder = namesHeld(game).find(h => h.at !== place && sameName(h.name, name)
    && !(COLUMNS_MAY_REPEAT_ACROSS_TABLES && table !== undefined && isColumn(h.at)
      && !h.at.startsWith(`/tables/${table}/columns/`))
    && !(SCOPED_VARIABLES_MAY_SHARE_A_COLUMNS_NAME && (table !== undefined && !isColumn(h.at) && !/^\/(tables|functions|timers)\//.test(h.at)
      || isVariable && isColumn(h.at)) && !(meByOwner && h.byOwner)));
  return holder?.words ?? null;
}

/** The refusal as a page shows it under the field: "The player variable Score already has this name." */
export function nameTakenProblem(game: any, name: unknown, place?: string | null, scope?: number | null): string | null {
  // v0.50: the name's own form first (a game variable may be a list word: it is never read across a list)
  const isVariable = /^\/variables\//.test(place ?? '') || /^\/cardColumns\//.test(place ?? '');
  const variable = /^\/variables\/(\d+|-)$/.exec(place ?? '')?.[1];
  const myScope = variable === undefined ? null
    : Number(variable === '-' ? scope ?? 0 : game?.variables?.[Number(variable)]?.scope ?? scope ?? 0);
  const form = nameFormProblem(name, /^\/tables\/\d+\/columns\//.test(place ?? '') || (isVariable && myScope !== 0));
  if (form) return form;
  const words = nameTakenBy(game, name, place, scope);
  return words ? `${words.charAt(0).toUpperCase()}${words.slice(1)} already has this name.` : null;
}

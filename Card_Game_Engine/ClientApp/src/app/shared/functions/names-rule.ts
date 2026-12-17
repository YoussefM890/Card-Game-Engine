import {resolveColumns} from '../../create-game/namespace/classes/card-columns';

/**
 * v0.49, "one name, one thing" (PO, 2026-12-17): a name a formula reads in brackets or after a dot means one thing
 * in the whole game. Variables of every scope, card variables (Rank, Suit and Color under the names the game
 * gives them too), tables, table columns and the game's own functions share one set of names, compared ignoring
 * case and spaces. Choices, players and sides are not in it (a choice is read against its own variable, so two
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
  /** A card, player or side variable (this.Side, [Side:me], [Side:Red] say whose): it may share a column's name. */
  scoped?: boolean;
  /**
   * Read with an owner ([Side:me]): a player or side variable, or a column of a table found by its key. Two such may
   * not share a name, as both would be [Side:me] (the engine's NameHolder.ByOwner).
   */
  byOwner?: boolean;
}

/**
 * Columns of two different tables may have one name (Spades' Seats and Sides both have Team, and every new table
 * starts with a Name column): `[Seats.Team]` says which. Within one table, and against everything else, a column's
 * name is taken like any other. Kept as one switch so the builder follows the engine if that changes.
 */
export const COLUMNS_MAY_REPEAT_ACROSS_TABLES = true;

/**
 * A column may share its name with a card, player or side variable (PO, 2026-12-17: "a same name in different scope
 * shouldn't be an issue"): this.Side, [Side:me] and [Seats.Side] say which, and [Side] alone is refused where it is
 * written (the engine's UnclearNames; the formula colours show it unclear). A game variable, written [Phase] and
 * nothing else, may not.
 */
export const SCOPED_VARIABLES_MAY_SHARE_A_COLUMNS_NAME = true;

/** Two names are the same name when they are equal ignoring case and spaces ("Lead suit" = "leadSuit"). */
export function sameName(a: unknown, b: unknown): boolean {
  return key(a) === key(b);
}

const key = (name: unknown) => String(name ?? '').replace(/\s+/g, '').toLowerCase();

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
  // The thing being named is a card, player or side variable (it may share a column's name)
  const myScope = variable === undefined ? null
    : Number(variable === '-' ? scope ?? 0 : game?.variables?.[Number(variable)]?.scope ?? scope ?? 0);
  const meScoped = myScope !== null && myScope !== 0;
  // Read with an owner ([Side:me]): a player or side variable, or a column of a table found by its key
  const meByOwner = myScope !== null ? myScope === 1 || myScope === 2
    : table !== undefined && !!String(game?.tables?.[Number(table)]?.key ?? '').trim();
  const holder = namesHeld(game).find(h => h.at !== place && sameName(h.name, name)
    && !(COLUMNS_MAY_REPEAT_ACROSS_TABLES && table !== undefined && isColumn(h.at)
      && !h.at.startsWith(`/tables/${table}/columns/`))
    && !(SCOPED_VARIABLES_MAY_SHARE_A_COLUMNS_NAME && (table !== undefined && h.scoped || meScoped && isColumn(h.at))
      && !(meByOwner && h.byOwner)));
  return holder?.words ?? null;
}

/** The refusal as a page shows it under the field: "The player variable Score already has this name." */
export function nameTakenProblem(game: any, name: unknown, place?: string | null, scope?: number | null): string | null {
  const words = nameTakenBy(game, name, place, scope);
  return words ? `${words.charAt(0).toUpperCase()}${words.slice(1)} already has this name.` : null;
}

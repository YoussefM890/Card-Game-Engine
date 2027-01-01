/**
 * v0.63: is the game in the builder still the one that lies on the table? With variants the builder shows one of them at a time, and
 * opening another one changes nothing. So it remembers how the open one was when the game was sent (or when it was opened), and which
 * ones were left changed.
 */
export interface SentGame {
  /** The names of the ways to play, as they were sent. */
  names: string;
  /** The one that is looked at: its id ('': the game itself), the game as it was, and as it is. */
  way: string;
  was: string;
  is: string;
  /** Those that were changed and left. */
  left: readonly string[];
}

function apart({variants, variantsLabel, baseName, ...game}: any): { names: string, is: string } {
  const all = (variants ?? []).map((it: any) => [it.id, it.name, it.description]);
  return {names: JSON.stringify([all, variantsLabel ?? '', baseName ?? '']), is: JSON.stringify(game)};
}

/** The builder's game goes to the table now. */
export function sentNow(game: any, way: string): SentGame {
  const {names, is} = apart(game);
  return {names, way, was: is, is, left: []};
}

/** The builder shows this now. */
export function lookedAt(sent: SentGame, game: any, way: string): SentGame {
  const {is} = apart(game);
  if (way === sent.way) return is === sent.is ? sent : {...sent, is};
  const left = sent.is === sent.was || sent.left.includes(sent.way) ? sent.left : [...sent.left, sent.way];
  return {...sent, way, was: is, is, left};
}

/** The table has another game than the builder (or none at all). Of `lookedAt`. */
export const isOldGame = (sent: SentGame | undefined, game: any): boolean => !sent || sent.left.length > 0 || sent.is !== sent.was || apart(game).names !== sent.names;

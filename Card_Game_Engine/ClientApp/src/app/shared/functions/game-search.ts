/*
 * The search for games. On the first page it is one field above My games and the Library, for both: what stands on top (the
 * words and the number of players) goes for both lists; a tag goes for the Library alone, saved games have none. Inside a
 * room it finds a game of the Library by the same rules.
 */

/** Capitals and accents make no difference, neither in what is typed nor in what a game says. */
const plain = (text: string) => text.toLowerCase().normalize('NFKD').replace(/\p{M}/gu, '');

export const searchWords = (search: string): string[] => plain(search).split(/\s+/).filter(Boolean);

/** Whether each word is somewhere in these texts, in any order. */
export function hasWords(words: string[], texts: (string | null | undefined)[]): boolean {
  if (!words.length) return true;
  const all = plain(texts.filter(Boolean).join('\n'));
  return words.every(word => all.includes(word));
}

/** Whether so many can play it, with all its ways to play (null: any number). */
export const seatsSoMany = (game: { players: number, playersMax?: number }, count: number | null): boolean =>
  count === null || (game.players <= count && count <= (game.playersMax ?? game.players));

export interface GameFilter {
  words: string[];
  players: number | null;
  tag: string | null;
}

/** The Library games that match. */
export function findInLibrary<T extends { title: string, description: string, tags?: string[], players: number, playersMax?: number }>(
  games: T[], {words, players, tag}: GameFilter): T[] {
  return games.filter(g => seatsSoMany(g, players) && (tag === null || !!g.tags?.includes(tag)) &&
    hasWords(words, [g.title, g.description, ...(g.tags ?? [])]));
}

/** The saved games that match: a tag says nothing about them. */
export function findInSaved<T extends { name: string, game: any, players: number, playersMax?: number }>(
  entries: T[], {words, players}: GameFilter): T[] {
  return entries.filter(e => seatsSoMany(e, players) && hasWords(words, [e.name, e.game?.description]));
}

/** The numbers of players to choose from: those of both lists, and the chosen one as long as it is chosen. */
export const playerChoices = (games: { players: number }[], chosen: number | null): number[] =>
  [...new Set([...games.map(g => g.players), chosen ?? 0])].filter(n => n > 0).sort((a, b) => a - b);

export interface ListsShown {
  saved: boolean;
  library: boolean;
  /** Neither has a match: said once, for both. */
  nothing: boolean;
}

/**
 * Which of the two lists stand on the page. One without a match goes away; the Library stays as long as a tag is chosen (its
 * tags are the only place to take it back), while it is read, and when it couldn't be read (so it says so).
 */
export function listsShown(filter: GameFilter, found: { saved: number, library: number }, unread: 'loading' | 'failed' | null): ListsShown {
  const forBoth = filter.words.length > 0 || filter.players !== null;
  return {
    saved: !forBoth || found.saved > 0,
    library: !forBoth || found.library > 0 || filter.tag !== null || unread !== null,
    nothing: forBoth && !found.saved && !found.library && unread !== 'loading',
  };
}

/*
 * What a game file holds that this version of the app doesn't know (a newer version wrote it, or another program), kept
 * whatever it is called: it lies beside the builder's form, so nothing in the app reads, checks or sends it, and it is
 * written back when the game is saved, copied, downloaded or added to the Library.
 */

/** The most such parts may hold together, in letters: a game comes from anybody, and is kept in this browser. */
export const KEPT_MOST = 2_000_000;

/** What a game file may say that is no field of the builder's form, or not always. */
const READ_ELSEWHERE = ['tables', 'functions', 'timers', 'variants', 'variantsLabel', 'baseName', 'howToPlay', 'files', 'effects', 'cardShows',
  'fileData', 'madeWith', 'inLibrary', 'deck', 'cgeDeck', 'variantName', 'variantDescription', 'otherWaysToPlay'];

/** The builder's form, as far as this needs it. */
interface GameForm {
  controls: object;
}

const kept = new WeakMap<GameForm, Record<string, any>>();

/** The parts of a game that are none of the known ones (as the server reads names: "Name" is "name"). */
export function unknownParts(game: any, known: string[]): Record<string, any> {
  if (!game || typeof game !== 'object' || Array.isArray(game)) return {};
  const names = new Set([...known, ...READ_ELSEWHERE].map(name => name.toLowerCase()));
  return Object.fromEntries(Object.entries(game).filter(([name, value]) => value !== undefined && !names.has(name.toLowerCase())));
}

/** What of these parts is kept, and the names of those that would be too much. */
export function thatFit(parts: Record<string, any>): { parts: Record<string, any>, tooBig: string[] } {
  let left = KEPT_MOST;
  const tooBig: string[] = [];
  const fit = Object.entries(parts).filter(([name, value]) => {
    const size = name.length + JSON.stringify(value).length;
    if (size > left) return !tooBig.push(name);
    left -= size;
    return true;
  });
  return {parts: Object.fromEntries(fit), tooBig};
}

/** The parts of the form's game that this version doesn't know. */
export const keptParts = (form: GameForm): Record<string, any> => kept.get(form) ?? {};

export function keepParts(form: GameForm, parts: Record<string, any>) {
  kept.set(form, thatFit(parts).parts);
}

/** Another game comes into the form with its own such parts; the same one, changed, keeps those it has. */
export function keepPartsOf(form: GameForm, game: any, sameGame: boolean) {
  const own = unknownParts(game, Object.keys(form.controls));
  keepParts(form, sameGame ? {...keptParts(form), ...own} : own);
}

/** The form's game as a file, with those parts. */
export const withKeptParts = (form: GameForm, game: any): any => ({...game, ...keptParts(form)});

/** A game file in two: as the app knows it (what goes to a table, to the server and to an AI), and the rest. */
export function apart(form: GameForm, game: any): { game: any, parts: Record<string, any> } {
  const parts = unknownParts(game, Object.keys(form.controls));
  return {game: Object.fromEntries(Object.entries(game).filter(([name]) => !Object.hasOwn(parts, name))), parts};
}

/**
 * The changes of a way to play, worked out again, with what the old ones held that this version doesn't know (cells moved
 * and an order of the parts are of a way only).
 */
export function changesKept(form: GameForm, before: any, now: any): any {
  const known = [...Object.keys(form.controls), ...READ_ELSEWHERE];
  return {...now, ...unknownParts(before, [...known, 'cells', ...known.map(name => name + 'Order')])};
}

/** Why a file loses such a part (null: it doesn't). */
export function partsLostText(form: GameForm, game: any): string | null {
  const {tooBig} = thatFit(unknownParts(game, Object.keys(form.controls)));
  if (!tooBig.length) return null;
  const names = tooBig.slice(0, 3).map(name => `“${name.slice(0, 40)}”`).join(', ') + (tooBig.length > 3 ? ` and ${tooBig.length - 3} more` : '');
  const one = tooBig.length === 1;
  return `This file has ${one ? 'a part' : 'parts'} this version of the app doesn't know (${names}). ` +
    `Such parts may be ${KEPT_MOST / 1_000_000} MB together, so ${one ? 'it was' : 'they were'} left out.`;
}

/*
 * The table's game comes back from the server when the page is loaded again: without those parts, which it never got. They
 * wait in this tab, like the seat.
 */
const TAB = 'cge.table.keptParts';

export function rememberForTab(parts: Record<string, any>) {
  try {
    if (Object.keys(parts).length) sessionStorage.setItem(TAB, JSON.stringify(parts)); else sessionStorage.removeItem(TAB);
  } catch {
    sessionStorage.removeItem(TAB); // no room: never the parts of another game
  }
}

export function rememberedInTab(): Record<string, any> {
  try {
    return JSON.parse(sessionStorage.getItem(TAB) ?? '{}') ?? {};
  } catch {
    return {};
  }
}

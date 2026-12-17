/**
 * v0.49: a builder page with an Apply bar that keeps a draft (Variables, Tables, Functions, Player actions). The
 * builder asks it for the game as it would apply it (what a formula typed on it can name), and puts a thing made
 * for a missing name into its draft when the thing is of its own list: a write to the applied game would be
 * overwritten by the draft at Apply, and the page is never rebuilt for it (its other edits stay).
 */
export interface DraftPage {
  /** Lays this page's draft over a copy of the game (changed in place), as Apply would. */
  draftGame(game: any): void;

  /**
   * Adds a new thing of this page's own list to its draft, opens and shows it. Answers the key the page marks it
   * with (data-focus, "variable:12"), or null when the thing is not of this page's (the builder writes it then).
   */
  addDraft?(kind: string, item: any, of: string | null): string | null;

  /** Takes a thing added with addDraft out again (Undo), when it is still as it was added. False: it changed. */
  removeDraft?(kind: string, item: any, of: string | null): boolean;
}

export function isDraftPage(page: unknown): page is DraftPage {
  return !!page && typeof (page as DraftPage).draftGame === 'function';
}

const same = (a: unknown, b: unknown) => String(a ?? '').trim().toLowerCase() === String(b ?? '').trim().toLowerCase();

/** Whether two things are the same thing as made (the tag and form-only fields aside), for Undo. */
export function unchangedSince(now: any, made: any, essence: (item: any) => unknown): boolean {
  return !!now && JSON.stringify(essence(now)) === JSON.stringify(essence(made));
}

/** The index of a thing in a list by its id, else its name. */
export function indexOfThing(list: any[], item: any): number {
  return list.findIndex(x => item?.id != null && x?.id != null ? String(x.id) === String(item.id) : same(x?.name, item?.name));
}

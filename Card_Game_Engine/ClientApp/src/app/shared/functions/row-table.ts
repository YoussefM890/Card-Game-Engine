/**
 * v0.50: the table a part runs "for each row of" (a rule, a step, a player action, a permission line, a test): the
 * part's box carries it as data-row-table, and every formula field inside reads it here, so the list as you type,
 * the colours, Go to, the missing-name check and the board's lights all take row. as the same table. A step's own
 * table wins over its rule's (the nearest box).
 *
 * v0.52: a part may name its row ("as": "lane"), carried as data-row-name: then "row" there is the nearest part
 * around it that keeps the name row, and the name is given to the formulas as "lane:Lanes" (rowNamesAt).
 */
export function rowTableAt(element: Element | null | undefined): string | null {
  for (let box = element?.closest('[data-row-table]'); box; box = box.parentElement?.closest('[data-row-table]')) {
    if (isNamed(box.getAttribute('data-row-name'))) continue;
    return box.getAttribute('data-row-table')?.trim() || null;
  }
  return null;
}

/** v0.52: the named rows of the parts around a field, as the engine takes them with a formula's names ("lane:Lanes"). */
export function rowNamesAt(element: Element | null | undefined): string[] {
  const found: string[] = [];
  for (let box = element?.closest('[data-row-name]'); box; box = box.parentElement?.closest('[data-row-name]')) {
    const name = box.getAttribute('data-row-name')?.trim() ?? '';
    const table = box.getAttribute('data-row-table')?.trim();
    if (isNamed(name) && table && !found.some(f => f.split(':')[0].toLowerCase() === name.toLowerCase())) found.push(`${name}:${table}`);
  }
  return found;
}

/** The named rows as a map from name to table (for the board's lights). */
export function rowNameTables(element: Element | null | undefined): Record<string, string> {
  return Object.fromEntries(rowNamesAt(element).map(n => n.split(':') as [string, string]));
}

/** The value for a part's data-row-table: its "each" table, or null (no attribute). */
export function rowTableMark(each: unknown): string | null {
  return typeof each === 'string' && each.trim() ? each.trim() : null;
}

/** v0.52: the value for a part's data-row-name: its row's own name, or null (it is "row"). */
export function rowNameMark(name: unknown): string | null {
  return isNamed(name) ? String(name).trim() : null;
}

/** A row's name, as the engine takes one: one word, letters, digits and _, starting with a letter. */
export const ROW_NAME = /^[\p{L}_][\p{L}\p{N}_]*$/u;

/** Words a row can't be called: formulas already have them. */
const TAKEN = new Set(['and', 'or', 'not', 'true', 'false', 'yes', 'no', 'me', 'here', 'this', 'game', 'tables', 'owner', 'moved', 'changed']);

/** What is wrong with a row's name (null: it can be used; empty is "row"). */
export function rowNameProblem(name: unknown): string | null {
  const text = typeof name === 'string' ? name.trim() : '';
  if (!text || text.toLowerCase() === 'row') return null;
  if (!ROW_NAME.test(text)) return 'One word: letters, digits and _, starting with a letter';
  if (TAKEN.has(text.toLowerCase())) return `"${text}" already means something in formulas`;
  return null;
}

function isNamed(name: unknown): boolean {
  return typeof name === 'string' && !!name.trim() && name.trim().toLowerCase() !== 'row' && !rowNameProblem(name);
}

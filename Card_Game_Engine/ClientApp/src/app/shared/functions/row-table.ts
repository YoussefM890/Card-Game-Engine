/**
 * v0.50: the table a part runs "for each row of" (a rule, a step, a player action, a permission line, a test): the
 * part's box carries it as data-row-table, and every formula field inside reads it here, so the list as you type,
 * the colours, Go to, the missing-name check and the board's lights all take row. as the same table. A step's own
 * table wins over its rule's (the nearest box).
 */
export function rowTableAt(element: Element | null | undefined): string | null {
  const name = element?.closest('[data-row-table]')?.getAttribute('data-row-table');
  return name?.trim() || null;
}

/** The value for a part's data-row-table: its "each" table, or null (no attribute). */
export function rowTableMark(each: unknown): string | null {
  return typeof each === 'string' && each.trim() ? each.trim() : null;
}

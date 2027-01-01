/** Functions whose arguments name cells, and the first argument that does: cards(8), total(c => c.Value, 8), adds(c => c.Value, 7, 8). */
const CELL_FUNCTIONS: Record<string, number> = {cards: 0, total: 1, adds: 2};

/**
 * The board cells a rule value names, for showing them on the board: a list of positions ("23,2"), a card read
 * at a cell (cell(13).top.Value) and the cells of cards(), total() and adds(). Only whole numbers written in the value
 * count; a cell worked out by a formula can't be known here.
 */
export function cellsInValue(value: unknown): Set<number> {
  const cells = new Set<number>();
  if (value == null) return cells;
  const text = String(value).replace(/"[^"]*"/g, '""');

  for (const match of text.matchAll(/\bcell\s*\(\s*(\d+)\s*\)/gi)) cells.add(Number(match[1]));

  for (const match of text.matchAll(/\b(cards|total|adds)\s*\(/gi)) {
    const first = CELL_FUNCTIONS[match[1].toLowerCase()];
    let depth = 0, argument = 0, current = '';
    const take = () => {
      if (argument >= first && /^\s*\d+\s*$/.test(current)) cells.add(Number(current));
      current = '';
    };
    for (let i = match.index! + match[0].length; i < text.length; i++) {
      const c = text[i];
      if (c === '(') depth++;
      if (c === ')') {
        if (depth === 0) break;
        depth--;
      }
      if (c === ',' && depth === 0) {
        take();
        argument++;
      } else {
        current += c;
      }
    }
    take();
  }
  return cells;
}

/**
 * v0.63: what lights up for a list of cells picked and written (a line of Move permissions: 8, 9, row.Hand): its numbers, and
 * the cells and columns its formulas read.
 */
export function listLights(list: (number | string)[], tables: Parameters<typeof tableLights>[1], rowTable: string | null): { cells: Set<number>, columns: Set<string> } {
  const written = list.filter(one => typeof one === 'string').join(', ');
  const {cells, columns} = tableLights(written, tables, rowTable);
  for (const cell of [...list.filter(one => typeof one === 'number'), ...cellsInValue(written)]) cells.add(cell);
  return {cells, columns};
}

/** v0.50: a lit table column, as the board's lights keep it ("Seats" + "Hand", compared without case). */
export function columnKey(table: string, column: string): string {
  return `${table.trim().toLowerCase()}\u0000${column.trim().toLowerCase()}`;
}

/** The steps between a row and its column: row.next.Hand, tables.Seats.at(2).Hand, tables.Seats.first.Hand. */
const ROW_STEPS = String.raw`(?:\s*\.\s*(?:next|previous)(?:\s*\(\s*\d*\s*\))?|\s*\.\s*(?:first|last|random)|\s*\.\s*at\s*\([^()]*\))*`;

/**
 * v0.50: the table columns a formula reads (row.Hand with the part's table, tables.Seats.Hand, tables.Seats.at(2).Hand,
 * row.next.Hand) and the board cells those columns hold (every row's: which row a formula lands on isn't known
 * before the game runs). Lights the board and the tables under it as the creator points at the formula.
 */
export function tableLights(value: unknown, tables: { name: string, columns: { name: string, type: string }[], rows: Record<string, any>[] }[] | null | undefined,
                            rowTable: string | null, rows: Record<string, string> = {}): { cells: Set<number>, columns: Set<string> } {
  const cells = new Set<number>();
  const columns = new Set<string>();
  if (value == null || !tables?.length) return {cells, columns};
  const text = String(value).replace(/"[^"]*"/g, '""');
  const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();
  const take = (tableName: string | null, columnName: string) => {
    const table = tableName ? tables.find(t => same(t.name, tableName)) : undefined;
    const column = table?.columns.find(c => same(c.name, columnName));
    if (!table || !column) return;
    columns.add(columnKey(table.name, column.name));
    if (column.type !== 'cell' && column.type !== 'cells') return;
    for (const row of table.rows) {
      const key = Object.keys(row).find(k => same(k, column.name));
      const own = key == null ? null : row[key];
      for (const number of String(Array.isArray(own) ? own.join(',') : own ?? '').match(/\d+/g) ?? []) cells.add(Number(number));
    }
  };
  for (const match of text.matchAll(new RegExp(String.raw`(?<![\p{L}\p{N}_.])row${ROW_STEPS}\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)`, 'gu')))
    take(rowTable, match[1]);
  // v0.52: a named row (lane.Spot in a block "as lane"): its table's column
  for (const [name, table] of Object.entries(rows))
    for (const match of text.matchAll(new RegExp(String.raw`(?<![\p{L}\p{N}_.])${name}${ROW_STEPS}\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)`, 'giu')))
      take(table, match[1]);
  for (const match of text.matchAll(new RegExp(String.raw`(?<![\p{L}\p{N}_.])tables\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)${ROW_STEPS}\s*\.\s*([\p{L}_][\p{L}\p{N}_]*)`, 'gu')))
    take(match[1], match[2]);
  return {cells, columns};
}

/** Functions whose arguments name cells, and the first argument that does: cards(8), total([Value], 8), adds([Value], 7, 8). */
const CELL_FUNCTIONS: Record<string, number> = {cards: 0, total: 1, adds: 2};

/**
 * The board cells a rule value names, for showing them on the board: a list of positions ("23,2"), a card read
 * at a cell ([Value:13]) and the cells of cards(), total() and adds(). Only whole numbers written in the value
 * count; a cell worked out by a formula can't be known here.
 */
export function cellsInValue(value: unknown): Set<number> {
  const cells = new Set<number>();
  if (value == null) return cells;
  const text = String(value).replace(/"[^"]*"/g, '""');

  for (const match of text.matchAll(/\[[^\[\]:]+:\s*(\d+)\s*\]/g)) cells.add(Number(match[1]));

  for (const match of text.matchAll(/\b(cards|total|adds)\s*\(/gi)) {
    const first = CELL_FUNCTIONS[match[1].toLowerCase()];
    let depth = 0, argument = 0, current = '';
    const take = () => {
      if (argument >= first && /^\s*\d+\s*$/.test(current)) cells.add(Number(current));
      current = '';
    };
    for (let i = match.index! + match[0].length; i < text.length; i++) {
      const c = text[i];
      if (c === '(' || c === '[') depth++;
      if (c === ')' || c === ']') {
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

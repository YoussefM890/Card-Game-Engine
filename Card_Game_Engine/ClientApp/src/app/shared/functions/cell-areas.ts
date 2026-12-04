/**
 * Merged cells in the builder (v0.35), the same rule as the server's CellAreas: a cell with mergeTo covers the
 * rectangle from itself (top-left corner) to mergeTo (bottom-right corner). Areas the server would refuse (off the
 * board, backward, overlapping) are left out here; the checker explains them.
 */
export interface BuilderArea {
  /** 0-based row and column of the top-left corner, and the size in squares. */
  row: number;
  col: number;
  rows: number;
  cols: number;
}

export interface BuilderAreas {
  /** The merged cells, by cell id. */
  areas: Map<number, BuilderArea>;
  /** Squares covered by a merged cell: square → the merged cell. */
  covered: Map<number, number>;
}

export function cellAreas(grid: Record<number, { mergeTo?: number | null }> | null | undefined,
                          width: number, height: number): BuilderAreas {
  const areas = new Map<number, BuilderArea>();
  const covered = new Map<number, number>();
  const taken = new Set<number>();
  const size = width * height;
  for (const id of Object.keys(grid ?? {}).map(Number).sort((a, b) => a - b)) {
    const last = grid![id]?.mergeTo;
    if (last == null || last === id || id < 0 || id >= size || last < 0 || last >= size) continue;
    const area = {row: Math.floor(id / width), col: id % width, rows: 0, cols: 0};
    const lastRow = Math.floor(last / width), lastCol = last % width;
    if (lastRow < area.row || lastCol < area.col) continue;
    area.rows = lastRow - area.row + 1;
    area.cols = lastCol - area.col + 1;
    const squares: number[] = [];
    for (let r = area.row; r <= lastRow; r++) for (let c = area.col; c <= lastCol; c++) squares.push(r * width + c);
    if (squares.some(s => taken.has(s))) continue;
    squares.forEach(s => taken.add(s));
    squares.filter(s => s !== id).forEach(s => covered.set(s, id));
    areas.set(id, area);
  }
  return {areas, covered};
}

/** The top-left and bottom-right corners of the rectangle two clicked squares span (in either order). */
export function corners(a: number, b: number, width: number): { first: number, last: number } {
  const top = Math.min(Math.floor(a / width), Math.floor(b / width));
  const bottom = Math.max(Math.floor(a / width), Math.floor(b / width));
  const left = Math.min(a % width, b % width);
  const right = Math.max(a % width, b % width);
  return {first: top * width + left, last: bottom * width + right};
}

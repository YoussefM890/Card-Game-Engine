// Mirror grid for Top perspective (180° rotation)
export function mirrorGrid(grid: any[], rows: number, columns: number): any[] {
  if (grid.length !== rows * columns) {
    throw new Error("Grid size doesn't match the given rows and columns");
  }

  const mirrored: any[] = new Array(rows * columns);

  for (let i = 0; i < rows; i++) {
    for (let j = 0; j < columns; j++) {
      const oldIndex: number = i * columns + j;
      const newIndex: number = (rows - 1 - i) * columns + (columns - 1 - j);
      mirrored[newIndex] = grid[oldIndex];
    }
  }
  return mirrored;
}

// Rotate grid 90° counter-clockwise for Left perspective
export function rotateGridLeft(grid: any[], rows: number, columns: number): any[] {
  if (grid.length !== rows * columns) {
    throw new Error("Grid size doesn't match the given rows and columns");
  }

  const rotated: any[] = new Array(rows * columns);

  for (let i = 0; i < rows; i++) {
    for (let j = 0; j < columns; j++) {
      const oldIndex: number = i * columns + j;
      // New position: column becomes row (from right), row becomes column
      const newRow: number = columns - 1 - j;
      const newCol: number = i;
      const newIndex: number = newRow * rows + newCol;
      rotated[newIndex] = grid[oldIndex];
    }
  }
  return rotated;
}

// Rotate grid 90° clockwise for Right perspective
export function rotateGridRight(grid: any[], rows: number, columns: number): any[] {
  if (grid.length !== rows * columns) {
    throw new Error("Grid size doesn't match the given rows and columns");
  }

  const rotated: any[] = new Array(rows * columns);

  for (let i = 0; i < rows; i++) {
    for (let j = 0; j < columns; j++) {
      const oldIndex: number = i * columns + j;
      // New position: column becomes row, row becomes column (from bottom)
      const newRow: number = j;
      const newCol: number = rows - 1 - i;
      const newIndex: number = newRow * rows + newCol;
      rotated[newIndex] = grid[oldIndex];
    }
  }
  return rotated;
}

// Rotate grid 90° clockwise, repeated `times` times (0-3)
// Returns { grid, rows, columns } with updated dimensions
export function rotateGrid(
  grid: any[],
  rows: number,
  columns: number,
  times: number = 1
): { grid: any[], rows: number, columns: number } {
  const rotations = ((times % 4) + 4) % 4; // Normalize to 0-3, handles negatives

  if (rotations === 0) return {grid: [...grid], rows, columns}; // Return copy, no rotation

  let result = grid;
  let currentRows = rows;
  let currentCols = columns;

  for (let r = 0; r < rotations; r++) {
    // After 90° rotation, dimensions swap
    const newRows = currentCols;
    const newCols = currentRows;
    const rotated: any[] = new Array(newRows * newCols);

    for (let i = 0; i < currentRows; i++) {
      for (let j = 0; j < currentCols; j++) {
        const oldIndex = i * currentCols + j;
        // 90° clockwise: (i, j) -> (j, currentRows - 1 - i)
        const newRow = j;
        const newCol = currentRows - 1 - i;
        const newIndex = newRow * newCols + newCol;
        rotated[newIndex] = result[oldIndex];
      }
    }

    result = rotated;
    currentRows = newRows;
    currentCols = newCols;
  }

  return {grid: result, rows: currentRows, columns: currentCols};
}

/** v0.61: the spots of cards that lie anywhere in their cell, turned with the board (as rotateGrid turns it, 90° clockwise each time). */
export function turnSpots(cells: { topCard?: any, cards?: any[] | null }[], times: number): void {
  for (const cell of cells) {
    for (const card of new Set([cell.topCard, ...cell.cards ?? []])) {
      for (let r = 0; card?.at && r < times; r++) card.at = {x: +(1 - card.at.y).toFixed(3), y: card.at.x};
    }
  }
}

/**
 * Works out where each cell is drawn on the board as the viewer sees it (after rotating): its row and column, and
 * for a merged cell the rectangle it spans. A merged cell's rectangle is found from where its own square and the
 * squares it covers ended up, so it turns with the board (a bottom row becomes a side column). Sets item.area.
 */
export function placeCells(grid: any[], rows: number, columns: number): void {
  const squares = new Map<number, number[]>();
  grid.forEach((item, index) => {
    if (!item) return;
    const owner = item.coveredBy ?? ((item.spanColumns ?? 1) * (item.spanRows ?? 1) > 1 ? item.id : null);
    if (owner == null) return;
    if (!squares.has(owner)) squares.set(owner, []);
    squares.get(owner)!.push(index);
  });
  grid.forEach((item, index) => {
    if (!item) return;
    const own = item.coveredBy == null ? squares.get(item.id) : undefined;
    if (!own) {
      item.area = {row: Math.floor(index / columns) + 1, col: (index % columns) + 1, rows: 1, cols: 1};
      return;
    }
    const r = own.map(i => Math.floor(i / columns));
    const c = own.map(i => i % columns);
    const top = Math.min(...r), left = Math.min(...c);
    item.area = {row: top + 1, col: left + 1, rows: Math.max(...r) - top + 1, cols: Math.max(...c) - left + 1};
  });
}

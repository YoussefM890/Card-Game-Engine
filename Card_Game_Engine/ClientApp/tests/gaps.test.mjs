// v0.61: the gaps between the cells, set for the whole board (src/app/shared/functions/board-size.ts), and where the cells'
// names go when the rows stand close (_reusable-components/grid/cell-names.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const load = async path => {
  const made = await build({entryPoints: [fileURLToPath(new URL(path, import.meta.url))], bundle: true, write: false, format: 'esm'});
  return import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
};
const {boardTracks, cardOutline, cellRect, closeCells, gapsOf, GAP_SIZES, liesAcross, normalizeBoard, pileCardHeight, staysTogether, tableCardHeight, trackContent, tracksBetween,
  turnedBoard, usesFreeSpace} =
  await load('../src/app/shared/functions/board-size.ts');
const {rowsWithNamesUnder, tableNames} = await load('../src/app/_reusable-components/grid/cell-names.ts');
const {accepted, boardAsAsked, boardByHand, boardFile, boardOnly, editedBoard, madeFrom, sameBoard} = await load('../src/app/create-game/ai-chat/ai-board.ts');

/** A board of plain cells; `more` changes some, by id. */
const cells = (rows, cols, more = {}) => Array.from({length: rows * cols}, (_, id) =>
  ({id, area: {row: Math.floor(id / cols) + 1, col: id % cols + 1, rows: 1, cols: 1}, ...more[id]}));

/** The board as the table draws it: filled, with its one card size. */
function drawn(grid, rows, cols, board, [width, height] = [1200, 700], under = Array(rows).fill(false), free = null) {
  const settings = {fill: true, ...board};
  const t = boardTracks(cols, rows, settings, under, width, height, settings.fill ? trackContent(grid, rows, cols) : null, free);
  if (settings.fill) {
    t.cardHeight = tableCardHeight(t, grid);
    t.pileHeight = pileCardHeight(t, t.cardHeight);
  }
  return t;
}

// Worked out with v0.60's own board-size.ts
const GOLD = {colGap: 8, unitWidth: 50.0625, fillWidth: 39.909, fillHeight: 45.4545, fillRowGap: 20};

const near = (a, b, why) => assert.ok(Math.abs(a - b) < 0.05, `${why ?? ''} ${a} is not ${b}`);

test('a board that says nothing has the sizes it always had', () => {
  const plain = boardTracks(9, 8, {fill: false}, Array(8).fill(false), 1100, 590);
  assert.equal(plain.colGaps.length, 8);
  for (const gap of plain.colGaps) near(gap, GOLD.colGap);
  near(plain.unitWidth, GOLD.unitWidth);
  const filled = boardTracks(8, 11, {fill: true}, Array(11).fill(true), 360, 700, trackContent(cells(11, 8), 11, 8));
  near(filled.unitWidth, GOLD.fillWidth);
  near(filled.unitHeight, GOLD.fillHeight);
  near(filled.rowGaps[0], GOLD.fillRowGap);
  for (const board of [{gapWidth: 8, gapHeight: 8}, {gapWidth: null}]) {
    assert.deepEqual(boardTracks(9, 8, {fill: false, ...board}, Array(8).fill(false), 1100, 590), plain);
  }
});

test('Medium is the usual gap and is not written in the game', () => {
  const [small, medium, big] = GAP_SIZES.map(s => s.gap);
  assert.deepEqual(gapsOf(null), {width: medium, height: medium});
  assert.ok(small > 0 && small < medium && big >= 2 * medium);
  assert.equal(normalizeBoard({fill: true, gapWidth: medium, gapHeight: medium}), null);
  assert.deepEqual(normalizeBoard({gapWidth: 0, gapHeight: medium}), {fill: true, biggerCards: null, bestHeld: null, gapWidth: 0});
  // what is not a gap is none, one that is too small or too big is the nearest there is
  assert.deepEqual(gapsOf({gapWidth: -5, gapHeight: 900}), {width: 0, height: 24});
  assert.deepEqual(gapsOf({gapWidth: 'wide', gapHeight: NaN}), {width: medium, height: medium});
});

test('a gap keeps its share of the cells on a small screen', () => {
  const share = (gap, size) => { // gap against a square's height
    const t = drawn(cells(8, 8), 8, 8, {fill: false, gapWidth: gap, gapHeight: gap}, size);
    return t.rowGaps[0] / t.unitHeight;
  };
  // (under 60 px a square's gap shrinks with it; a bigger square keeps its 8 px, so its share is a little smaller)
  const desktop = [1300, 520], phone = [370, 640], side = [700, 360];
  for (const gap of [2, 8, 16]) for (const screen of [phone, side]) {
    const part = share(gap, screen) / share(gap, desktop);
    assert.ok(part > 0.85 && part < 1.18, `gap ${gap} on ${screen}: ${share(gap, screen)} and ${share(gap, desktop)}`);
  }
  for (const screen of [desktop, phone, side]) assert.equal(share(0, screen), 0);
});

test('at 0 every cell reaches the ones beside it, on every screen, filled or not', () => {
  for (const fill of [true, false]) for (const size of [[1300, 700], [370, 640], [700, 360]]) {
    const grid = cells(8, 8), t = drawn(grid, 8, 8, {fill, gapWidth: 0, gapHeight: 0}, size), sides = closeCells(t, grid, 8, 8);
    assert.deepEqual([...sides.get(0).touches].sort(), ['bottom', 'right'], `fill ${fill}, ${size}`);
    assert.deepEqual([...sides.get(27).touches].sort(), ['bottom', 'left', 'right', 'top']);
    near(cardOutline(t, grid[0]).width, t.columns[0]);
    near(cardOutline(t, grid[0]).height, t.rows[0]);
  }
});

test('one slider at 0: the cells touch on that side only', () => {
  const grid = cells(3, 3), t = drawn(grid, 3, 3, {gapWidth: 0, gapHeight: 8});
  assert.deepEqual([...closeCells(t, grid, 3, 3).get(4).touches].sort(), ['left', 'right']);
  const thin = closeCells(drawn(grid, 3, 3, {gapWidth: 2, gapHeight: 0}), grid, 3, 3).get(4);
  assert.deepEqual([...thin.close].sort(), ['bottom', 'left', 'right', 'top']);
  assert.deepEqual([...thin.touches].sort(), ['bottom', 'top']);
});

test('nothing touches at the usual gaps, and a square not used is beside nobody', () => {
  const grid = cells(2, 3, {1: {unused: true}});
  assert.equal(closeCells(drawn(grid, 2, 3, {}), grid, 2, 3).size, 0);
  const sides = closeCells(drawn(grid, 2, 3, {gapWidth: 0, gapHeight: 0}), grid, 2, 3);
  assert.deepEqual([...sides.get(0).touches], ['bottom']);
  assert.deepEqual([...sides.get(4).touches].sort(), ['left', 'right']);
});

test('a seat at the side sees the gaps turned with the board', () => {
  const board = {fill: true, gapWidth: 0, gapHeight: 16};
  assert.deepEqual(gapsOf(turnedBoard(board, 1)), {width: 16, height: 0});
  assert.deepEqual(gapsOf(turnedBoard(board, 3)), {width: 16, height: 0});
  assert.equal(turnedBoard(board, 2), board);
  assert.equal(turnedBoard(null, 1), null);
});

test('close rows have no line for names: a cell shows its name while it is empty', () => {
  const grid = cells(3, 4, {5: {label: 'Stock', topCard: {}, count: 3}, 6: {label: 'Market'}, 9: {label: 'Bottom', topCard: {}, count: 1}});
  assert.deepEqual(rowsWithNamesUnder(grid, 3, 4, 'always'), [false, true, true]);
  assert.deepEqual(rowsWithNamesUnder(grid, 3, 4, 'always', true), [false, false, false]);
  const slot = () => ({width: 90, height: 120});
  const usual = tableNames(grid, 3, 4, false, {slot}), close = tableNames(grid, 3, 4, false, {slot, noneUnder: () => true});
  assert.ok(usual.some(n => n.text === 'Stock'));
  assert.deepEqual(close.map(n => [n.text, n.place]).sort(), [['Bottom', 'below'], ['Market', 'inside']]); // (under the last row there is room)
});

test('Create with AI: gaps set on the Board page during the board step stay with the board', () => {
  const file = {width: 2, height: 1, startingPosition: 0, players: [{id: -1, role: 'Player 1', perspective: 1}],
    grid: {0: {label: 'Deck', visibility: 3}, 1: {label: 'Pile', visibility: 2}}};
  const was = madeFrom(file, 'The board');
  assert.ok(!('board' in boardFile(was)) && !('board' in boardOnly(was)));
  assert.ok(sameBoard(was, boardByHand(editedBoard({...file, board: {fill: true, gapWidth: 8}}, was), was, 'Your board')));

  const mine = boardByHand(editedBoard({...file, board: {fill: true, gapWidth: 0, gapHeight: 2}}, was), was, 'Your board');
  assert.ok(!sameBoard(was, mine));
  for (const now of [mine, accepted(mine), boardFile(mine), boardOnly(mine), boardAsAsked({board: boardFile(mine)}, mine)]) {
    assert.deepEqual(gapsOf(now.board), {width: 0, height: 2});
  }

  const tight = boardByHand(editedBoard({...file, board: {fill: true, gapWidth: 0, freeSpace: false}}, was), was, 'Your board');
  assert.ok(!sameBoard(boardByHand(editedBoard({...file, board: {fill: true, gapWidth: 0}}, was), was, 'Your board'), tight));
  for (const now of [tight, accepted(tight), boardFile(tight), boardOnly(tight)]) assert.equal(now.board.freeSpace, false);
});

// ---- The free space of a filled table (board.freeSpace)

/** A board drawn as text: a letter is a cell (the same letter again: merged), a dot a square not used. Capitals spread their cards. */
function board(...lines) {
  const cols = lines[0].length, found = new Map();
  lines.forEach((line, r) => [...line].forEach((of, c) => {
    if (of === '.') return found.set(`${r} ${c}`, {of, r, c, r2: r, c2: c});
    const cell = found.get(of) ?? {of, r, c, r2: r, c2: c};
    found.set(of, Object.assign(cell, {r2: Math.max(cell.r2, r), c2: Math.max(cell.c2, c)}));
  }));
  const grid = [...found.values()].map(({of, r, c, r2, c2}) => ({
    id: r * cols + c, name: of, area: {row: r + 1, col: c + 1, rows: r2 - r + 1, cols: c2 - c + 1},
    ...(of === '.' ? {unused: true} : of !== of.toLowerCase() ? {layout: 'fan', cards: []} : of === 's' ? {layout: 'scatter', cards: []} : {layout: null}),
  }));
  return {grid, rows: lines.length, cols, cell: name => grid.find(cell => cell.name === name)};
}

const SCREENS = [[1256, 640], [366, 640], [720, 300]];
/** Four hands round a middle of nine piles, the deck in a corner. */
const TABLE = ['dNNNNN.', 'W.....E', 'W.abc.E', 'W.fgh.E', 'W.ijk.E', 'W.....E', '.HHHHH.'];
const lines = side => side.map(together => together ? '|' : '.').join('');
const spaceOf = (b, under) => ({together: staysTogether(b.grid, b.rows, b.cols), gapUnder: under ?? Array(b.rows).fill(false)});
const used = (b, settings, size, under) => drawn(b.grid, b.rows, b.cols, settings, size, under, spaceOf(b, under));

test('cells whose cards can touch stay together, everything else may move apart', () => {
  const of = (...rows) => {
    const b = board(...rows), {cols, rows: down} = staysTogether(b.grid, b.rows, b.cols);
    return [lines(cols), lines(down)];
  };
  assert.deepEqual(of(...TABLE), ['..||..', '..||..']);
  assert.deepEqual(of('ab', 'cd'), ['|', '|']);
  assert.deepEqual(of('AB', 'cD'), ['.', '.']); // one of the two spreads its cards
  assert.deepEqual(of('a.b', 'CCC'), ['..', '.']); // a square not used lies between
  assert.deepEqual(of('AB', 'cd'), ['|', '.']); // one row is enough
  assert.deepEqual(of('sss', 'sss'), ['..', '.']); // inside one cell with nothing beside it
  // two merged cells that meet: the lines inside them stay closed too, else each would grow away from the other
  assert.deepEqual(of('aabb', 'aabb'), ['|||', '.']);
  assert.deepEqual(of('HHHHHH', 'WabbcE'), ['.|||.', '.']);
});

test('only the setup of the game counts: not the cards lying there, not whether a cell is shown now', () => {
  const b = board(...TABLE), was = staysTogether(b.grid, b.rows, b.cols);
  const played = b.grid.map(cell => ({...cell, hidden: cell.name === 'g', topCard: cell.name === 'a' ? {} : null, count: 3, cards: cell.cards && [{}, {}]}));
  assert.deepEqual(staysTogether(played, b.rows, b.cols), was);
});

test('with small gaps the hands are as wide as with the usual ones and the middle stands in the middle, close together', () => {
  const b = board(...TABLE);
  for (const size of SCREENS) for (const gap of [0, 2]) {
    const small = {gapWidth: gap, gapHeight: gap}, usual = used(b, {}, size), t = used(b, small, size), tight = used(b, {...small, freeSpace: false}, size);
    for (const hand of ['H', 'N']) assert.ok(cellRect(t, b.cell(hand).area).width > cellRect(usual, b.cell(hand).area).width - 0.05);
    assert.ok(t.cardHeight >= usual.cardHeight - 0.05 && t.cardHeight >= tight.cardHeight - 0.05);
    assert.ok(t.width <= Math.max(usual.width, tight.width) + 0.05 && t.height <= size[1] + 0.05);
    // the middle: as tight as without, and the same space on its two sides
    for (const line of [2, 3]) near(t.colGaps[line], tight.colGaps[line]);
    near(t.columns[3], tight.columns[3]);
    const half = side => side.reduce((a, x) => a + x, 0);
    near(half(t.columns.slice(0, 2)) + half(t.colGaps.slice(0, 2)), half(t.columns.slice(5)) + half(t.colGaps.slice(4)));
    near(half(t.rows.slice(0, 2)) + half(t.rowGaps.slice(0, 2)), half(t.rows.slice(5)) + half(t.rowGaps.slice(4)), 'rows');
  }
});

test('off, at the usual gaps, or without Fill the table every size is as it was', () => {
  const b = board(...TABLE), same = (a, z) => assert.deepEqual({...a, openUnder: 0, apart: 0}, {...z, openUnder: 0, apart: 0});
  for (const size of SCREENS) {
    for (const settings of [{gapWidth: 0, gapHeight: 0, freeSpace: false}, {}, {gapWidth: 16, gapHeight: 24}, {fill: false, gapWidth: 0, gapHeight: 0}]) {
      same(used(b, settings, size), drawn(b.grid, b.rows, b.cols, settings, size));
    }
  }
  const one = board('abc', 'def'); // nothing on it may open
  same(used(one, {gapWidth: 0, gapHeight: 0}), drawn(one.grid, 2, 3, {gapWidth: 0, gapHeight: 0}));
  assert.ok(usesFreeSpace({gapHeight: 7}) && !usesFreeSpace({gapHeight: 7, freeSpace: false}) && !usesFreeSpace(null));
});

test('sliding from the usual gap to 0 the board never jumps', () => {
  for (const b of [board(...TABLE), board('aabbC', 'aabbC'), board('HHHHHH', 'WabbcE'), board('a.b', 'CCC')]) for (const size of SCREENS) {
    const most = step => {
      let last = null, jump = 0;
      for (let gap = 8; gap > -step / 2; gap -= step) {
        const t = used(b, {gapWidth: Math.max(0, gap), gapHeight: Math.max(0, gap)}, size);
        const all = [...t.columns, ...t.rows, ...t.colGaps, ...t.rowGaps, t.cardHeight];
        if (last) jump = Math.max(jump, ...all.map((value, i) => Math.abs(value - last[i])));
        last = all;
      }
      return jump;
    };
    assert.ok(most(0.004) < most(0.02) / 3, `a jump of ${most(0.004)} px`); // five times smaller steps, about five times smaller changes
  }
});

test('where no two piles meet nothing comes closer, and the piles keep the size of the other cards', () => {
  const b = board('d.H', '...', 'e.G'), t = used(b, {gapWidth: 0, gapHeight: 0}), usual = used(b, {});
  assert.ok(t.apart && t.pileHeight === t.cardHeight);
  near(t.width, usual.width);
  assert.ok(!used(board(...TABLE), {gapWidth: 0, gapHeight: 0}).apart);
});

test('cells beside a line that opened are close to nobody there', () => {
  const b = board('HHHHHH', 'WabbcE', 'GGGGGG'), t = used(b, {gapWidth: 0, gapHeight: 0}), sides = closeCells(t, b.grid, b.rows, b.cols);
  assert.deepEqual([...sides.get(b.cell('W').id).close].sort(), ['bottom', 'top']); // (the height is used up: the rows stay close)
  assert.ok(!sides.get(b.cell('a').id)?.touches.has('left'));
  const field = board('ab', 'cd');
  assert.deepEqual([...closeCells(used(field, {gapWidth: 0, gapHeight: 0}), field.grid, 2, 2).get(0).touches].sort(), ['bottom', 'right']);
});

test('a line that opened far enough has room for the names of the row over it again', () => {
  const b = board('a.b', 'CCC', 'DDD'), under = [true, true, false], none = Array(3).fill(false);
  b.grid.forEach(cell => cell.label = cell.name);
  const at = size => boardTracks(3, 3, {fill: true, gapWidth: 0, gapHeight: 0}, none, ...size, trackContent(b.grid, 3, 3), spaceOf(b, under));
  const upright = at([366, 640]);
  assert.deepEqual(upright.openUnder, [true, true, false]);
  assert.ok(upright.rowGaps[0] >= 20);
  assert.deepEqual(at([1256, 300]).openUnder, none); // the height is used up already: no space to give
  const noneUnder = row => !upright.openUnder[row - 1];
  const held = b.grid.map(cell => ({...cell, topCard: {}, count: 2}));
  assert.ok(tableNames(held, 3, 3, false, {noneUnder}).some(name => name.text === 'C' && name.place !== 'inside'));
});

test('a board on its way glides with every line', () => {
  const b = board(...TABLE), from = used(b, {gapWidth: 0, gapHeight: 0, freeSpace: false}), to = used(b, {gapWidth: 0, gapHeight: 0});
  const half = tracksBetween(from, to, 0.5);
  half.colGaps.forEach((gap, i) => near(gap, (from.colGaps[i] + to.colGaps[i]) / 2));
  near(half.width, half.columns.reduce((a, x) => a + x, 0) + half.colGaps.reduce((a, x) => a + x, 0));
});

test('the checkbox in the file: only off is written, and a seat at the side has it too', () => {
  assert.equal(normalizeBoard({fill: true, freeSpace: true}), null);
  assert.deepEqual(normalizeBoard({gapWidth: 0, freeSpace: true}), {fill: true, biggerCards: null, bestHeld: null, gapWidth: 0});
  const tight = {fill: true, biggerCards: null, bestHeld: null, gapWidth: 0, freeSpace: false};
  assert.deepEqual(normalizeBoard({gapWidth: 0, freeSpace: false}), tight);
  assert.deepEqual(normalizeBoard({freeSpace: false}), {fill: true, biggerCards: null, bestHeld: null, freeSpace: false});
  assert.equal(turnedBoard(tight, 1).freeSpace, false);
});

test('a hand on a single square lies as its player holds it: upright at the top and the bottom of the table, sideways only at its sides', () => {
  const across = (row, col, more = {}, [rows, cols] = [3, 3]) => liesAcross({row, col, rows: 1, cols: 1, ...more}, rows, cols);
  assert.deepEqual([across(3, 3), across(1, 3), across(3, 2), across(2, 2), across(3, 1)], [true, true, true, true, true]);
  assert.deepEqual([across(2, 1), across(2, 3), across(3, 5, {}, [5, 5]), across(2, 5, {}, [5, 5])], [false, false, false, false]);
  // Several squares have a long side: that decides, wherever they are
  assert.deepEqual([across(2, 1, {cols: 3}), across(1, 1, {rows: 3}), across(3, 1, {rows: 2}, [5, 5])], [true, false, false]);
});

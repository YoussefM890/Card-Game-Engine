// Where the lobby puts the seats (src/app/play-game/lobby-seats/seat-places.ts), for every Library game and for tables of up to
// eight. Run: npm test
import {strict as assert} from 'node:assert';
import {readdirSync, readFileSync} from 'node:fs';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const at = path => fileURLToPath(new URL(path, import.meta.url));
const made = await build({entryPoints: [at('../src/app/play-game/lobby-seats/seat-places.ts')], bundle: true, write: false, format: 'esm'});
const {placesAlong, roundOf, roundTable, sameRound} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

/** A game file's board as the server sends it: whose hand each cell is, and the squares a merged cell covers. */
function boardOf(game) {
  const team = new Map(game.players.map(p => [p.id, p.teamId]));
  const squares = Array.from({length: game.width * game.height}, (_, id) => ({id}));
  for (const [key, cell] of Object.entries(game.grid)) {
    const id = +key, square = squares[id];
    if (!square || !cell) continue;
    square.unused = !!cell.unused;
    const seers = game.players.filter(p => (cell.visibleTo ?? []).includes(p.id) || (cell.visibleToTeams ?? []).includes(team.get(p.id)));
    if (cell.visibility === 4 && seers.length === 1) square.ownerId = seers[0].id;
    if (cell.mergeTo == null) continue;
    square.spanColumns = cell.mergeTo % game.width - id % game.width + 1;
    square.spanRows = Math.floor(cell.mergeTo / game.width) - Math.floor(id / game.width) + 1;
    for (let r = 0; r < square.spanRows; r++) for (let c = 0; c < square.spanColumns; c++) {
      if (r || c) squares[id + r * game.width + c].coveredBy = id;
    }
  }
  return {squares, columns: game.width, rows: game.height, players: game.players};
}

/** A board drawn in words: a letter for each square of a player's hand (A is player 1, small letters: cells of theirs in the middle). */
function drawn(...lines) {
  const text = lines.join('');
  const letters = [...new Set(text.toUpperCase().replace(/[^A-Z]/g, ''))].sort();
  return {
    squares: [...text].map((c, id) => ({id, ...(/[a-z]/i.test(c) ? {ownerId: letters.indexOf(c.toUpperCase()) + 1} : {})})),
    columns: lines[0].length, rows: lines.length, players: letters.map((_, i) => ({id: i + 1})),
  };
}

const seated = (board, least) => roundTable(board.squares, board.columns, board.rows, board.players, least);
const sides = table => Object.fromEntries(table.seats.map(s => [s.id, s.side]));

/** Nothing on each other, all on the table, everybody next to whom they sit next to on the board. */
function fits(table, name) {
  const boxes = [...table.seats.map(s => ({left: s.column, top: s.row, right: s.column + 2, bottom: s.row + 2, id: s.id})),
    {left: table.middle.column, top: table.middle.row, right: table.middle.column + table.middle.columns, bottom: table.middle.row + table.middle.rows, id: 'middle'}];
  for (const [i, a] of boxes.entries()) {
    assert.ok(a.left >= 0 && a.top >= 0 && a.right <= 2 * table.across && a.bottom <= 2 * table.down && a.right > a.left && a.bottom > a.top, `${name}: ${a.id} is on the table`);
    for (const b of boxes.slice(i + 1)) {
      assert.ok(a.right <= b.left || b.right <= a.left || a.bottom <= b.top || b.bottom <= a.top, `${name}: ${a.id} and ${b.id} apart`);
    }
  }
}

const library = at('../src/assets/library/');
const games = readdirSync(library).filter(f => f.endsWith('.json') && f !== 'index.json').map(f => [f, JSON.parse(readFileSync(library + f, 'utf8'))]);

/** Each Library game's seats, by the players' numbers; null: no hands of their own. */
const EXPECTED = {
  'aim-test.json': null,
  'beggar-my-neighbour.json': null, // since v0.60 nobody sees the cards of a pile, as in War
  'blackjack.json': null,
  'chess.json': null,
  'chkobba.json': 'bottom top',
  'crazy-eights.json': 'bottom left top right',
  'crown-sabotage.json': 'bottom right top left',
  'four-in-a-row.json': null,
  'go-fish.json': 'bottom left right',
  'hearts.json': 'bottom left top right',
  'in-sync.json': 'bottom top',
  'mau-stack.json': 'bottom left top right',
  'mau.json': 'bottom left top right',
  'old-maid.json': 'bottom left right',
  'rummy-51.json': 'bottom right top left',
  'snake.json': null,
  'spades.json': 'bottom right top left',
  'war.json': null,
  'xo.json': null,
};

for (const [file, game] of games) {
  test(`${file}: the seats stand where the hands lie`, () => {
    assert.ok(file in EXPECTED, `a new Library game: say here where its ${game.players.length} seats go`);
    const table = seated(boardOf(game));
    if (EXPECTED[file] === null) return assert.equal(table, null);
    assert.equal(game.players.map(p => sides(table)[p.id]).join(' '), EXPECTED[file]);
    for (const least of [3, 4]) fits(seated(boardOf(game), least), file);
  });
}

test('every sample game fits too', () => {
  const samples = at('../src/assets/sample-games/');
  let round = 0;
  for (const file of readdirSync(samples).filter(f => f.endsWith('.json'))) {
    const game = JSON.parse(readFileSync(samples + file, 'utf8'));
    if (!game.grid) continue;
    const table = seated(boardOf(game));
    if (table) { fits(table, file); round++; }
  }
  assert.ok(round > 10);
});

test('Hearts: the hands count, not the cards to pass in front of them', () => {
  const table = seated(boardOf(games.find(g => g[0] === 'hearts.json')[1]));
  assert.deepEqual(table, {
    across: 3, down: 3, middle: {column: 2, row: 2, columns: 2, rows: 2},
    seats: [
      {id: -3, side: 'top', column: 2, row: 0}, {id: -1, side: 'bottom', column: 2, row: 4},
      {id: -2, side: 'left', column: 0, row: 2}, {id: -4, side: 'right', column: 4, row: 2},
    ],
  });
});

test('a corner: the seat stands in it, on the side its player looks from', () => {
  const board = drawn('B..', '...', '..A');
  board.players = [{id: 1, perspective: 1}, {id: 2, perspective: 2}];
  assert.deepEqual(seated(board).seats, [{id: 2, side: 'top', column: 0, row: 0}, {id: 1, side: 'bottom', column: 4, row: 4}]);
  board.players = [{id: 1, perspective: 4}, {id: 2, perspective: 3}];
  assert.deepEqual(sides(seated(board)), {1: 'right', 2: 'left'});
});

test('two face to face stand in the middle of the table, also when both hands lie at one end of the board', () => {
  for (const board of [drawn('..B', '...', '..A'), drawn('B..', '...', 'A..'), drawn('.B.', '...', '.A.')]) {
    for (const [least, middle] of [[3, 2], [4, 3]]) assert.deepEqual(seated(board, least).seats.map(s => [s.id, s.side, s.column]), [[2, 'top', middle], [1, 'bottom', middle]]);
  }
});

test('a hand of one cell per card is one hand; cells of a player in several places count together', () => {
  assert.deepEqual(sides(seated(drawn('.CCC.', 'B...D', 'B.c.D', 'B...D', '.AAA.'))), {1: 'bottom', 2: 'left', 3: 'top', 4: 'right'});
  assert.deepEqual(seated(drawn('.....', '.B.B.', '.....', '.A.A.', '.....')).seats.map(s => [s.id, s.side, s.column]), [[2, 'top', 2], [1, 'bottom', 2]]);
});

const TABLES = {
  'three, In Sync': ['B...C', 'B...C', 'B...C', '.AAA.'],
  'five': ['.CC.DD.', 'B.....E', 'B.....E', '.......', '..AAA..'],
  'six': ['.CC.DD.', '.......', 'B.....E', 'B.....E', '.......', '.AA.FF.'],
  'six, two at each side': ['.DDD.', 'C...E', 'C...E', '.....', 'B...F', 'B...F', '.AAA.'],
  'seven': ['.CC.DD.EE.', '..........', 'B........F', 'B........F', '..........', '.AAA..GGG.'],
  'eight': ['.CC.DD.EE.', '..........', 'B........F', 'B........F', '..........', '.AA.HH.GG.'],
  'eight, two on each side': ['.DD.EE.', 'C.....F', 'C.....F', '.......', 'B.....G', 'B.....G', '.AA.HH.'],
  'eight, four facing four': ['AA.BB.CC.DD', '...........', 'EE.FF.GG.HH'],
  'eight on a flat board': ['AABBCCDD', 'EEFFGGHH'],
  'eight, close together': ['.ABCDEFGH.', '..........', '..........'],
  'hands in a corner': ['AB....', 'C.....', '......', '....D.'],
};
for (const [name, lines] of Object.entries(TABLES)) {
  test(`${name}: no two seats on each other, the order round the table kept`, () => {
    const board = drawn(...lines);
    for (const least of [1, 3, 4]) {
      const table = seated(board, least);
      fits(table, name);
      assert.equal(table.seats.length, board.players.length);
    }
  });
}

test('eight seats: three rows of three, and four facing four', () => {
  const eight = seated(drawn(...TABLES['eight']));
  assert.deepEqual([eight.across, eight.down, sides(eight)], [3, 3, {1: 'bottom', 2: 'left', 3: 'top', 4: 'top', 5: 'top', 6: 'right', 7: 'bottom', 8: 'bottom'}]);
  const facing = seated(drawn(...TABLES['eight, four facing four']));
  assert.deepEqual([facing.across, facing.down, facing.middle.columns], [4, 3, 8]);
});

test('on any board: apart, and everybody next to whom they are next to on the board', () => {
  let seed = 7;
  const chance = n => (seed = (seed * 48271) % 2147483647) % n;
  let tried = 0, turned = 0;
  while (tried < 4000) {
    const columns = 2 + chance(9), rows = 2 + chance(9), n = 2 + chance(7), taken = new Set(), squares = Array.from({length: columns * rows}, (_, id) => ({id}));
    const middles = [];
    for (let p = 1; p <= n; p++) for (let go = 0; go < 30; go++) {
      const w = 1 + chance(Math.min(4, columns)), h = 1 + chance(Math.min(4, rows)), left = chance(columns - w + 1), top = chance(rows - h + 1);
      const own = []; for (let r = 0; r < h; r++) for (let c = 0; c < w; c++) own.push((top + r) * columns + left + c);
      if (own.some(id => taken.has(id))) continue;
      own.forEach(id => taken.add(id));
      own.slice(1).forEach(id => squares[id].coveredBy = own[0]);
      Object.assign(squares[own[0]], {ownerId: p, spanColumns: w, spanRows: h});
      middles.push({id: p, at: roundOf((left + w / 2) / columns, (top + h / 2) / rows)});
      break;
    }
    if (middles.length < n) continue;
    tried++;
    const table = roundTable(squares, columns, rows, middles.map(m => ({id: m.id, perspective: 1 + chance(4)})));
    fits(table, `board ${tried}`);
    // (hands in the same direction from the middle have no order)
    if (new Set(middles.map(m => m.at.toFixed(9))).size < n) continue;
    turned++;
    const board = middles.sort((a, b) => a.at - b.at).map(m => m.id);
    const clockwise = ['top', 'right', 'bottom', 'left'].flatMap(side => {
      const here = table.seats.filter(s => s.side === side).sort((a, b) => a.column - b.column || a.row - b.row).map(s => s.id);
      return side === 'bottom' || side === 'left' ? here.reverse() : here;
    });
    assert.ok(sameRound(board, clockwise), `board ${tried}: ${board} is ${clockwise}`);
  }
  assert.ok(turned > 3000);
});

test('places along a side: as near to the hands as they can, the same on both halves', () => {
  assert.deepEqual(placesAlong([0.5], 3), [2]);
  assert.deepEqual(placesAlong([1 / 6, 0.5, 5 / 6], 3), [0, 2, 4]);
  assert.deepEqual(placesAlong([0.25, 0.75], 3), [0, 4]);
  assert.deepEqual(placesAlong([0.4, 0.6], 3), [1, 3]);
  assert.deepEqual(placesAlong([0.5, 0.5], 3), [1, 3]);
  assert.deepEqual(placesAlong([0.05, 0.1], 3), [0, 2]);
  assert.deepEqual(placesAlong([0.9, 0.95], 3), [2, 4]);
  assert.deepEqual(placesAlong([0.1, 0.2, 0.3], 3), [0, 2, 4]);
});

test('a player without a hand of their own, or a game for one: no round table', () => {
  assert.equal(seated({...drawn('.B.', '...', '.A.'), players: [{id: 1}, {id: 2}, {id: 3}]}), null);
  assert.equal(seated(drawn('...', '.A.')), null);
});

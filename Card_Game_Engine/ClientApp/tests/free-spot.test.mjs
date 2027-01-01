// Where a panel first lies on the table: inside its rim and its round corners, on no cell and no button. Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const made = await build({entryPoints: [fileURLToPath(new URL('../src/app/play-game/table-panels/free-spot.ts', import.meta.url))], bundle: true, write: false, format: 'esm'});
const {freeSpot} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

const table = {w: 1556, h: 728, round: 120}, panel = {w: 166, h: 80};
const cell = (left, top) => ({left, top, right: left + 168, bottom: top + 224});
const covers = (at, box, size = panel) => at.left < box.right && at.left + size.w > box.left && at.top < box.bottom && at.top + size.h > box.top;

test('in the corner it lies inside the round of the table, not over its rim', () => {
  for (const wish of [{left: 0, top: 0}, {left: table.w - panel.w, top: 0}, {left: 0, top: table.h - panel.h}, {left: table.w - panel.w, top: table.h - panel.h}]) {
    const at = freeSpot(table, panel, wish, []);
    assert.ok(Math.hypot(at.left - wish.left, at.top - wish.top) < 100, 'near to where it was meant to be');
    for (const [x, y] of [[at.left, at.top], [at.left + panel.w, at.top], [at.left, at.top + panel.h], [at.left + panel.w, at.top + panel.h]]) {
      assert.ok(x >= 16 && y >= 16 && x <= table.w - 16 && y <= table.h - 16);
      const [dx, dy] = [Math.max(table.round - x, x - (table.w - table.round), 0), Math.max(table.round - y, y - (table.h - table.round), 0)];
      assert.ok(!dx || !dy || Math.hypot(dx, dy) < table.round - 16, `${x}, ${y}`);
    }
  }
});

test('it goes beside the cells and the buttons', () => {
  const taken = [cell(20, 40), cell(384, 90), {left: 1472, top: 6, right: 1550, bottom: 42}], at = freeSpot(table, panel, {left: 0, top: 0}, taken);
  for (const box of taken) assert.ok(!covers(at, box));
  assert.deepEqual(freeSpot(table, panel, {left: 700, top: 500}, taken), {left: 702, top: 498}, 'where nothing lies it stays');
});

test('no room at all: it says so', () => {
  assert.equal(freeSpot(table, panel, {left: 0, top: 0}, [{left: 0, top: 0, right: table.w, bottom: table.h}]), null);
  assert.equal(freeSpot({w: 120, h: 60, round: 20}, panel, {left: 0, top: 0}, []), null);
});

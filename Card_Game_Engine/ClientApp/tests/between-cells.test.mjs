// What stands in the middle of the table (a clock) covers no card when there is room for it between the rows (v0.63).
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const made = await build({entryPoints: [fileURLToPath(new URL('../src/app/shared/table-value/between-cells.ts', import.meta.url))], bundle: true, write: false, format: 'esm'});
const {betweenCells} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
const cell = (top, bottom) => ({top, bottom}), rows = [cell(100, 300), cell(700, 900)];

test('between two rows it moves only as far as it must to cover no card', () => {
  // (High Card with three cards: the lower row is the higher one, so the middle of the board is not the middle between them)
  const at = betweenCells(357, 111, [cell(182, 278), cell(396, 491)]);
  assert.ok(at - 111 / 2 >= 278 && at + 111 / 2 <= 396, String(at));
  assert.deepEqual([400, 500, 620].map(middle => betweenCells(middle, 100, rows)), [400, 500, 620], 'there is room around it');
  assert.deepEqual([320, 690].map(middle => betweenCells(middle, 100, rows)), [357, 643], 'with the room it needs to pulse');
});

test('where it does not fit, or a cell lies in the middle, it stays there', () => {
  assert.equal(betweenCells(357, 150, [cell(182, 278), cell(396, 491)]), 357);
  assert.equal(betweenCells(300, 50, [cell(100, 200), cell(250, 350), cell(400, 500)]), 300);
  assert.equal(betweenCells(300, 50, []), 300);
});

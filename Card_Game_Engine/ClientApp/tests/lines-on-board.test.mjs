// The board beside Move permissions: which cells a line lights up, and that the tutorial still finds the cells of the big board.
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const app = join(dirname(fileURLToPath(import.meta.url)), '../src/app');
const code = `import '@angular/compiler'; export {listLights} from './shared/functions/formula-cells.ts'; export {placeOf, placeSelector, wholeSelector} from './shared/places/places.ts';
export {EditPermissionsComponent} from './create-game/edit-permissions/edit-permissions.component.ts';`;
const bundle = await build({stdin: {contents: code, resolveDir: app, loader: 'ts'}, bundle: true, write: false, format: 'esm', loader: {'.html': 'text', '.scss': 'text'},
  tsconfigRaw: {compilerOptions: {experimentalDecorators: true}}});
const {listLights, placeOf, placeSelector, wholeSelector, EditPermissionsComponent} =
  await import('data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64'));

const cell = name => ({name, type: 'cell'});
const tables = [{name: 'Seats', columns: [cell('Hand'), cell('Spot')], rows: [{Hand: 1, Spot: 17}, {Hand: 43, Spot: 31}]}];
const lit = (cells, each = null) => [...listLights(cells, tables, each).cells].sort((a, b) => a - b);

test('a line lights the cells picked and the cells its formulas read', () => {
  assert.deepEqual(lit([8, 9]), [8, 9]);
  assert.deepEqual(lit(['row.Hand'], 'Seats'), [1, 43]);
  assert.deepEqual(lit([8, 'tables.Seats.Spot', 'cell(13)']), [8, 13, 17, 31]);
  assert.deepEqual(lit([]), []);
  assert.equal(listLights(['row.Hand'], tables, 'Seats').columns.size, 1, 'the column of the table too');
});

test('the line under the mouse lights up, else the one written in; a line for any cell lights every cell in use', () => {
  const hand = {cells: [1]}, any = {cells: []}, shown = [];
  const page = Object.assign(Object.create(EditPermissionsComponent.prototype), {settings: {entries: [hand, any]}, data: {width: 3, height: 2, unusedCells: [4], tables},
    boardLights: {show: (_, cells) => shown.push([...cells]), hide: () => shown.push('none')}, followed: {letGo() {}}, pointed: null, writtenIn: null});
  page.writeIn(hand);
  page.point(any);
  page.point(null);
  page.writeIn(null);
  assert.deepEqual(shown.splice(0), [[1], [0, 1, 2, 3, 5], [1], 'none']);
  page.point(hand);
  page.settings.entries = [any];
  page.light();
  assert.deepEqual(shown, [[1], 'none'], 'a deleted line');
});

test('a cell of the board is never one of the small board beside', () => {
  assert.match(placeSelector('board.cell:24'), /:not\(app-rules-board \*\)$/);
});

test('each page has a side panel of its own to hand out, and the button that opens it', () => {
  const page = readFileSync(join(app, 'create-game/create-game.component.html'), 'utf8');
  assert.equal(page.split('<app-rules-board').length, 2, 'one panel, not a copy');
  for (const [id, beside] of [['rules.panel', 'rules'], ['permissions.panel', 'permissions']]) {
    assert.ok(wholeSelector(placeOf(id)).includes(`app-rules-board[data-beside="${beside}"]`), id);
    assert.ok(page.includes(`data-place="${id}"`), id);
  }
});

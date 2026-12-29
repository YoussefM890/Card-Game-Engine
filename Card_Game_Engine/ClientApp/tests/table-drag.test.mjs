// Dragging a card (src/app/play-game/namespace/table-drag.ts) over squares that touch, and when the game takes the card
// out of the hand meanwhile. A page of three squares side by side, without a browser. Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const at = path => fileURLToPath(new URL(path, import.meta.url));
const made = await build({entryPoints: [at('../src/app/play-game/namespace/table-drag.ts')], bundle: true, write: false, format: 'esm'});
const {TableDrag} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

/** Three squares of 40 x 40 that touch, a card in the first. */
function table() {
  const listeners = {}, told = [];
  const listen = (type, act) => (listeners[type] ??= []).push(act);
  const cells = [0, 1, 2].map(id => {
    const names = new Set();
    const cell = {
      dataset: {cellId: `${id}`}, names,
      classList: {add: name => names.add(name), remove: (...all) => all.forEach(name => names.delete(name))},
      getBoundingClientRect: () => ({left: id * 40, right: id * 40 + 40, top: 0, bottom: 40, width: 40, height: 40}),
      querySelector: () => null,
      closest: what => what === '[data-cell-id]' ? cell : what === 'app-card' && id === 0 ? cell : null,
    };
    return cell;
  });
  globalThis.window = {addEventListener: listen};
  globalThis.document = {addEventListener: listen, elementsFromPoint: x => cells.filter((_, id) => x >= id * 40 && x < id * 40 + 40)};
  const board = {contains: () => true, querySelector: what => cells[+what.match(/\d+/)[0]]};
  const card = {gone: false, held: false, spot: () => ({width: 40, height: 40}), follow: () => undefined};
  const drag = new TableDrag({
    board: () => board, ordersItself: () => false, take: () => card, placeAt: () => 0, closeUp: () => undefined,
    targets: () => [1, 2].map(cell => ({cell, index: null, shown: true, places: false})),
    drop: target => told.push(`drop ${target.cell}`), dropNowhere: () => told.push('nowhere'), taken: () => told.push('taken'),
  });
  const point = (type, x, pointerType = 'touch') => listeners[type].forEach(act => act({pointerId: 1, button: 0, isPrimary: true, pointerType, clientX: x, clientY: 20, target: cells[0]}));
  return {card, drag, told, point, press: key => listeners.keydown.forEach(act => act({key})), over: () => cells.flatMap((cell, id) => cell.names.has('drop-over') ? [id] : [])};
}

test('between two squares that touch, the one under the finger or the mouse is lit and gets the card', () => {
  for (const pointer of ['touch', 'mouse']) {
    const t = table();
    t.point('pointerdown', 20, pointer);
    t.point('pointermove', 41, pointer);
    assert.deepEqual(t.over(), [1]);
    t.point('pointermove', 79, pointer);
    assert.deepEqual(t.over(), [1]);
    t.point('pointermove', 80, pointer);
    assert.deepEqual(t.over(), [2]);
    t.point('pointerup', 80, pointer);
    assert.deepEqual(t.told, ['drop 2']);
    assert.deepEqual(t.over(), []);
  }
});

test('a card the game takes out of the hand is told once, however the drag ends, and dropped nowhere', () => {
  for (const end of [t => t.point('pointermove', 60), t => t.point('pointerup', 60), t => t.press('Escape')]) {
    const t = table();
    t.point('pointerdown', 20);
    t.point('pointermove', 50);
    t.card.gone = true;
    end(t);
    t.point('pointerup', 60);
    assert.deepEqual(t.told, ['taken']);
    assert.equal(t.drag.holding, false);
  }
});

test('a drag that is stopped puts the card back where it lies', () => {
  const t = table();
  t.point('pointerdown', 20);
  t.point('pointermove', 50);
  t.press('Escape');
  assert.deepEqual(t.told, ['nowhere']);
});

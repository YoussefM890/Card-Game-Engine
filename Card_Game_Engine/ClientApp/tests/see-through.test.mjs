// v0.61: a card with nothing behind it on a pile shows the card under it (shared/card-moves/pile.ts): which cards of a cell are
// on the table, how high the pile under them looks, and when a cell looks empty. Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const load = async path => {
  const made = await build({entryPoints: [fileURLToPath(new URL(path, import.meta.url))], bundle: true, write: false, format: 'esm', external: ['@angular/core']});
  return import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
};
const {cardsOnTable, edgeOf, pileEdge} = await load('../src/app/shared/card-moves/pile.ts');
const [rook, square, low] = ['Rook', 'E4', 'Below'].map((name, i) => ({id: i + 1, name}));

test('the cards of a cell that are seen, from the top down', () => {
  assert.deepEqual(cardsOnTable({topCard: rook, under: [square], count: 5}), [rook, square]);
  assert.deepEqual(cardsOnTable({topCard: rook, count: 5}), [rook]);
  assert.deepEqual(cardsOnTable({topCard: rook, cards: [rook, square, low], count: 3}), [rook, square, low]);
  assert.deepEqual(cardsOnTable({topCard: null, count: 0}), []);
  assert.deepEqual(cardsOnTable(undefined), []);
});

test('a pile is as high as the cards nobody sees under the lowest one that is seen', () => {
  assert.equal(edgeOf({topCard: rook, under: [square], count: 2}), 0); // a piece on its square: no pile
  assert.equal(edgeOf({topCard: rook, under: [square], count: 31}), pileEdge(30));
  assert.equal(edgeOf({topCard: rook, count: 30}), pileEdge(30));
  assert.equal(edgeOf({topCard: rook}), 0);
});

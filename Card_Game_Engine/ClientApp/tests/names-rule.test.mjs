// One name, one thing: which names the builder calls taken (src/app/shared/functions/names-rule.ts), as the engine's OneName.Clash. Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const made = await build({entryPoints: [fileURLToPath(new URL('../src/app/shared/functions/names-rule.ts', import.meta.url))], bundle: true, write: false, format: 'esm'});
const {nameTakenBy} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
const game = {
  cardColumns: {rank: {name: 'Kind'}, suit: {name: 'Group'}},
  variables: [{name: 'Went', scope: 3}, {name: 'Score', scope: 1}, {name: 'Phase', scope: 0}],
  tables: [{name: 'Pieces', key: 'Pile', columns: [{name: 'Pile'}, {name: 'Kind'}, {name: 'Went'}, {name: 'Score'}, {name: 'Phase'}]}],
  functions: [{name: 'Group'}],
};

test('a card\'s own Rank, Suit or Color may have a table column\'s name, from both sides, as every variable may', () => {
  assert.equal(nameTakenBy(game, 'Kind', '/cardColumns/rank'), null);
  assert.equal(nameTakenBy(game, 'Kind', '/tables/0/columns/1'), null);
  assert.equal(nameTakenBy(game, 'Went', '/variables/0'), null);
  assert.equal(nameTakenBy(game, 'Phase', '/variables/2'), null);
});

test('it may not have the name of a variable, a table or a function, and what is read after a player not that of a keyed table\'s column', () => {
  assert.equal(nameTakenBy(game, 'Group', '/cardColumns/suit'), 'the function Group');
  assert.equal(nameTakenBy(game, 'Pieces', '/cardColumns/rank'), 'the table Pieces');
  assert.equal(nameTakenBy(game, 'Went', '/cardColumns/rank'), 'the card variable Went');
  assert.equal(nameTakenBy(game, 'Kind', '/variables/-', 3), 'the card\'s own Kind');
  assert.equal(nameTakenBy(game, 'Score', '/variables/1'), 'the column Score of Pieces');
});

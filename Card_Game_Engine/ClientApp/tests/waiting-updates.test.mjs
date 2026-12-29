// v0.61: which tables a slow phone leaves out when they come faster than it draws (src/app/play-game/namespace/waiting-updates.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const made = await build({entryPoints: [fileURLToPath(new URL('../src/app/play-game/namespace/waiting-updates.ts', import.meta.url))], bundle: true, write: false, format: 'esm'});
const {isStill, outdated, takesNoTime} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

const table = {started: true, ended: false, motions: [], steps: []};
const step = (cells, values) => ({step: 1, cells, values});
const moves = {...table, motions: [{step: 1}]};

test('an update is still when nothing in it plays', () => {
  assert.deepEqual([table, {started: true}, {...table, steps: [step([1])]}, {...table, steps: [step([1]), step([])]}].map(isStill), [true, true, true, true]);
  assert.deepEqual([moves, {...table, steps: [step([1]), step([2])]}, {...table, steps: [step([1], 400)]}].map(isStill), [false, false, false]);
});

test('a value that counts while nobody waits, and cards put in order as the maker chose, are something to see', () => {
  const counts = {...table, steps: [{step: 1, cells: [1], valuesChange: true}]}, sorts = (more, sounds) => ({...table, appearance: {sounds}, steps: [{step: 1, cells: [1], sorted: true, ...more}]});
  assert.equal(isStill(counts), false);
  assert.deepEqual([sorts(), sorts({}, {'card.place': 'coin'})].map(isStill), [true, true], 'a game that says nothing: the cell slides its cards by itself');
  assert.deepEqual([sorts({sorting: 4}), sorts({sorting: 2}), sorts({sortSound: 'coin'}), sorts({}, {'card.sort': 'coin'})].map(isStill), [false, false, false, false]);
  assert.deepEqual([[table, counts, table], [counts, table]].map(outdated), [0, 0]);
});

test('only the newest of several still ones is drawn', () => {
  assert.deepEqual([[], [table], [table, table], [table, table, table]].map(outdated), [0, 0, 1, 2]);
});

test('what plays is shown from the table it starts from, and nothing after it is left out before it played', () => {
  assert.deepEqual([[moves, table], [table, moves], [table, table, moves, table, table]].map(outdated), [0, 0, 1]);
});

test('a start, an end and a refused tap are shown', () => {
  const lobby = {...table, started: false}, over = {...table, ended: true}, refused = {...table, picking: {refused: {cell: 1, index: 0}}};
  assert.deepEqual([[lobby, table], [table, over], [over, table], [refused, table], [table, refused, table]].map(outdated), [0, 0, 0, 0, 1]);
  assert.equal(outdated([{started: true}, table]), 1); // (left out and false are the same)
});

test('cards that are there at once take no time, so a late phone draws several such steps as one', () => {
  const runs = (...animations) => ({...table, motions: animations.map(animation => ({kind: 0, step: 1, from: 1, to: 2, animation})), steps: [step([1, 2])]});
  assert.deepEqual([runs(4), runs(3), runs(6), runs(6, 4), table].map(takesNoTime), [true, true, true, true, true]);
  assert.deepEqual([runs(0), runs(1), runs(6, 2), {...runs(6), steps: [step([1, 2], 400)]}, {...table, motions: [{kind: 3, step: 1, animation: 6}]}].map(takesNoTime), [false, false, false, false, false]);
  assert.equal(isStill(runs(6)), false, 'there is something to watch');
  assert.deepEqual([[runs(6), runs(6), runs(6)], [runs(6), table, runs(4)], [runs(6), runs(1), runs(6)]].map(outdated), [2, 2, 0]);
});

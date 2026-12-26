// What a clock on the table shows between two messages of the server (src/app/shared/table-value/timers.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const made = await build({entryPoints: [fileURLToPath(new URL('../src/app/shared/table-value/timers.ts', import.meta.url))], bundle: true, write: false, format: 'esm'});
const {heldAt, leftOf} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

const clock = {id: 1, player: null, left: 30000, length: 30000, runs: true, startsIn: 2000, forMe: true};

test('it counts on by itself once the cards lie still, never below 0', () => {
  assert.deepEqual([0, 2000, 5000, 99000].map(now => leftOf(clock, 0, now)), [30000, 30000, 27000, 0]);
});

test('paused, or while the time stands, it says the same', () => {
  assert.equal(leftOf({...clock, runs: false}, 0, 9000), 30000);
  assert.equal(leftOf({...clock, startsIn: null}, 0, 9000), 30000);
});

test('held while something plays it stands where it was, and one that stood stays pale', () => {
  const held = heldAt(clock, 0, 5000);
  assert.deepEqual([5000, 60000].map(now => leftOf(held, 5000, now)), [27000, 27000]);
  assert.notEqual(held.startsIn, null);
  assert.equal(heldAt({...clock, startsIn: null}, 0, 5000).startsIn, null);
  // held twice (a second update waited in the queue): still there
  assert.equal(leftOf(heldAt(held, 5000, 8000), 8000, 20000), 27000);
});

// Taps and keys made while cards still move (src/app/play-game/namespace/early-input.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const at = path => fileURLToPath(new URL(path, import.meta.url));
const made = await build({entryPoints: [at('../src/app/play-game/namespace/early-input.ts')], bundle: true, write: false, format: 'esm'});
const {EarlyInput} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
const told = things => things.map(thing => thing.key ?? `card ${thing.tap}`);

test('taps and keys count in the order they were made', () => {
  const early = new EarlyInput();
  early.add({at: 100, tap: 7});
  early.add({at: 200, key: 'Enter'});
  early.add({at: 300, tap: 8});
  early.add({at: 400, key: 'Space'});
  assert.deepEqual(told(early.take(500)), ['card 7', 'Enter', 'card 8', 'Space']);
});

test('a tap whose finger came down before a key was pressed counts from when it was let go', () => {
  const early = new EarlyInput();
  early.add({at: 250, key: 'Left'});
  early.add({at: 200, tap: 7}); // (told a moment later than it happened)
  assert.deepEqual(told(early.take(300)), ['card 7', 'Left']);
});

test('what was done long before the cards lay is over, and nothing counts twice', () => {
  const early = new EarlyInput();
  early.add({at: 0, tap: 7});
  early.add({at: 900, key: 'Enter'});
  assert.equal(early.hasTap, true);
  assert.deepEqual(told(early.take(1000)), ['Enter']);
  assert.equal(early.hasTap, false);
  assert.deepEqual(early.take(1000), []);
});

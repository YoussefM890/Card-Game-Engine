// The keys of player actions (v0.62) in a game file: read, saved and read again (src/app/create-game/import-rules/game-json.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const here = path => fileURLToPath(new URL('../src/app/' + path, import.meta.url));
const made = await build({
  stdin: {
    contents: `import '@angular/compiler';
      export {FormBuilder} from '@angular/forms';
      export {gameAsBuilt, parseGameJson} from '${here('create-game/import-rules/game-json.ts').replaceAll('\\', '/')}';`,
    resolveDir: fileURLToPath(new URL('..', import.meta.url)),
  },
  bundle: true, write: false, format: 'esm', tsconfigRaw: {compilerOptions: {experimentalDecorators: true}},
});
const {FormBuilder, gameAsBuilt, parseGameJson} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

/** The action as the builder has it after a file with it was opened. */
const opened = action => gameAsBuilt(new FormBuilder(), parseGameJson(JSON.stringify({
  name: 'Keys', width: 3, height: 1, grid: {}, rules: [], players: [{id: -1, role: 'South'}], startingDeck: [],
  variables: [{id: 1, name: 'Picked', type: 5, scope: 0}],
  manualTriggers: [{id: -1, name: 'Turn', visibleTo: [-1], startsWith: 1, picks: [{variable: 1, from: [0, 1]}], ...action}],
}))).manualTriggers[0];

test('the keys of an action are the same after a file is opened and saved, again and again', () => {
  const written = {keys: [{key: 'Up', taps: [1, 'me.Hand']}, {key: 'Space'}, {key: '{row.Key}', taps: ['row.Spot']}], hideKeys: true};
  const once = opened(written);
  assert.deepEqual({keys: once.keys, hideKeys: once.hideKeys}, written);
  assert.deepEqual(opened(once), once);
});

test('a key is known however a file writes it, and stands there once', () => {
  assert.deepEqual(opened({keys: [{key: ' '}, {key: 'arrowup', taps: ['2']}, {key: 'k'}, {key: 'SPACE', taps: [1]}, {key: 'Shift'}, {key: ''}, null]}).keys,
    [{key: 'Space'}, {key: 'Up', taps: [2]}, {key: 'K'}, {key: 'Shift'}]);
  assert.deepEqual(opened({keys: ['Space', 'ArrowLeft']}).keys, [{key: 'Space'}, {key: 'Left'}]);
  assert.deepEqual(opened({keys: 'Enter'}).keys, [{key: 'Enter'}]);
});

test('an action without keys says nothing about them', () => {
  assert.deepEqual(Object.keys(opened({keys: [], hideKeys: true})).filter(name => /key/i.test(name)), []);
});

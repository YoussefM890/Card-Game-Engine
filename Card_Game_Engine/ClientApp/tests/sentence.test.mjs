// The sentence of a step says what happens when a setting is left out, also when no list offers that setting (its feature is off, or
// the tutorial has not handed it out yet). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const path = to => fileURLToPath(new URL(to, import.meta.url));
const made = await build({
  stdin: {
    contents: `export * from './_reusable-components/_namespace/sentence'; export {Action} from './_reusable-components/action/namespace/classes/action';`,
    resolveDir: path('../src/app'), loader: 'ts',
  },
  bundle: true, write: false, format: 'esm', tsconfig: path('../tsconfig.json'),
});
const {Action, renderSentence} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

const variable = {id: 12, key: 'variable', display: 'Variable', type: 99}, amount = {id: 9, key: 'value', display: 'Amount (default is 1)', type: 99, defaultValue: '1'};
const SENTENCE = 'Add {value} to {variable}';

test('a setting that no list offers now still says its default', () => {
  const add = new Action(7, 'Add To Variable', [variable], SENTENCE);
  assert.equal(renderSentence(add, [{id: 12, value: 'round'}]), 'Add … to round', 'as long as nobody knows of it');
  add.known = [variable, amount];
  assert.deepEqual(add.parameters, [variable], 'the list is as it was');
  assert.equal(renderSentence(add, [{id: 12, value: 'round'}]), 'Add 1 to round');
  assert.equal(renderSentence(add, [{id: 12, value: 'round'}, {id: 9, value: '3'}]), 'Add 3 to round', 'and what stands in the rule already');
});

test('what is offered is all there is, where nothing is held back', () => {
  const add = new Action(7, 'Add To Variable', [variable, amount], SENTENCE);
  assert.deepEqual([add.known, add.offered], [[variable, amount], true]);
  assert.equal(renderSentence(add, []), 'Add 1 to …');
});

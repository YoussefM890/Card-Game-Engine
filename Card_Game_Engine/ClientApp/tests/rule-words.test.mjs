// What a rule's formulas may read, as the builder's list offers it (src/app/shared/functions/rule-words.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const made = await build({entryPoints: [fileURLToPath(new URL('../src/app/shared/functions/rule-words.ts', import.meta.url))], bundle: true, write: false, format: 'esm'});
const {ruleWordsOf} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
const words = (...ids) => ruleWordsOf(ids.map(id => ({id, parameters: []})), []);

test('somebody acts ("me") after a button, a change of seats, the end of a timer and a moment before it, not at the start of the game', () => {
  assert.deepEqual([words(-1), words(12), words(13), words(0)], [['acts'], ['acts'], ['acts'], []]);
});

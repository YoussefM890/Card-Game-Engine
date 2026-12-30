// The words and scales of the owner's numbers (src/app/shared/functions/stats-words.ts) and which page is which. Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const made = await build({entryPoints: [fileURLToPath(new URL('../src/app/shared/functions/stats-words.ts', import.meta.url))], bundle: true, write: false, format: 'esm'});
const {count, lasting, roundTop, share} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

test('how long something took', () => {
  assert.deepEqual([9, 59, 60, 3540, 3599, 3600, 3900, 86400 * 2].map(lasting), ['9 s', '59 s', '1 min', '59 min', '1 h', '1 h', '1 h 5 min', '2 days']);
});

test('a scale ends round, over every number, in four steps that are whole', () => {
  for (let most = 0; most < 3000; most++) {
    const top = roundTop(most);
    assert.ok(top >= most && top >= 4 && top % 4 === 0, `${most}: ${top}`);
    assert.ok(most < 5 || top <= most * 2.6, `${most}: ${top}`);
  }
});

test('numbers in words', () => {
  assert.deepEqual([count(1, 'person', 'people'), count(0, 'bot'), count(1234, 'visit')], ['1 person', '0 bots', '1,234 visits']);
  assert.deepEqual([share(1, 3), share(0, 0)], ['33 %', '']);
});

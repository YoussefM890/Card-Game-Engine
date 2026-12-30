// Icons are hidden until their font is there (icons-there.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const out = await build({entryPoints: [fileURLToPath(new URL('../src/app/icons-there.ts', import.meta.url))], bundle: true, write: false, format: 'esm'});
const {showIconsWhenThere} = await import('data:text/javascript;base64,' + Buffer.from(out.outputFiles[0].text).toString('base64'));

/** A page whose fonts load when the test says so. */
function page(...faces) {
  const classes = new Set(), listeners = new Set(), waits = [];
  const fonts = {
    [Symbol.iterator]: () => faces[Symbol.iterator](),
    addEventListener: (_, f) => listeners.add(f), removeEventListener: (_, f) => listeners.delete(f),
    load: () => new Promise((resolve, reject) => waits.push({resolve, reject})),
  };
  return {fonts, faces, waits, listeners, documentElement: {classList: classes}, shown: () => classes.has('icons-there'), done: () => [...listeners].forEach(f => f())};
}
const later = () => new Promise(resolve => setTimeout(resolve));

test('hidden until the icon font is there', async () => {
  const icons = {family: '"Material Icons"', status: 'loading'}, at = page({family: 'Nunito', status: 'loaded'}, icons);
  showIconsWhenThere(at);
  assert.equal(at.shown(), false);
  at.done(); // another font has come
  assert.equal(at.shown(), false);
  icons.status = 'loaded';
  at.waits[0].resolve([icons]);
  await later();
  assert.equal(at.shown(), true);
  assert.equal(at.listeners.size, 0);
});

test('shown at once when the browser has it already', () => {
  const at = page({family: 'Material Icons', status: 'loaded'});
  showIconsWhenThere(at);
  assert.equal(at.shown(), true);
});

test('a font that never comes, and one whose style sheet is late', async () => {
  const at = page();
  showIconsWhenThere(at);
  at.waits[0].reject(new Error('no network'));
  await later();
  assert.equal(at.shown(), false);
  at.faces.push({family: 'Material Icons', status: 'loaded'});
  at.done();
  assert.equal(at.shown(), true);
});

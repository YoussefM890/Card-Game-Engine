// A name or description that is cut off shows whole while the mouse rests on it: what shows, and that the boxes of the builder do it.
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readdirSync, readFileSync} from 'node:fs';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const app = join(dirname(fileURLToPath(import.meta.url)), '../src/app');
const code = `import '@angular/compiler'; export * from './shared/directives/whole-text.directive.ts';`;
const bundle = await build({stdin: {contents: code, resolveDir: app, loader: 'ts'}, bundle: true, write: false, format: 'esm',
  tsconfigRaw: {compilerOptions: {experimentalDecorators: true}}});
const {cutOffText, WholeTextDirective} = await import('data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64'));

const LONG = 'Pick the discard pile to take its top card (not in the first lap)';
const box = (value, scrollWidth) => ({value, scrollWidth, clientWidth: 180});

test('only what does not fit shows, and then the whole of it', () => {
  assert.equal(cutOffText(box(LONG, 420)), LONG);
  assert.equal(cutOffText(box('Draw', 180)), '');
  assert.equal(cutOffText({textContent: ' Cards_Left_In_Hand ', scrollWidth: 300, clientWidth: 100}), 'Cards_Left_In_Hand', 'a name that is only read');
});

test('it shows for a mouse, and never in the box somebody writes in', () => {
  const element = box(LONG, 420), shown = [];
  const tooltip = {message: '', show: () => tooltip.message && shown.push(tooltip.message), hide: () => shown.push('gone')};
  const whole = Object.assign(Object.create(WholeTextDirective.prototype), {element, tooltip});
  globalThis.document = {activeElement: null};
  whole.show({pointerType: 'mouse'});
  assert.deepEqual(shown.splice(0), [LONG]);
  whole.hide();
  assert.equal(tooltip.message, '', 'nothing is left that the tooltip could show by itself');
  shown.length = 0;
  whole.show({pointerType: 'touch'});
  globalThis.document.activeElement = element;
  whole.show({pointerType: 'mouse'});
  assert.deepEqual(shown, []);
  delete globalThis.document;
});

test('every box for a name or a description in the builder does it', () => {
  const files = readdirSync(join(app, 'create-game'), {recursive: true}).filter(file => /\.(html|ts)$/.test(file));
  // (what a box holds: formControlName="name", element.get('role'), [ngModel]="option.name", [value]="table.name")
  const holds = /formControlName="(name|description)"|get\('(name|role|description)'\)|\[(\(ngModel\)|ngModel|value)\]="(\w+\.(name|description)\b(?! ===)|\w*[nN]ame)[^"]*"/;
  const boxes = files.flatMap(file => [...readFileSync(join(app, 'create-game', file), 'utf8').matchAll(/<input\b(?:"[^"]*"|[^>"])*>/g)].map(([tag]) => ({file, tag}))).filter(({tag}) => holds.test(tag));
  assert.ok(boxes.length > 25, `${boxes.length} boxes`);
  for (const {file, tag} of boxes) assert.ok(tag.includes('appWholeText'), file + ': ' + tag);
});

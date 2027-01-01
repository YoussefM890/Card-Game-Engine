// The preview of Look & sound shows a theme on a page that may have another one: every theme gives it all it needs itself.
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';

const src = join(dirname(fileURLToPath(import.meta.url)), '../src'), read = file => readFileSync(join(src, file), 'utf8');
const sample = read('app/create-game/look-page/theme-sample/theme-sample.component.scss');
const needs = [...new Set([...sample.matchAll(/var\((--[\w-]+)/g)].map(m => m[1]))];
const themes = [...read('app/shared/services/theme.service.ts').split('THEMES: ThemeOption[]')[1].split('];')[0].matchAll(/id: '(\w+)'/g)].map(m => m[1]);
const values = theme => Object.fromEntries([...read(`themes/_${theme}.scss`).matchAll(/^\s*(--[\w-]+):\s*(.+);/gm)].map(m => [m[1], m[2]]));

test('a theme can be worn by a box, and sets all the sample uses', () => {
  assert.ok(themes.length >= 3 && needs.length > 10);
  for (const theme of themes) {
    assert.match(read(`themes/_${theme}.scss`), new RegExp(`^body\\.theme-${theme}, \\.in-theme-${theme} \\{`, 'm'));
    for (const name of needs) assert.ok(values(theme)[name], `${theme} leaves ${name} to the page's own theme`);
  }
});

test('no two themes look the same in the preview, whatever table they have', () => {
  const looks = themes.map(theme => JSON.stringify(needs.map(name => values(theme)[name])));
  assert.equal(new Set(looks).size, themes.length);
});

test('the preview shows the table inside that sample', () => {
  const page = read('app/create-game/look-page/look-page.component.html');
  assert.match(page, /<app-theme-sample[^>]*\[theme]="preview\.theme\.id"[^>]*>\s*<div \[appTableLook]="preview"/);
});

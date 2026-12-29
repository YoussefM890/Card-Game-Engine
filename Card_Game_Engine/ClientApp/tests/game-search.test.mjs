// The one search on the first page, for My games and the Library (src/app/shared/functions/game-search.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {readFileSync} from 'node:fs';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const at = path => fileURLToPath(new URL(path, import.meta.url));
const made = await build({entryPoints: [at('../src/app/shared/functions/game-search.ts')], bundle: true, write: false, format: 'esm'});
const {findInLibrary, findInSaved, listsShown, playerChoices, searchWords} =
  await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

const library = JSON.parse(readFileSync(at('../src/assets/library/index.json'), 'utf8'));
const saved = [
  {name: 'Frühling im Garten', players: 2, game: {name: 'Frühling im Garten', description: 'Plant seeds before the others do'}},
  {name: 'Hearts, my way', players: 4, playersMax: 6, game: {description: ''}},
  {name: 'Untitled game', players: 0, game: {}},
];
const filter = (search = '', players = null, tag = null) => ({words: searchWords(search), players, tag});
const titles = (...f) => findInLibrary(library, filter(...f)).map(g => g.title);
const names = (...f) => findInSaved(saved, filter(...f)).map(e => e.name);
/** What stands on the page for a filter, as the page asks for it. */
const page = (f, {games = library, entries = saved, unread = null} = {}) =>
  listsShown(f, {saved: findInSaved(entries, f).length, library: findInLibrary(games, f).length}, unread);

test('nothing typed: both lists are whole', () => {
  assert.equal(titles().length, library.length);
  assert.equal(titles('   ').length, library.length);
  assert.equal(names().length, saved.length);
  assert.deepEqual(page(filter()), {saved: true, library: true, nothing: false});
});

test('one search finds saved games and Library games, by name and by description', () => {
  assert.deepEqual(names('hearts'), ['Hearts, my way']);
  assert.ok(titles('hearts').includes('Hearts'));
  assert.deepEqual(names('seeds'), ['Frühling im Garten']);
  const war = library.find(g => g.title === 'War');
  assert.ok(titles(war.description.slice(0, 40)).includes('War'));
});

test('capitals, accents and the order of the words make no difference', () => {
  for (const typed of ['fruhling', 'FRÜHLING', 'garten früh', ' Im  GARTEN ', 'fru\u0308hling']) assert.deepEqual(names(typed), ['Frühling im Garten'], typed);
  assert.deepEqual(titles('eights CRAZY'), titles('crazy eights'));
  assert.ok(titles('eights CRAZY').includes('Crazy Eights'));
  assert.deepEqual(findInSaved([{name: 'Émile’s Café', players: 2, game: null}], filter('cafe emile')).length, 1);
});

test('every word has to be there', () => {
  assert.deepEqual(names('hearts garten'), []);
  assert.deepEqual(titles('crazy zebra'), []);
});

test('a Library game is found by its tags too, a tag chosen says nothing about saved games', () => {
  const tag = library.flatMap(g => g.tags)[0];
  const tagged = library.filter(g => g.tags.includes(tag)).map(g => g.title);
  assert.deepEqual(titles('', null, tag), tagged);
  for (const title of tagged) assert.ok(titles(tag).includes(title), title);
  assert.equal(names('', null, tag).length, saved.length);
});

test('the number of players goes for both lists, with all ways to play', () => {
  assert.deepEqual(names('', 5), ['Hearts, my way']);
  assert.deepEqual(names('', 2), ['Frühling im Garten']);
  assert.deepEqual(titles('', 3), library.filter(g => g.players <= 3 && 3 <= (g.playersMax ?? g.players)).map(g => g.title));
});

test('the numbers to choose from come from both lists, and the chosen one can always be taken back', () => {
  assert.deepEqual(playerChoices([{players: 4}, {players: 2}, {players: 0}, {players: 4}], null), [2, 4]);
  assert.deepEqual(playerChoices([{players: 4}], 7), [4, 7]);
});

test('a list without a match goes away while the other has some; when neither has, it is said once', () => {
  assert.deepEqual(page(filter('garten')), {saved: true, library: false, nothing: false});
  assert.deepEqual(page(filter('crazy eights')), {saved: false, library: true, nothing: false});
  assert.deepEqual(page(filter('zebra')), {saved: false, library: false, nothing: true});
  assert.deepEqual(page(filter('', 9)), {saved: false, library: false, nothing: true});
});

test('a tag that is chosen can be taken back: the Library stays with its tags', () => {
  assert.deepEqual(page(filter('garten', null, 'shedding')), {saved: true, library: true, nothing: false});
  assert.deepEqual(page(filter('', null, 'shedding')), {saved: true, library: true, nothing: false});
});

test('while the Library is read, or when it could not be, saved games are searched all the same', () => {
  const none = {games: []};
  assert.deepEqual(page(filter('garten'), {...none, unread: 'loading'}), {saved: true, library: true, nothing: false});
  assert.deepEqual(page(filter('zebra'), {...none, unread: 'loading'}), {saved: false, library: true, nothing: false}); // (not known yet)
  assert.deepEqual(page(filter('zebra'), {...none, unread: 'failed'}), {saved: false, library: true, nothing: true});
});

// What a game file holds that this version doesn't know stays in it (src/app/shared/files/kept-parts.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const here = path => fileURLToPath(new URL('../src/app/' + path, import.meta.url));
const made = await build({
  stdin: {
    contents: `import '@angular/compiler';
      export {FormBuilder} from '@angular/forms';
      export {applyGameToForm, gameAsBuilt, parseGameJson} from '${here('create-game/import-rules/game-json.ts').replaceAll('\\', '/')}';
      export * from '${here('shared/files/kept-parts.ts').replaceAll('\\', '/')}';`,
    resolveDir: fileURLToPath(new URL('..', import.meta.url)),
  },
  bundle: true, write: false, format: 'esm', tsconfigRaw: {compilerOptions: {experimentalDecorators: true}},
});
const {FormBuilder, applyGameToForm, gameAsBuilt, parseGameJson, KEPT_MOST, apart, changesKept, keptParts, partsLostText, rememberForTab,
  rememberedInTab, withKeptParts} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

const fb = new FormBuilder();
/** The builder's form (SignalRService makes it with these fields). */
const builder = () => fb.group({
  rules: fb.array([]), width: 9, height: 5, startingDeck: fb.array([]), cardColumns: [null], pictures: [null], files: [null], effects: [null],
  cardShows: [null], startingPosition: 0, grid: {}, manualTriggers: fb.array([]), players: fb.array([]), modules: [null], teams: [[]],
  variables: [[]], permissions: [null], name: [''], description: [''], howToPlay: [''], appearance: [{}], board: [null], allowUndo: [false],
  botGoal: [''], playersChooseSeats: [false], tests: [[]], variants: [[]], variantsLabel: [''], baseName: [''], safeChecks: [[]],
});
const plain = {name: 'Tower', width: 3, height: 3, grid: {}, rules: [], players: [{id: 1, name: 'Player 1'}], startingDeck: []};
const newer = {weather: {rain: [0.25, 1e-7, -3], triggers: [{id: null, parameters: []}]}, 'my notes': 'von früher ✓', moon: null, zero: 0};
/** Opens a game file in the builder and gives back the form. */
const open = (game, form = builder(), same = false) => (applyGameToForm(form, fb, parseGameJson(JSON.stringify(game)), same), form);
const saved = form => withKeptParts(form, form.value);

test('a saved game still has what this version does not know, letter for letter', () => {
  const file = saved(open({...plain, ...newer}));
  for (const [name, value] of Object.entries(newer)) assert.equal(JSON.stringify(file[name]), JSON.stringify(value), name);
  // and again from My games: open, save, open, save
  const again = saved(open(file));
  assert.deepEqual(keptParts(open(again)), newer);
  assert.equal(JSON.stringify(saved(open(again))), JSON.stringify(again));
});

test('the builder, the server and the AI never see it, and a game without any is as before', () => {
  const form = open({...plain, ...newer});
  assert.deepEqual(Object.keys(newer).filter(name => name in form.value), []);
  assert.deepEqual(apart(form, saved(form)), {game: form.value, parts: newer});
  assert.deepEqual(Object.keys(newer).filter(name => name in gameAsBuilt(fb, {...parseGameJson(JSON.stringify(plain)), ...newer})), []);
  assert.deepEqual(saved(open(plain)), open(plain).value);
});

test('a change of the same game keeps it, another game brings its own', () => {
  const form = open({...plain, ...newer});
  open({...plain, name: 'Tower 2'}, form, true);
  assert.deepEqual(keptParts(form), newer);
  open({...plain, zero: 1}, form, true);
  assert.deepEqual(keptParts(form), {...newer, zero: 1});
  open({...plain, sun: 1}, form);
  assert.deepEqual(keptParts(form), {sun: 1});
  open(plain, form);
  assert.deepEqual(keptParts(form), {});
});

test('a part the app knows is never kept beside it, however it is written', () => {
  const form = open({...plain, Name: 'other', PICTURES: {a: 'x'}, tables: [], timers: null, deck: null, fileData: {}, functions: []});
  assert.deepEqual(keptParts(form), {});
  // a name of JavaScript's own is a name like any other
  const odd = open(JSON.parse(`{"__proto__": {"a": 1}, "constructor": 2, ${JSON.stringify(plain).slice(1)}`));
  assert.equal(JSON.stringify(keptParts(odd)), '{"__proto__":{"a":1},"constructor":2}');
  assert.equal(JSON.parse(JSON.stringify(saved(odd))).constructor, 2);
});

test('it is held to a size, and the person is told what was left out', () => {
  const big = {...plain, first: 'a'.repeat(1_000_000), second: 'b'.repeat(KEPT_MOST), third: 'c'.repeat(900_000)};
  const form = open(big);
  assert.deepEqual(Object.keys(keptParts(form)), ['first', 'third']);
  assert.match(partsLostText(form, big), /a part .*“second”.* 2 MB together, so it was left out/);
  assert.equal(partsLostText(form, {...plain, ...newer}), null);
  // many small ones count together, and the same game changed again and again doesn't get past it either
  const many = Object.fromEntries(Array.from({length: 3000}, (_, i) => ['part' + i, 'x'.repeat(1000)]));
  open({...plain, ...many}, form, true);
  assert.ok(JSON.stringify(keptParts(form)).length < KEPT_MOST * 1.02);
});

test('a way to play keeps what its changes hold, when they are worked out again', () => {
  const before = {rules: [1], rulesOrder: [2, 1], cells: {1: 2}, timers: [], timersOrder: [1], weather: {rain: 1}};
  assert.deepEqual(changesKept(builder(), before, {name: 'x'}), {name: 'x', weather: {rain: 1}});
});

test('the table comes back after the page is loaded again: this tab still has it', () => {
  const store = new Map();
  let room = true;
  globalThis.sessionStorage = {
    getItem: key => store.get(key) ?? null, removeItem: key => store.delete(key),
    setItem: (key, value) => { if (!room) throw new Error('full'); store.set(key, value); },
  };
  assert.deepEqual(rememberedInTab(), {});
  rememberForTab(newer);
  assert.deepEqual(rememberedInTab(), newer);
  room = false;
  rememberForTab({other: 1}); // no room: nothing rather than another game's
  assert.deepEqual(rememberedInTab(), {});
  room = true;
  rememberForTab(newer);
  rememberForTab({});
  assert.equal(store.size, 0);
});

// The builder's features (create-game/features/features.ts): what a game uses is on by itself, a new game shows only the basics, and the
// server's steps name features the page knows. Run: npm test
import {strict as assert} from 'node:assert';
import {readdirSync, readFileSync} from 'node:fs';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const path = to => fileURLToPath(new URL(to, import.meta.url));
const made = await build({entryPoints: [path('../src/app/create-game/features/features.ts')], bundle: true, write: false, format: 'esm', tsconfig: path('../tsconfig.json')});
const {FEATURES, FEATURE_GROUPS, featureOfElement, featureOfPage, usedFeatures} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

// A small catalog: enough steps to belong to a feature
const catalog = {
  modules: [],
  actions: [
    {id: 1, key: 'moveCards', module: 'core', parameters: [{id: 1, key: 'to'}, {id: 2, key: 'animation', look: true}]},
    {id: 2, key: 'setVariable', module: 'variables', parameters: []},
    {id: 3, key: 'startTimer', module: 'core', feature: 'timers', parameters: []},
    {id: 4, key: 'ask', module: 'core', feature: 'questions', parameters: [{id: 1, key: 'text'}, {id: 2, key: 'time', feature: 'timers'}]},
  ],
  triggers: [{id: 1, key: 'gameStart', module: 'core', parameters: []}, {id: 2, key: 'timerEnds', module: 'core', feature: 'timers', parameters: []}],
};
const used = (game, kept) => [...usedFeatures(game, catalog, kept).keys()].sort();
const rule = (...actions) => ({triggers: [{id: 1, parameters: []}], actions});
const step = (id, ...values) => ({id, parameters: values.map((value, i) => ({id: i + 1, value}))});

test('a new game uses nothing', () => {
  assert.deepEqual(used({}), []);
  assert.deepEqual(used({rules: [], variables: [], teams: [], tables: [], functions: [], timers: [], tests: [], variants: [], appearance: {}, permissions: {}, manualTriggers: [], botGoal: ''}), []);
});

test('a plain rule uses nothing, a step uses the feature it belongs to', () => {
  assert.deepEqual(used({rules: [rule(step(1, '5'))]}), []);
  assert.deepEqual(used({rules: [rule(step(2))]}), ['variables']);
  assert.deepEqual(used({rules: [rule(step(3))]}), ['timers']);
  assert.deepEqual(used({rules: [rule(step(4, 'Which colour?'))]}), ['questions']);
});

test('a setting of a step uses its own feature, once it is filled', () => {
  assert.deepEqual(used({rules: [rule(step(1, '5', ''))]}), []);
  assert.deepEqual(used({rules: [rule(step(1, '5', 'fast'))]}), ['effects']);
  assert.deepEqual(used({rules: [rule(step(4, 'Which colour?', 'Turn'))]}), ['questions', 'timers']);
});

test('a step inside an inner rule counts like any other', () => {
  assert.deepEqual(used({rules: [rule({rule: rule(step(3))})]}), ['timers']);
});

test('the lists of a game: variables, values on cards and teams are told apart', () => {
  assert.deepEqual(used({variables: [{name: 'Round', scope: 0}]}), ['variables']);
  assert.deepEqual(used({variables: [{name: 'Points', scope: 3}]}), ['cardValues']);
  assert.deepEqual(used({tables: [{name: 'Seats'}]}), ['tables']);
  assert.deepEqual(used({functions: [{name: 'next'}]}), ['functions']);
  assert.deepEqual(used({timers: [{name: 'Turn'}]}), ['timers']);
  assert.deepEqual(used({tests: [{name: 'Deal'}]}), ['test']);
  assert.deepEqual(used({botGoal: 'me.Score'}), ['botGoals']);
  assert.deepEqual(used({permissions: {denyByDefault: true}}), ['permissions']);
});

test('what only the kept game of an open variant uses counts too', () => {
  assert.ok(used({}, {timers: [{name: 'Turn'}]}).includes('timers'));
});

test('every feature says what it is for and where it lives', () => {
  assert.equal(new Set(FEATURES.map(f => f.key)).size, FEATURES.length);
  for (const feature of FEATURES) {
    assert.ok(feature.name && feature.about && feature.how && feature.icon, feature.key);
    assert.ok(FEATURE_GROUPS.includes(feature.group), feature.key);
    if (feature.ownPage) assert.equal(featureOfPage(feature.page), feature);
  }
});

test('the server names only features this page knows', () => {
  const engine = path('../../Engine/');
  const known = new Set(FEATURES.map(f => f.key));
  const named = [...readFileSync(engine + 'Definitions.cs', 'utf8').split('class BuilderFeatures')[1].split('\n}')[0].matchAll(/const string \w+ = "(\w+)"/g)].map(m => m[1]);
  assert.ok(named.length >= 4);
  assert.deepEqual(named.filter(key => !known.has(key)), []);
  // A module that can be off has its switch on the page
  assert.equal(featureOfElement({module: 'core'}), undefined);
  for (const module of ['variables', 'teams', 'permissions']) assert.equal(featureOfElement({module}), module);
});

test('nothing a Library game holds is left without its feature', () => {
  const folder = path('../src/assets/library/');
  for (const file of readdirSync(folder).filter(f => f.endsWith('.json') && f !== 'index.json')) {
    const game = JSON.parse(readFileSync(folder + file, 'utf8'));
    const on = new Set(used(game));
    const holds = {tables: game.tables, functions: game.functions, timers: game.timers, variants: game.variants, test: game.tests, botGoals: game.botGoal,
      variables: game.variables?.filter(v => v.scope !== 3), cardValues: game.variables?.filter(v => v.scope === 3)};
    for (const [key, list] of Object.entries(holds)) if (list?.length) assert.ok(on.has(key), file + ': ' + key);
  }
});

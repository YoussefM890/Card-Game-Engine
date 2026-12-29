// Chance in formulas, as the builder sees it: which starting values are formulas (create-game/namespace/classes/variable.ts)
// and which boxes may ask random (shared/functions/chance.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const load = async path => {
  const made = await build({entryPoints: [fileURLToPath(new URL(path, import.meta.url))], bundle: true, write: false, format: 'esm', logLevel: 'error'});
  return import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
};
const {startsByFormula} = await load('../src/app/create-game/namespace/classes/variable.ts');
const {chanceAt} = await load('../src/app/shared/functions/chance.ts');

const game = await build({
  stdin: {
    contents: `import '@angular/compiler';
      export {FormBuilder} from '@angular/forms';
      export {gameAsBuilt, parseGameJson} from './src/app/create-game/import-rules/game-json.ts';`,
    resolveDir: fileURLToPath(new URL('..', import.meta.url)),
  },
  bundle: true, write: false, format: 'esm', logLevel: 'error', tsconfigRaw: {compilerOptions: {experimentalDecorators: true}},
});
const {FormBuilder, gameAsBuilt, parseGameJson} = await import('data:text/javascript;base64,' + Buffer.from(game.outputFiles[0].text).toString('base64'));

// VariableTypeEnum, as the game file writes it
const NUMBER = 0, YES_NO = 1, CHOICE = 2, PLAYER = 3, PLAYERS = 4, CELL = 6;
const phases = [{id: 1, name: 'Bidding'}, {id: 2, name: 'Last round'}];

test('a starting value is a formula when it is not one of the variable\'s own values', () => {
  const formula = (type, ...values) => values.map(v => startsByFormula(type, v, phases));
  assert.deepEqual(formula(NUMBER, 'random(1, 6)', 'players() * 100', '0', '-5', '2.5', '', null), [true, true, false, false, false, false, false]);
  assert.deepEqual(formula(YES_NO, 'random(1, 2) = 1', 'true', 'False', 'yes'), [true, false, false, false]);
  assert.deepEqual(formula(CHOICE, 'if(random(1, 2) = 1, Bidding, "Last round")', '1', 'bidding', 'Last round'), [true, false, false, false]);
  assert.deepEqual(formula(PLAYER, 'game.players.random', '-1', '-1,-2'), [true, false, false]);
  assert.deepEqual(formula(CELL, 'tables.Spots.random.Cell', '12'), [true, false]);
});

test('a list of players by name is opened as those players, also with a bracket in a name; a formula stays as written', () => {
  const opened = initialValue => gameAsBuilt(new FormBuilder(), parseGameJson(JSON.stringify({
    name: 'Table', width: 1, height: 1, grid: {}, rules: [], startingDeck: [], players: [{id: -1, role: 'North (dealer)'}, {id: -2, role: 'South'}],
    variables: [{id: 1, name: 'Order', type: PLAYERS, scope: 0, initialValue}],
  }))).variables[0].initialValue;
  assert.deepEqual(['North (dealer), South', 'south,-1', 'list(South, West).random(1)', 'game.players.random(2)'].map(opened),
    ['-1,-2', '-2,-1', 'list(South, West).random(1)', 'game.players.random(2)']);
});

// The boxes as the page nests them: the nearest mark counts
const element = (...marks) => ({
  closest: () => {
    const nearest = marks.find(m => m !== null);
    return nearest === undefined ? null : {getAttribute: () => nearest};
  },
});

test('a box may ask chance only when the nearest mark says so', () => {
  assert.deepEqual([element('yes'), element(null, 'yes'), element('no', 'yes'), element(null), null].map(chanceAt), [true, true, false, false, false]);
});

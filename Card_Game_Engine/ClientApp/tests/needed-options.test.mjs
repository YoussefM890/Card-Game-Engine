// A step or trigger that is picked brings the options it can't do without, and a choice in it those that only it needs;
// another one picked keeps what fits.
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const app = join(dirname(fileURLToPath(import.meta.url)), '../src/app');
const load = async code => {
  const bundle = await build({stdin: {contents: code, resolveDir: app, loader: 'ts'}, bundle: true, write: false, format: 'esm'});
  return import('data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64'));
};
const {settingsFor, settingsAfterChoice, followChoice, putSettings, meaningsIn, FormBuilder} = await load(`import '@angular/compiler'; export * from './_reusable-components/_namespace/needed-options.ts'; export {FormBuilder} from '@angular/forms';`);

const TEXT = 0, LIST = 1, CELLS = 2, FORMULA = 4, PEOPLE = 5, VALUE = 6;
const GAME = 0, PLAYER = 1, CARD = 3;
const option = (id, key, display, type = TEXT, more = {}) => ({id, key, display, type, args: [], cannotBeUsedWith: [], ...more});
const choices = (...values) => ({args: values.map(value => ({value, display: 'Choice ' + value}))});
const always = (groups, ...byChoice) => ({always: groups, byChoice});
const variables = (...ids) => ({optionSource: 'variables', ...choices(...ids)});

// Variable 1 is the game's number, 2 a player's number, 3 a list, 4 and 5 on cards, 6 cards
const SCOPES = {1: GAME, 2: PLAYER, 3: GAME, 4: CARD, 5: CARD, 6: GAME}, CARDS = 5;
const GAME_MADE = {variables: Object.entries(SCOPES).map(([id, scope]) => ({id: Number(id), name: 'V' + id, scope, type: Number(id) === 6 ? CARDS : 0})),
  effects: {fireball: {name: 'Fireball', looks: 'projectile'}, wobble: {name: 'Wobble', looks: 'screen_shake'}}};
const game = meaningsIn(GAME_MADE);
const players = option(10, 'players', 'For players (default all)', PEOPLE, {optionSource: 'playersOrMe', appliesToScopes: [PLAYER]});
const onCards = option(5, 'atPositions', 'On Cards (card variables)', CELLS, {appliesToScopes: [CARD]});
const which = option(23, 'which', 'Which Cards', FORMULA);

const move = {needs: always([[1, 7], [2, 8]]), parameters: [
  option(1, 'fromPosition', 'From Position', TEXT, {cannotBeUsedWith: [7]}), option(7, 'fromPositions', 'From Positions', CELLS, {cannotBeUsedWith: [1]}),
  option(2, 'toPosition', 'To Position', TEXT, {cannotBeUsedWith: [8]}), option(8, 'toPositions', 'To Positions', CELLS, {cannotBeUsedWith: [2]}),
  option(0, 'cardCount', 'Card Count (default is 1)'), which, option(4, 'visibility', 'Visibility (default is Cell)', LIST, choices('0', '1', '2', '3')),
  option(42, 'sound', 'Sound', TEXT, {look: true, picker: 'sound'})]};
const shuffle = {needs: always([[5]]), parameters: [option(5, 'atPositions', 'At Positions', CELLS), option(42, 'sound', 'Sound', TEXT, {look: true, picker: 'sound'})]};
const turn = {needs: always([[5]]), parameters: [option(5, 'atPositions', 'At Positions', CELLS), which, option(4, 'visibility', 'Visibility (default is Visible)', LIST, choices('1', '2'))]};
const playSound = {needs: always([[42]]), parameters: [option(42, 'sound', 'Sound', TEXT, {picker: 'sound'}), option(10, 'players', 'For players (default everyone)', PEOPLE, {optionSource: 'playersOrMe'})]};
const setVariable = {needs: always([[12], [9]], {choice: 12, oneOf: [5]}), parameters: [option(12, 'variable', 'Variable', LIST, {...variables(1, 2, 3, 4, 5), takesFormula: true}), players, onCards,
  {...which, appliesToScopes: [CARD]}, option(9, 'value', 'Value', VALUE, {dependsOn: 12})]};
const addTo = {needs: always([[12]], {choice: 12, oneOf: [5]}), parameters: [option(12, 'variable', 'Variable', LIST, {...variables(1, 2, 4, 5), takesFormula: true}), players, onCards, option(9, 'value', 'Amount (default is 1)')]};
const changeList = {needs: always([[12], [15]], {choice: 15, oneOf: [16], with: ['1', '2']}), parameters: [option(12, 'variable', 'Variable', LIST, variables(3)), option(15, 'operation', 'Change', LIST, choices('0', '1', '2')), option(16, 'player', 'Items (remove/add)')]};
const showMessage = {needs: always([[9]]), parameters: [option(9, 'text', 'Message'), option(16, 'player', 'To player (formula)'), option(10, 'players', 'To players (default everyone)', PEOPLE, {optionSource: 'playersOrMe'})]};
const pause = {needs: always([]), parameters: [option(20, 'seconds', 'Seconds (default is 1)')]};
const changeTimer = {needs: always([[70], [71]], {choice: 71, oneOf: [20], with: ['add']}), parameters: [option(70, 'timer', 'Timer', LIST, {optionSource: 'timers', ...choices(5)}), option(71, 'timerChange', 'What', LIST, choices('pause', 'add')), option(20, 'seconds', 'Seconds', TEXT, {dependsOn: 71})]};
const ask = {needs: always([[12]], {choice: 12, oneOf: [58]}), parameters: [option(12, 'variable', 'Variable', LIST, variables(1, 2, 6)), option(58, 'cards', 'Cards to choose from', CELLS, {appliesToTypes: [CARDS]}),
  option(18, 'question', 'Question')]};
const showAnimation = {needs: always([[90]], {choice: 90, oneOf: [91], unless: ['screen_shake']}, {choice: 90, oneOf: [92], with: ['attack', 'projectile', 'arrow']}), parameters: [
  option(90, 'animation', 'Animation', TEXT, {picker: 'animation'}), option(91, 'targets', 'On', CELLS), option(92, 'attacker', 'From (default is nowhere)', CELLS)]};
const variableTrigger = {needs: always([[19]], {choice: 11, oneOf: [7, 8, 5, 6], unless: ['2']}), parameters: [option(19, 'variable', 'Variable', LIST, variables(1, 2, 4)),
  ...[[7, 'equalTo', 'Equal To ='], [8, 'notEqualTo', 'Not Equal To <>'], [5, 'lessThan', 'Less Than <'], [6, 'greaterThan', 'Greater Than >']].map(([id, key, display]) => option(id, key, display, VALUE, {dependsOn: 19})),
  option(11, 'triggerBehavior', 'Trigger Behavior (default is On Change)', LIST, choices('0', '1', '2'))]};

const run = (next, before, settings) => settingsFor(next, before, settings, game).map(s => [s.id, s.value]);
const set = (...pairs) => pairs.map(([id, value]) => ({id, value}));

test('a step brings what it can’t do without, empty, and nothing else', () => {
  assert.deepEqual(run(addTo, undefined, []), [[12, '']]);
  assert.deepEqual(run(setVariable, undefined, []), [[12, ''], [9, '']]);
  assert.deepEqual(run(changeTimer, undefined, []), [[70, ''], [71, '']]);
  assert.deepEqual(run(pause, undefined, []), []);
});

test('where one of several will do the first comes', () => {
  assert.deepEqual(run(move, undefined, []), [[1, ''], [2, '']]);
});

test('an option that is not handed out does not come; the other one of its group does', () => {
  const few = {...move, parameters: move.parameters.filter(p => p.id === 1 || p.id === 0)};
  assert.deepEqual(run(few, undefined, []), [[1, '']]);
  assert.deepEqual(run({...move, parameters: move.parameters.filter(p => p.id !== 2)}, undefined, []), [[1, ''], [8, '']]);
});

test('a button or an unknown step has no options', () => {
  assert.deepEqual(run(undefined, move, set([1, '3'])), []);
  assert.deepEqual(run({parameters: []}, move, set([1, '3'])), []);
});

test('what fits stays with its value, and what is there is not added again', () => {
  assert.deepEqual(run(turn, shuffle, set([5, '7'])), [[5, '7']]);
  assert.deepEqual(run(turn, move, set([1, '3'], [2, '4'], [23, 'here.rank = K'], [4, '2'])), [[5, ''], [23, 'here.rank = K'], [4, '2']]);
  assert.deepEqual(run(addTo, setVariable, set([12, 2], [9, '5'], [10, 'me'])), [[12, 2], [10, 'me']]);
});

test('the needed ones stand first, in the order of the step', () => {
  assert.deepEqual(run(setVariable, addTo, set([10, 'me'], [12, 2])), [[12, 2], [9, ''], [10, 'me']]);
});

test('the same id with another name or box is another option', () => {
  assert.deepEqual(run(showMessage, addTo, set([12, 1], [9, '5'])), [[9, '']]);
  assert.deepEqual(run(showMessage, changeList, set([12, 3], [15, '1'], [16, 'game.Turn'])), [[9, '']]);
  assert.deepEqual(run(setVariable, shuffle, set([5, '7'])), [[12, ''], [9, '']], 'At Positions is not On Cards');
  assert.deepEqual(run(move, playSound, set([42, 'bell'])), [[1, ''], [2, '']], 'the sound is a look there');
  assert.deepEqual(run(shuffle, move, set([42, 'bell'])), [[5, ''], [42, 'bell']]);
});

test('a value the list does not have goes', () => {
  assert.deepEqual(run(turn, move, set([4, '0'])), [[5, '']]);
  assert.deepEqual(run(addTo, changeList, set([12, 3])), [[12, '']], 'a list is no number to add to');
  assert.deepEqual(run(addTo, setVariable, set([12, 'lane.Damage'])), [[12, 'lane.Damage']], 'a formula giving a variable');
  assert.deepEqual(run(changeList, setVariable, set([12, 'lane.Damage'])), [[12, ''], [15, '']], 'no formula there');
});

test('what belongs to another option goes with it', () => {
  assert.deepEqual(run(setVariable, playSound, set([42, 'bell'], [10, 'me'])), [[12, ''], [9, '']], 'For players is of the variable there');
  assert.deepEqual(run(move, setVariable, set([12, 4], [5, 'moved'], [23, 'here.rank = K'])), [[1, ''], [2, '']]);
  assert.deepEqual(run(pause, changeTimer, set([70, 5], [71, 'add'], [20, '5'])), []);
  assert.deepEqual(run(addTo, setVariable, set([12, 1], [10, 'me'])), [[12, 1]], 'a game variable has no players');
});

test('an empty option and one without a name do not stay', () => {
  assert.deepEqual(run(turn, move, [{id: null, value: ''}, {id: 23, value: ' '}, {id: 4, value: null}]), [[5, '']]);
  assert.deepEqual(run(move, turn, [{id: null, value: '5'}]), [[1, ''], [2, '']], '(no name is not Card Count, whose id is 0)');
});

test('the form gets them as one change, and one that stays keeps its form', () => {
  const fb = new FormBuilder();
  const form = fb.array(set([23, 'here.rank = K'], [1, '3']).map(s => fb.group(s)));
  const kept = form.at(0);
  let changes = 0;
  form.valueChanges.subscribe(() => changes++);
  putSettings(form, settingsFor(turn, move, form.value, game), fb);
  assert.deepEqual(form.value, [{id: 5, value: ''}, {id: 23, value: 'here.rank = K'}]);
  assert.equal(form.at(1), kept);
  assert.equal(changes, 1);
});

// ---- What only a choice in it needs ----

/** The options after the option `id` of this step was set to `value`; `own`: the ones the maker put there himself. */
const choose = (step, settings, id, value, own = []) => settingsAfterChoice(step, settings,
  settings.map(s => s.id === id ? {id, value} : s), game, s => !own.includes(s.id)).map(s => [s.id, s.value]);

test('a choice brings what only it needs, in its place, and another one takes it away again', () => {
  const list = set([12, 3], [15, '']);
  assert.deepEqual(choose(changeList, list, 15, '0'), [[12, 3], [15, '0']], 'Reverse needs nothing more');
  assert.deepEqual(choose(changeList, list, 15, '1'), [[12, 3], [15, '1'], [16, '']]);
  assert.deepEqual(choose(changeList, set([12, 3], [15, '1'], [16, '']), 15, '2'), [[12, 3], [15, '2'], [16, '']], 'Add needs it too');
  assert.deepEqual(choose(changeList, set([12, 3], [15, '1'], [16, '']), 15, '0'), [[12, 3], [15, '0']]);
  assert.deepEqual(choose(changeTimer, set([70, 5], [71, 'pause']), 71, 'add'), [[70, 5], [71, 'add'], [20, '']]);
});

test('one that is filled in stays, and so does an empty one the maker put there', () => {
  assert.deepEqual(choose(changeList, set([12, 3], [15, '1'], [16, 'me']), 15, '0'), [[12, 3], [15, '0'], [16, 'me']]);
  assert.deepEqual(choose(changeList, set([12, 3], [15, '1'], [16, '']), 15, '0', [16]), [[12, 3], [15, '0'], [16, '']]);
});

test('one that was taken out does not come back until a choice is made that needs it', () => {
  assert.deepEqual(choose(changeList, set([12, 3], [15, '1']), 15, '2'), [[12, 3], [15, '2'], [16, '']]);
  assert.deepEqual(choose(changeList, set([12, 3], [15, '1']), 12, 6), [[12, 6], [15, '1']], 'another option is no such choice');
  assert.deepEqual(choose(changeList, set([12, 3], [15, '0']), 15, '1'), [[12, 3], [15, '1'], [16, '']]);
});

test('the kind of variable is such a choice: On Cards for a card variable, the cards to choose from for a Cards variable', () => {
  assert.deepEqual(choose(setVariable, set([12, ''], [9, '']), 12, 4), [[12, 4], [5, ''], [9, '']]);
  assert.deepEqual(choose(setVariable, set([12, 4], [5, ''], [9, '1']), 12, 5), [[12, 5], [5, ''], [9, '1']]);
  assert.deepEqual(choose(setVariable, set([12, 4], [5, ''], [9, '1']), 12, 2), [[12, 2], [9, '1']]);
  assert.deepEqual(choose(setVariable, set([12, 4], [5, 'moved'], [9, '1']), 12, 2), [[12, 2], [5, 'moved'], [9, '1']]);
  assert.deepEqual(choose(setVariable, set([12, ''], [9, '']), 12, 'lane.Dam'), [[12, 'lane.Dam'], [9, '']], 'nobody knows which one that is');
  assert.deepEqual(choose(ask, set([12, 1]), 12, 6), [[12, 6], [58, '']]);
  assert.deepEqual(choose(ask, set([12, 6], [58, '']), 12, 2), [[12, 2]]);
});

test('some choices need less: a shaking table no card, Whenever It Changes no comparison', () => {
  assert.deepEqual(run(showAnimation, undefined, []), [[90, ''], [91, '']]);
  assert.deepEqual(choose(showAnimation, set([90, ''], [91, '']), 90, 'arrow'), [[90, 'arrow'], [91, ''], [92, '']]);
  assert.deepEqual(choose(showAnimation, set([90, 'arrow'], [91, ''], [92, '']), 90, 'pulse'), [[90, 'pulse'], [91, '']]);
  assert.deepEqual(choose(showAnimation, set([90, 'arrow'], [91, ''], [92, '']), 90, 'screen_shake'), [[90, 'screen_shake']]);
  assert.deepEqual(choose(showAnimation, set([90, 'pulse'], [91, '7']), 90, 'fireball'), [[90, 'fireball'], [91, '7'], [92, '']], 'made of the projectile');
  assert.deepEqual(choose(showAnimation, set([90, 'pulse'], [91, '']), 90, 'Wobble'), [[90, 'Wobble']]);

  assert.deepEqual(run(variableTrigger, undefined, []), [[19, ''], [7, '']]);
  assert.deepEqual(choose(variableTrigger, set([19, 1], [7, ''], [11, '']), 11, '2'), [[19, 1], [11, '2']]);
  assert.deepEqual(choose(variableTrigger, set([19, 1], [11, '2']), 11, '0'), [[19, 1], [7, ''], [11, '0']]);
  assert.deepEqual(choose(variableTrigger, set([19, 1], [5, '3'], [11, '1']), 11, '0'), [[19, 1], [5, '3'], [11, '0']], 'one of them is there');
});

test('a choice that stays when another step is picked brings its options too', () => {
  assert.deepEqual(run(addTo, setVariable, set([12, 4], [9, '1'])), [[12, 4], [5, '']]);
  assert.deepEqual(run(addTo, setVariable, set([12, 4], [5, 'moved'])), [[12, 4], [5, 'moved']]);
});

test('an option that is not handed out does not come with a choice', () => {
  const few = {...changeList, parameters: changeList.parameters.filter(p => p.id !== 16)};
  assert.deepEqual(choose(few, set([12, 3], [15, '0']), 15, '1'), [[12, 3], [15, '1']]);
});

test('in the form: only what came by itself goes, and a game that was opened keeps its empty ones', () => {
  const fb = new FormBuilder();
  const pick = (form, id, value) => {
    const before = form.value;
    form.controls.find(c => c.value.id === id).get('value').setValue(value);
    followChoice(form, changeList, before, GAME_MADE, fb);
    return form.value.map(s => [s.id, s.value]);
  };
  const mine = fb.array(set([12, 3], [15, '0']).map(s => fb.group(s))), change = mine.at(1);
  assert.deepEqual(pick(mine, 15, '1'), [[12, 3], [15, '1'], [16, '']]);
  assert.equal(mine.at(1), change, 'the box in which the choice was made stays');
  assert.deepEqual(pick(mine, 15, '0'), [[12, 3], [15, '0']]);

  const opened = fb.array(set([12, 3], [15, '1'], [16, '']).map(s => fb.group(s)));
  assert.deepEqual(pick(opened, 15, '0'), [[12, 3], [15, '0'], [16, '']]);
});

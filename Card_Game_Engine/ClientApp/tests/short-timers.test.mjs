// v0.61: what the Timers page says of a timer of less than a second (src/app/shared/table-value/short-timers.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const load = async name => {
  const made = await build({entryPoints: [fileURLToPath(new URL(`../src/app/shared/table-value/${name}.ts`, import.meta.url))], bundle: true, write: false, format: 'esm', logLevel: 'error'});
  return import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
};
const {isShort, shortProblem, shortSays} = await load('short-timers');
const {usualLeft} = await load('time-left');
const {timeWords} = await load('timer-times');

const step = (id, settings) => ({id, parameters: Object.entries(settings).map(([p, value]) => ({id: Number(p), value}))});
const rules = (...steps) => [{triggers: [], actions: steps}];
const beat = {id: 1, name: 'Step', time: '0.3'};

test('one that never gets a second is short', () => {
  const short = (time, ...steps) => isShort({...beat, time}, rules(...steps));
  assert.deepEqual(['0.3', '0,3', '0.999', '1', '30', '0', '', 'game.Speed / 10'].map(time => short(time)), [true, true, true, false, false, false, false, false]);
  assert.deepEqual([short('0.3', step(30, {70: '1', 20: '0.5'})), short('0.3', step(30, {70: 'step', 20: '5'})), short('0.3', step(30, {70: '2', 20: '5'}))], [true, false, true]);
});

test('what is too short is said, with the words of the game check', () => {
  // (GameChecker.ShortTimers: TimerCheckTests.What_is_too_short_is_said has the same cases)
  assert.match(shortProblem({...beat, time: '0.1'}, []), /^0\.1 seconds are too short, so it runs 0\.2: a tap takes about 0\.1 seconds/);
  assert.equal(shortProblem({...beat, time: '0.5'}, rules(step(15, {12: '4', 72: 'Step'}))),
    'Nobody can answer in 0.5 seconds, and it limits a question. Give the question a timer of its own.');
  assert.deepEqual([shortProblem(beat, []), shortProblem({...beat, time: '0.2'}, []), shortProblem({...beat, time: '30'}, rules(step(15, {12: '4', 72: '1'}))),
    shortProblem({...beat, time: '0.1'}, rules(step(30, {70: '1', 20: '0.5'})))], [null, null, null, null]);
});

test('its time in words, and what a rule before its end starts with', () => {
  assert.deepEqual([0.25, 0.3, 1, 1.5, 90].map(timeWords), ['0.25 seconds', '0.3 seconds', '1 second', '1.5 seconds', '1 minute 30 seconds']);
  assert.match(shortSays(0.1), /^0\.2 seconds: for a game that goes on by itself\./);
  assert.deepEqual(['0.3', '1', '1.5', '3', '0.25'].map(time => usualLeft({time})), ['0.15', '0.5', '0.75', '1', '0.13']);
});

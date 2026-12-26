// Rules that start when a timer has so much time left, as the builder writes and reads them (src/app/shared/table-value/time-left.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {mkdtempSync, rmSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {fileURLToPath, pathToFileURL} from 'node:url';
import {build} from 'esbuild';

const folder = mkdtempSync(join(tmpdir(), 'cge-time-left-'));
const file = join(folder, 'time-left.mjs');
await build({entryPoints: [fileURLToPath(new URL('../src/app/shared/table-value/time-left.ts', import.meta.url))], bundle: true, outfile: file, format: 'esm', logLevel: 'error'});
const {listed, longestTime, momentsOf, momentWords, stepsSayTheTime, usualLeft, whyNever} = await import(pathToFileURL(file).href);
rmSync(folder, {recursive: true, force: true});

const step = (id, settings) => ({id, parameters: Object.entries(settings).map(([p, value]) => ({id: Number(p), value}))});
const at = (timer, left, unit = 'seconds') => ({triggers: [{id: 13, parameters: [{id: 70, value: timer}, {id: 87, value: left}, {id: 88, value: unit}]}], actions: []});
const clock = {id: 1, name: 'Turn_Clock', time: '30'};
const seconds = left => ({left: String(left), percent: false});
const percent = left => ({left: String(left), percent: true});

test('a new rule starts with 10 seconds left, or half of the time of a short timer', () => {
  assert.deepEqual([clock, {time: '10'}, {time: 5}, {time: 'game.Rounds * 15'}, {time: ''}, null].map(usualLeft), ['10', '5', '2', '10', '10', '10']);
});

test('its own time counts nowhere when every step that starts it says how long', () => {
  // (the engine says the same: TimerTests.A_host_is_not_asked_for_a_time_that_counts_nowhere)
  const says = (...steps) => stepsSayTheTime(clock, [{triggers: [], actions: steps}]);
  const own = step(30, {70: 'turn_clock', 20: '20'}), plain = step(30, {70: '1'}), limit = step(15, {12: '4', 72: '1'}), other = step(30, {70: '2'});
  assert.deepEqual([says(own), says(own, other), says(own, plain), says(own, limit), says(), says(plain)], [true, true, false, false, false, false]);
});

test('what a timer never comes down to is said, with the words of the game check', () => {
  // (GameChecker.TimeLeft: TimerCheckTests.A_moment_a_timer_never_comes_to_is_said has the same cases)
  const why = (moment, timer = clock, rules = []) => whyNever(timer, moment, rules);
  assert.equal(why(seconds(0)), 'With 0 seconds left its time is over, so this rule never runs. Let it run when Turn_Clock ends.');
  assert.match(why(percent(-5)), /^With -5 percent left its time is over/);
  assert.match(why(percent(100)), /^100 percent is all of its time, so Turn_Clock never comes down to it/);
  assert.match(why(percent(150)), /^150 percent is more than all of its time/);
  assert.equal(why(seconds(30)), 'Turn_Clock runs 30 seconds, so it never comes down to 30 and this rule never runs. Write less than 30.');
  assert.match(whyNever(clock, seconds('40,5'), [], 'the rule for it'), /never comes down to 40\.5 and the rule for it never runs/);
  assert.deepEqual([seconds(29.5), percent(99), seconds('game.Warning'), seconds('')].map(m => why(m)), [null, null, null, null]);
  assert.equal(why(seconds(500), {...clock, time: 'game.Rounds * 15'}), null);
});

test('a step that gives it another time counts: a longer one, and nobody knows with more time added or a formula', () => {
  const rules = (...steps) => [{triggers: [], actions: [{rule: {actions: steps}}]}];
  assert.equal(longestTime(clock, rules(step(30, {70: 1, 20: '45'}), step(30, {70: '2', 20: '90'}))), 45);
  assert.equal(longestTime(clock, rules(step(30, {70: 'turn_clock', 20: '12'}))), 30);
  assert.equal(longestTime(clock, rules(step(30, {70: '1', 20: 'game.Seconds'}))), null);
  assert.equal(longestTime(clock, rules(step(31, {70: '1', 71: 'add', 20: '5'}))), null);
  assert.equal(longestTime(clock, rules(step(31, {70: '1', 71: 'add', 20: '-5'}), step(31, {70: '1', 71: 'pause'}))), 30);
});

test('the Timers page lists the moments of each timer once, in plain words', () => {
  const rules = [at('1', '10'), at('Turn_Clock', '10'), at('1', '1'), at('1', '50', 'percent'), at('1', '25', 'percent'), at('2', '7'), at('1', ''), {triggers: [{id: 12, parameters: [{id: 70, value: '1'}]}]}];
  assert.deepEqual(momentsOf(clock, rules).map(momentWords), ['half of its time left', '25 percent of its time left', '10 seconds left', '1 second left']);
  assert.deepEqual([[], ['a'], ['a', 'b'], ['a', 'b', 'c']].map(listed), ['', 'a', 'a and b', 'a, b and c']);
});

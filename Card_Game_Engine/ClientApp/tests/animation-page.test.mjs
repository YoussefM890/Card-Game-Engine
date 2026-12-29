// The page Animations & sounds: what its small table plays and says (shared/card-moves/line-demo.ts), and which steps have their own look. Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';
import {ANIMATION_LINES, MOVE_MS} from './moves.mjs';

const made = await build({
  stdin: {
    contents: `export * from './shared/card-moves/line-demo'; export {ownPlaces} from './create-game/look-page/card-lines/own-steps'; export {ownSettings} from './shared/card-values/settings';`,
    resolveDir: fileURLToPath(new URL('../src/app/', import.meta.url)),
  },
  bundle: true, write: false, format: 'esm', tsconfig: fileURLToPath(new URL('../tsconfig.json', import.meta.url)),
});
globalThis.document ??= {};
const {demoOf, waitOf, VALUE_MS, ownPlaces, ownSettings} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

const waits = (line, choice = null) => Math.round(waitOf(line, choice).ms);

test('what the page says the game waits is what a table waits', () => {
  assert.deepEqual([waits('card.move'), waits('card.move', 'fast'), waits('card.swap'), waits('card.turn'), waits('card.sort')], [MOVE_MS.slide, MOVE_MS.slide / 2, MOVE_MS.swap, MOVE_MS.flip, MOVE_MS.sort]);
  assert.equal(waits('card.shuffle'), MOVE_MS.split + MOVE_MS.weave);
  assert.deepEqual(waitOf('card.deal', null), {ms: MOVE_MS.slideOff + MOVE_MS.slide, each: true});
  assert.deepEqual(waitOf('card.deal', 'at_once'), {ms: MOVE_MS.slideOff + MOVE_MS.slide, each: false});
  assert.ok(waits('card.deal', 'fast') < 8 * waits('card.deal'));
  assert.deepEqual([waits('card.value'), waits('card.value', 'fast'), waits('card.value', 'no_waiting')], [VALUE_MS, VALUE_MS / 2, 0]);
  assert.equal(VALUE_MS, ownSettings('badge').duration);
  for (const line of ANIMATION_LINES) {
    assert.equal(waits(line.id, 'none'), 0);
    // Only what is there at once, or counts by itself, holds nothing up
    for (const choice of line.choices) assert.equal(waits(line.id, choice) === 0, ['none', 'glow', 'glide', 'no_waiting'].includes(choice), `${line.id} ${choice}`);
  }
  for (const line of ['card.gather', 'card.slam', 'card.burn', 'card.shatter']) assert.ok(waits(line) >= MOVE_MS.slide, line);
});

test('the small table keeps its cards inside, however small it is', () => {
  for (const [width, height] of [[280, 140], [300, 140], [700, 140]])
    for (const line of [...ANIMATION_LINES.map(one => one.id), 'card.gather', 'card.slam', 'card.burn', 'card.shatter']) {
      const demo = demoOf(line, null, {x: 0, y: 0, width, height});
      for (const spot of demo ? [...demo.places, ...demo.steps.flat().flatMap(move => move.cards).flatMap(card => [card.from, card.to])] : [])
        assert.ok(spot.x - spot.width / 2 >= 0 && spot.x + spot.width / 2 <= width && spot.y - spot.height / 2 >= 0 && spot.y + spot.height / 2 <= height, line);
    }
});

test('steps with a look or a sound of their own are found wherever they are', () => {
  const step = (id, ...parameters) => ({id, parameters: parameters.map(([id, value]) => ({id, value}))});
  const game = {
    rules: [
      {description: 'Deal', actions: [step(2, [1, '0'], [90, '0']), step(2, [31, '3']), {each: 'Seats', actions: [step(17, [90, 4])]}]},
      {description: 'Win', actions: [{rule: {actions: [step(3, [42, 'coin']), step(13), step(6, [42, 'coin'])]}}]},
    ],
    manualTriggers: [{name: 'Peek', actions: [step(14, [90, '2'])]}],
    cardShows: [{name: 'Health', value: 'this.Health'}, {name: 'Attack', value: 'this.Attack', duration: 0}],
  };
  assert.deepEqual(ownPlaces(game), {
    'card.move': [{pointer: '/rules/0/actions/1', where: 'Rule 1: Deal'}],
    'card.swap': [{pointer: '/rules/0/actions/2/actions/0', where: 'Rule 1: Deal'}],
    'card.shuffle': [{pointer: '/rules/1/actions/0/rule/actions/0', where: 'Rule 2: Win'}],
    'card.turn': [{pointer: '/manualTriggers/0/actions/0', where: 'Button: Peek'}],
    'card.value': [{pointer: '/cardShows/1', where: 'On the card: Attack'}],
  });
  assert.deepEqual(ownPlaces({}), {});
  const [long] = ownPlaces({rules: [{description: 'The field comes a moment later: the app takes its first pictures of the table', actions: [step(3, [90, '4'])]}]})['card.shuffle'];
  assert.equal(long.where, 'Rule 1: The field comes a moment later: the app takes its first…');
});

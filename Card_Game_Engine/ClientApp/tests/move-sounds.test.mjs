// What is heard of each move (src/app/shared/card-moves/sounds.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {card, heardOf, LANDS, LEAVES, move, MOVE_MS, planStep, ROOM, TRAVELS, weaveTicks, weaveWays} from './moves.mjs';

const heard = (moves, slower = 1) => heardOf(moves, planStep(moves, ROOM), slower).map(h => [h.sound, Math.round(h.at)]);
const names = moves => heard(moves).map(([sound]) => sound);
const SLIDE = 'card.slide', PLACE = 'card.place', GATHER = 'card.gather';

test('a plain move: it slides off, it lands', () => {
  assert.deepEqual(heard([move([card(0)])]), [[SLIDE, 0], [PLACE, MOVE_MS.slide]]);
  assert.deepEqual(heard([move([card(0)])], 1.6), [[SLIDE, 0], [PLACE, MOVE_MS.slide * 1.6]]);
});

test('every way to leave with every way to land', () => {
  // Left alone, a card that only appears where it lands fades where it lay
  const table = {
    automatic: {automatic: [SLIDE, PLACE], slides: [SLIDE, PLACE], slams: [SLIDE, PLACE], appears: []},
    slides: {automatic: [SLIDE, PLACE], slides: [SLIDE, PLACE], slams: [SLIDE, PLACE], appears: [SLIDE]},
    fades: {automatic: [], slides: [PLACE], slams: [PLACE], appears: []},
    burns: {automatic: [], slides: [PLACE], slams: [PLACE], appears: []},
    shatters: {automatic: [], slides: [PLACE], slams: [PLACE], appears: []},
  };
  for (const leaves of Object.keys(LEAVES)) {
    for (const lands of Object.keys(LANDS)) {
      assert.deepEqual(names([move([card(0, {leaves: LEAVES[leaves], lands: LANDS[lands]})])]), table[leaves]?.[lands], `${leaves}, ${lands}`);
    }
  }
});

test('a slammed card is heard as it hits the table, not when it has settled', () => {
  const moves = [move([card(0, {lands: LANDS.slams})])], ways = planStep(moves, ROOM);
  const act = [...ways.values()][0].acts[0];
  assert.deepEqual(heard(moves), [[SLIDE, 0], [PLACE, act.hits]]);
  assert.ok(act.hits < [...ways.values()][0].lands);
});

test('shown big: silent until the cards land', () => {
  const big = (look = {}) => [0, 1, 2].map(i => move([card(i, {travels: TRAVELS.shownBig, ...look})], {from: i}));
  assert.deepEqual([...new Set(names(big()))], [PLACE]);
  assert.ok(heard(big())[0][1] >= MOVE_MS.bigIn + MOVE_MS.bigStay);
  assert.deepEqual(names(big({leaves: LEAVES.burns})), []);
});

test('picked up: each card slides along, also when they burn afterwards', () => {
  const picked = (look = {}) => [0, 1, 2].map(i => move([card(i, {travels: TRAVELS.picksUp, ...look})], {from: i}));
  assert.deepEqual(names(picked()), [SLIDE, SLIDE, SLIDE, PLACE]);
  assert.deepEqual(names(picked({leaves: LEAVES.burns})), [SLIDE, SLIDE, SLIDE]);
});

test('a trick: the cards set off together and land together', () => {
  assert.deepEqual(names([0, 1, 2, 3].map(i => move([card(i)], {from: i}))), [SLIDE, PLACE]);
});

test('two cards change places: one slide, one landing', () => {
  assert.deepEqual(heard([move([card(0), card(1)], {swap: true})]), [[SLIDE, 0], [PLACE, MOVE_MS.swap]]);
});

test('a stack is heard once when it sets off and once when all of it lies there', () => {
  const cards = look => [0, 1, 2, 3, 4].map(i => card(i, look));
  const [off, down, ...more] = heard([move(cards(), {stack: true})]);
  assert.deepEqual([off, more], [[GATHER, 0], []]);
  assert.equal(down[0], PLACE);
  assert.deepEqual(names([move(cards({leaves: LEAVES.shatters}), {stack: true})]), []);
  assert.deepEqual(names([move(cards({travels: TRAVELS.shownBig}), {stack: true})]), [PLACE]);
  assert.equal(names([move(cards({travels: TRAVELS.picksUp}), {stack: true, spread: true})]).filter(name => name === SLIDE).length, 5);
});

test('a card that left on the tap was heard then', () => {
  assert.deepEqual(names([move([card(0, {}, {left: true})])]), [PLACE]);
  assert.deepEqual(names([move([card(0, {leaves: LEAVES.burns}, {left: true})])]), []);
});

test('a pile that is shuffled ticks once for each card, while that card comes in', () => {
  for (const slower of [1, 1.6, .55]) {
    for (const count of [2, 5, 12]) {
      const ways = weaveWays({x: 100, y: 100, width: 60, height: 80, rotate: 0}, count), ticks = weaveTicks(ways, slower);
      assert.equal(ticks.length, count);
      const lands = ways.map(way => way.lands * slower).sort((a, b) => a - b);
      ticks.forEach((at, i) => assert.ok(at < lands[i] && at > lands[i] - 110 * slower, `${count} cards, x${slower}: ${at} for one that lies there at ${lands[i]}`));
      assert.ok(ticks[0] > MOVE_MS.split * slower);
    }
  }
});

// What is heard of each move (src/app/shared/card-moves/sounds.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {BREAKS_AT, card, heardOf, LANDS, LEAVES, move, MOVE_MS, planStep, ROOM, TRAVELS, weaveTicks, weaveWays} from './moves.mjs';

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

// ---- v0.56: the sounds of their own (a slam, a swap, a fire, a break), once there is one. All of the above is without them

/** Nothing is left of a burning card after 84% of its time: from then on it is silent. */
const BURNT = MOVE_MS.burn * .84;
const SLAM = 'card.slam', SWAP = 'card.swap', BURN = 'card.burn', SHATTER = 'card.shatter';
const special = (moves, slower = 1, there = [SLAM, SWAP, BURN, SHATTER]) => heardOf(moves, planStep(moves, ROOM), slower, sound => there.includes(sound))
  .map(h => [h.sound, Math.round(h.at), ...(h.lasts === undefined ? [] : [Math.round(h.lasts)])]);
const acts = moves => [...planStep(moves, ROOM).values()].flatMap(way => way.acts);
const five = look => [0, 1, 2, 3, 4].map(i => card(i, look));

test('a slam has a sound of its own, exactly at the hit, at every speed', () => {
  const slam = [move([card(0, {lands: LANDS.slams})])], {hits} = acts(slam)[0];
  for (const slower of [1, 1.6, .55]) assert.deepEqual(special(slam, slower), [[SLIDE, 0], [SLAM, Math.round(hits * slower)]]);
  // Burnt first, it comes from above: heard at that hit
  const second = [move([card(0, {leaves: LEAVES.burns, lands: LANDS.slams})])], act = acts(second)[1];
  assert.deepEqual(special(second), [[BURN, 0, BURNT], [SLAM, act.wait + act.hits]]);
  // A stack hits once, as its last card does
  const stack = [move(five({lands: LANDS.slams}), {stack: true})];
  assert.deepEqual(special(stack).map(([sound]) => sound), [GATHER, SLAM]);
  assert.equal(special(stack)[1][1], Math.max(...acts(stack).map(act => act.wait + act.hits)));
});

test('two cards that swap are heard once, from their start to their end', () => {
  const pair = [move([card(0), card(1)], {swap: true})];
  for (const slower of [1, 1.6, .55]) assert.deepEqual(special(pair, slower), [[SWAP, 0, Math.round(MOVE_MS.swap * slower)]]);
  const twoPairs = [move([card(0), card(1)], {swap: true}), move([card(2), card(3)], {swap: true, from: 2})];
  assert.deepEqual(special(twoPairs), [[SWAP, 0, MOVE_MS.swap]]);
});

test('a fire is heard from the moment the card catches fire until nothing is left of it', () => {
  const one = [move([card(0, {leaves: LEAVES.burns})])];
  for (const slower of [1, 1.6, .55]) assert.deepEqual(special(one, slower), [[BURN, 0, Math.round(BURNT * slower)]]);
  // Shown big first, it burns only then
  const big = [move([card(0, {leaves: LEAVES.burns, travels: TRAVELS.shownBig})])], {wait, vanish} = acts(big)[0];
  assert.ok(vanish.at >= MOVE_MS.bigIn);
  assert.deepEqual(special(big), [[BURN, wait + vanish.at, BURNT]]);
});

test('thirteen cards that burn are one fire, from the first until the last one is gone', () => {
  for (const look of [{}, {travels: TRAVELS.shownBig}, {travels: TRAVELS.picksUp}]) {
    const thirteen = [move(Array.from({length: 13}, (_, i) => card(i, {leaves: LEAVES.burns, ...look})), {spread: true})];
    const burns = acts(thirteen).filter(act => act.vanish).map(act => act.wait + act.vanish.at);
    const [from, last] = [Math.min(...burns), Math.max(...burns)];
    const fires = special(thirteen).filter(([sound]) => sound === BURN);
    assert.equal(burns.length, 13);
    assert.deepEqual(fires, [[BURN, Math.round(from), Math.round(last + BURNT - from)]]);
  }
});

test('cards that shatter are heard as the first one breaks, once for those that break together', () => {
  const breaks = Math.round(MOVE_MS.shatter * BREAKS_AT), one = [move([card(0, {leaves: LEAVES.shatters})])];
  assert.deepEqual(special(one), [[SHATTER, breaks]]);
  assert.deepEqual(special(one, 1.6), [[SHATTER, Math.round(MOVE_MS.shatter * BREAKS_AT * 1.6)]]);
  assert.deepEqual(special([move(five({leaves: LEAVES.shatters}))]), [[SHATTER, breaks]]);
});

test('without a sound of its own it is heard as before: each of them by itself', () => {
  const slam = [move([card(0, {lands: LANDS.slams})])], pair = [move([card(0), card(1)], {swap: true})];
  const burns = [move([card(0, {leaves: LEAVES.burns})])], breaks = [move([card(0, {leaves: LEAVES.shatters})])];
  const others = without => [SLAM, SWAP, BURN, SHATTER].filter(sound => sound !== without);
  assert.deepEqual(special(slam, 1, others(SLAM)), heard(slam));
  assert.deepEqual(special(pair, 1, others(SWAP)), heard(pair));
  assert.deepEqual([special(burns, 1, others(BURN)), special(breaks, 1, others(SHATTER))], [[], []]);
});

// ---- v0.60: a sound the step names

const named = (moves, has = () => true, slower = 1) => heardOf(moves, planStep(moves, ROOM), slower, has).map(h => [h.sound, Math.round(h.at), h.named]);
const ofIts = heard => heard.filter(([, , name]) => name);
const own = (look, more = {}) => [move([card(0, look)], {sound: 'thunder', ...more})];

test('it is heard instead of the slam, else the fire or the break, else the landing, at that very moment', () => {
  const slam = own({lands: LANDS.slams}), hits = Math.round(acts(slam)[0].hits);
  assert.deepEqual(named(slam), [[SLIDE, 0, undefined], [SLAM, hits, 'thunder']]);
  assert.deepEqual(named(slam, () => true, 1.6)[1], [SLAM, Math.round(acts(slam)[0].hits * 1.6), 'thunder']);
  assert.deepEqual(named(own({leaves: LEAVES.burns})), [[BURN, 0, 'thunder']]);
  assert.deepEqual(named(own({leaves: LEAVES.shatters})), [[SHATTER, Math.round(MOVE_MS.shatter * BREAKS_AT), 'thunder']]);
  assert.deepEqual(named(own({})), [[SLIDE, 0, undefined], [PLACE, MOVE_MS.slide, 'thunder']]);
  // Both: the slam has it, the fire keeps its usual one
  assert.deepEqual(named(own({leaves: LEAVES.burns, lands: LANDS.slams})).map(([sound, , name]) => [sound, name]), [[BURN, undefined], [SLAM, 'thunder']]);
  assert.deepEqual(named(own({leaves: LEAVES.burns, lands: LANDS.slides})).map(([sound, , name]) => [sound, name]), [[BURN, 'thunder'], [PLACE, undefined]]);
});

test('with every look it is heard, and never twice for one card', () => {
  for (const leaves of Object.values(LEAVES)) {
    for (const travels of Object.values(TRAVELS)) {
      for (const lands of Object.values(LANDS)) assert.equal(ofIts(named(own({leaves, travels, lands}))).length, 1, `${leaves} ${travels} ${lands}`);
    }
  }
  // A card that is just there is heard as it comes in
  const appears = own({lands: LANDS.appears});
  assert.deepEqual(ofIts(named(appears)), [[PLACE, Math.round(acts(appears).at(-1).wait), 'thunder']]);
});

test('two cards that swap: once, as they set off, and nothing else', () => {
  const swap = [move([card(0), card(1)], {swap: true, sound: 'thunder'})];
  for (const has of [() => true, name => name === 'thunder']) assert.deepEqual(named(swap, has), [[SWAP, 0, 'thunder']]);
});

test('many cards: a stack and a fire once, cards that land one after the other never as a patter', () => {
  assert.equal(ofIts(named([move(five({}), {stack: true, sound: 'thunder'})])).length, 1);
  assert.equal(ofIts(named([move(five({leaves: LEAVES.burns}), {sound: 'thunder'})])).length, 1);
  const times = ofIts(named([move(five({}), {spread: true, ownPlaces: true, sound: 'thunder'})])).map(([, at]) => at);
  assert.ok(times.length > 1 && times.length < 5, `${times}`);
  times.slice(1).forEach((at, i) => assert.ok(at - times[i] >= 120, `${times}`));
});

test('a sound that is not there yet changes nothing', () => {
  for (const look of [{}, {lands: LANDS.slams}, {leaves: LEAVES.burns}]) {
    assert.deepEqual(named(own(look), name => name !== 'thunder'), named([move([card(0, look)])]));
  }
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

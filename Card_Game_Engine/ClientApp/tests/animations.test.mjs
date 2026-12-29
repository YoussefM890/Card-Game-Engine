// How a game shows what its cards do (src/app/shared/card-moves/animations.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {readFileSync, writeFileSync} from 'node:fs';
import {test} from 'node:test';
import {ANIMATION_LINES, card, heardOf, heardStill, LANDS, LEAVES, move, MOVE_MS, normalizeAnimations, planStep, ROOM, shareOf, SHOWN, sortedAsChosen, TRAVELS} from './moves.mjs';

const lasts = (moves, ways = planStep(moves, ROOM)) => Math.max(...[...ways.values()].map(way => way.lands));
const LOOKS = [{}, {lands: LANDS.slams}, {leaves: LEAVES.burns}, {leaves: LEAVES.fades, lands: LANDS.appears}, {travels: TRAVELS.picksUp}, {travels: TRAVELS.shownBig}, {travels: TRAVELS.shownBig, leaves: LEAVES.burns}];
const six = (look, more) => [0, 1, 2, 3, 4, 5].map(i => move([card(i, look)], {from: i, ...more}));
// A board of 64 cells laid out from one pile
const board = more => Array.from({length: 64}, (_, i) => move([card(0, {}, {offPile: true, place: i})], {to: 100 + i, ...more}));

test('fast: the same way in half the time, whatever the cards do', () => {
  for (const look of LOOKS) {
    const usual = six(look), fast = usual.map(one => ({...one, animation: SHOWN.fast})), [a, b] = [usual, fast].map(moves => planStep(moves, ROOM));
    for (const one of a.keys()) {
      const [slow, quick] = [a.get(one), b.get(one)];
      assert.equal(quick.acts.length, slow.acts.length);
      assert.ok(Math.abs(quick.lands * 2 - slow.lands) < .01, JSON.stringify(look));
      slow.acts.forEach((act, i) => {
        assert.ok(Math.abs(quick.acts[i].wait * 2 - act.wait) < .01);
        if (act.hits !== null) assert.ok(Math.abs(quick.acts[i].hits * 2 - act.hits) < .01);
        assert.deepEqual(quick.acts[i].legs.map(({ms, path, ...leg}) => leg), act.legs.map(({ms, path, ...leg}) => leg), 'the same places');
      });
    }
    // A sound still falls on what is seen
    const heard = moves => heardOf(moves, planStep(moves, ROOM), 1, () => true);
    if (Object.keys(look).length) heard(fast).forEach(one => assert.ok(one.at + (one.lasts ?? 0) <= lasts(fast) + 1, JSON.stringify([look, one])));
  }
});

test('all at once: every card sets off in the same moment and takes as long as one', () => {
  const at = planStep(board({animation: SHOWN.atOnce}), ROOM);
  assert.ok([...at.values()].every(way => way.acts[0].wait === 0 && way.lands === MOVE_MS.slideOff + MOVE_MS.slide));
  assert.ok(lasts(board()) > 1900);
});

test('moves shown in different ways in one step begin together and keep their own time', () => {
  const [usual, fast] = [move([card(0)]), move([card(1)], {from: 2, to: 8, animation: SHOWN.fast})], ways = planStep([usual, fast], ROOM);
  assert.equal(ways.get(usual.cards[0]).lands, MOVE_MS.slide);
  assert.equal(ways.get(fast.cards[0]).lands, MOVE_MS.slide / 2);
});

test('a step takes as long as animation-times.json says (the server counts on the same: MoveLooksTests)', () => {
  const file = new URL('./animation-times.json', import.meta.url);
  const times = Object.fromEntries(['fast', 'atOnce'].map(name => {
    const more = {animation: SHOWN[name]};
    return [name, [
      [move([card(0, {}, {offPile: true})], more)], board(more), six({}, more),
      [13, 5].map((count, hand) => move(Array.from({length: count}, (_, i) => card(0, {}, {place: i, offPile: true})), {to: hand, ownPlaces: true, dealt: true, ...more})),
    ].map(moves => Math.round(lasts(moves)))];
  }));
  if (process.env.UPDATE) writeFileSync(file, `{\n${Object.entries(times).map(([name, ms]) => `  "${name}": [${ms.join(', ')}]`).join(',\n')}\n}\n`);
  assert.deepEqual(times, JSON.parse(readFileSync(file, 'utf8')));
  assert.deepEqual([undefined, 0, ...Object.values(SHOWN)].map(shareOf), [1, 1, 1, .5, 0, 0, 1, 0]);
});

test('a deal with a sound of its own is heard once, and only then', () => {
  const deal = [move([card(0), card(0)], {to: 1, sound: 'card.deal'}), move([card(0)], {to: 2, hushed: true}), move([card(0)], {to: 3, hushed: true})];
  const heard = has => heardOf(deal, planStep(deal, ROOM), 1, has);
  assert.deepEqual(heard(name => name === 'card.deal').map(({sound, at}) => [sound, at]), [['card.deal', 0]]);
  // Its file is gone: they are heard as cards that move
  assert.ok(heard(() => false).length > 2 && heard(() => false).every(one => ['card.slide', 'card.place'].includes(one.sound)));
});

test('cards that are simply there are heard once', () => {
  assert.deepEqual(heardStill([{}, {}, {}]), [{sound: 'card.place', named: undefined}]);
  assert.deepEqual(heardStill([{sound: 'coin'}, {sound: 'coin'}, {swap: true}]).map(one => [one.sound, one.named]), [['card.place', 'coin'], ['card.swap', undefined]]);
  const deal = [{sound: 'card.deal'}, {hushed: true}, {hushed: true}];
  assert.deepEqual(heardStill(deal, name => name === 'card.deal'), [{sound: 'card.deal'}]);
  assert.deepEqual(heardStill(deal).map(one => [one.sound, one.named]), [['card.place', undefined]]);
  assert.deepEqual(heardStill([]), []);
});

test('a game file keeps only what the cards do and the ways there are', () => {
  for (const line of ANIMATION_LINES) for (const choice of line.choices) assert.deepEqual(normalizeAnimations({[line.id]: choice}), {[line.id]: choice});
  assert.deepEqual(normalizeAnimations({'card.move': 'none', 'card.swap': 'glow', 'card.fly': 'none', 'card.deal': 3}), {'card.move': 'none'});
  for (const nothing of [null, undefined, 'none', [], {}, {'card.move': 'slide'}]) assert.equal(normalizeAnimations(nothing), null);
});

test('cards put in order are played as a step of their own only as the maker chose', () => {
  assert.equal(sortedAsChosen({sorted: true, sorting: 0, sortSound: null}, {'card.place': 'coin'}), false, 'a game that says nothing: as before');
  assert.equal(sortedAsChosen({sorted: false, sorting: SHOWN.none}, {'card.sort': 'coin'}), false, 'nothing is put in order');
  for (const [step, sounds] of [[{sorting: SHOWN.none}], [{sorting: SHOWN.fast}, {}], [{sortSound: 'coin'}, null], [{sorting: 0}, {'card.sort': 'coin'}]])
    assert.equal(sortedAsChosen({sorted: true, ...step}, sounds), true);
});

// How cards move (src/app/shared/card-moves/moves.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {readFileSync, writeFileSync} from 'node:fs';
import {test} from 'node:test';
import {card, darkness, endOf, fillHand, FLYING, LANDS, LEAVES, meant, move, MOVE_MS, planStep, ROOM, spot, TRAVELS, waiting, weaveWays} from './moves.mjs';

const every = ['leaves', 'travels', 'lands'].reduce((looks, key) =>
  looks.flatMap(look => Object.values({leaves: LEAVES, travels: TRAVELS, lands: LANDS}[key]).map(value => ({...look, [key]: value}))), [{}]);
const planned = moves => { const ways = planStep(moves, ROOM); return {ways, waits: waiting(moves, ways)}; };

test('cards that lie open are drawn until they set off, whatever they do then', () => {
  assert.equal(every.length, 80);
  for (const look of every) {
    // From one spread-out cell, and each from a place of its own (the builder's small table)
    for (const moves of [[move([0, 1, 2].map(place => card(place, look, {place})), {spread: true})], [0, 1, 2].map(i => move([card(i, look)], {from: i, spread: true}))]) {
      const {ways, waits} = planned(moves);
      for (const [one, way] of ways) {
        assert.notEqual(waits.get(one), null, JSON.stringify(look));
        assert.ok(way.acts[0].wait === 0 || waits.get(one) < FLYING, 'a card that waits lies under those that fly');
      }
    }
  }
});

test('a face-up pile never shows a back: its top card lies over those that go from under it', () => {
  for (const look of every) {
    // Landing order: the top card last
    const cards = [2, 1, 0].map(place => card(0, look, {place})), {ways, waits} = planned([move(cards)]);
    const [low, middle, top] = cards, goes = one => ways.get(one).acts[0].wait;
    if (goes(low) < goes(top)) {
      assert.notEqual(waits.get(top), null, JSON.stringify(look));
      for (const under of [low, middle]) assert.ok(waits.get(top) >= FLYING + ways.get(under).over, JSON.stringify(look));
    } else {
      assert.ok(ways.get(top).over > ways.get(low).over, JSON.stringify(look));
    }
  }
});

test('what appears on a pile comes in as one card, as late as the last of them', () => {
  for (const look of every.filter(look => meant(look).lands === LANDS.appears)) {
    const cards = [2, 1, 0].map(place => card(0, look, {place})), {ways} = planned([move(cards)]), way = one => ways.get(one);
    assert.equal(new Set(cards.map(one => way(one).lands)).size, 1, JSON.stringify(look));
    for (const one of cards) assert.ok(way(one).acts[1].wait >= way(one).acts[0].wait + way(one).acts[0].vanish.at + way(one).acts[0].vanish.ms - 1);
    assert.deepEqual(cards.map(one => way(one).acts[1].unseen), [true, true, false], 'only the card that ends on top is seen coming in');
  }
});

test('a pile is picked up in one go, and its top card is the one that picks up', () => {
  const pile = [2, 1, 0].map(place => card(0, {travels: TRAVELS.picksUp}, {place})), other = card(3, {travels: TRAVELS.picksUp});
  const {ways} = planned([move(pile, {from: 1}), move([other], {from: 2})]), goes = one => ways.get(one).acts[0].wait;
  assert.equal(goes(pile[2]), 0);
  assert.equal(goes(pile[0]), goes(pile[1]));
  assert.ok(goes(other) > goes(pile[0]));
  // Taken by another card: together too
  const taken = planned([move([card(3, {travels: TRAVELS.picksUp})], {from: 2}), move(pile, {from: 1})]).ways;
  assert.equal(new Set(pile.map(one => taken.get(one).acts[0].wait)).size, 1);
});

test('the card the server names picks up the others, wherever it stands in the list', () => {
  const cards = [0, 1, 2].map(i => card(i, {travels: TRAVELS.picksUp}, {picks: i === 1})), {ways} = planned(cards.map((one, i) => move([one], {from: i})));
  assert.deepEqual(cards.map(one => ways.get(one).acts[0].wait === 0), [false, true, false]);
});

test('cards that left on the tap fly on at once and are never out of sight', () => {
  for (const look of every) {
    for (const count of [3, 12]) {
      const cards = Array.from({length: count}, (_, i) => card(i, look, {left: true, offPile: false})), {ways, waits} = planned(cards.map((one, i) => move([one], {from: i})));
      for (const one of cards) {
        assert.ok(waits.get(one) >= FLYING, JSON.stringify(look));
        if (look.travels !== TRAVELS.picksUp) assert.equal(ways.get(one).acts[0].wait, 0, JSON.stringify(look));
      }
    }
  }
});

test('shown big: in the middle of the table, wherever the table stands, and inside it', () => {
  for (const room of [ROOM, {x: 18, y: 82, width: 1576, height: 900}, {x: 4, y: 4, width: 382, height: 836}, {x: 4, y: 4, width: 836, height: 382}]) {
    for (const count of [1, 2, 6, 12, 13, 20]) {
      const cards = Array.from({length: count}, (_, i) => card(i, {travels: TRAVELS.shownBig}));
      const ways = planStep(cards.map((one, i) => move([one], {from: i})), room), acts = cards.map(one => ways.get(one).acts[0]);
      // (they sway a little: seen when all of them are up, before the first one goes on)
      const seen = acts.map(({legs: [up]}) => up.path(acts[0].legs[0].ms / up.ms));
      const sides = [Math.min(...seen.map(p => p.x - p.width / 2)), Math.max(...seen.map(p => p.x + p.width / 2)),
        Math.min(...seen.map(p => p.y - p.width * 2 / 3)), Math.max(...seen.map(p => p.y + p.width * 2 / 3))];
      assert.ok(Math.abs((sides[0] + sides[1]) / 2 - room.x - room.width / 2) < room.width * .08, `${count} across`);
      assert.ok(Math.abs((sides[2] + sides[3]) / 2 - room.y - room.height / 2) < room.height * .05, `${count} down`);
      assert.ok(sides[0] >= room.x && sides[1] <= room.x + room.width && sides[2] >= room.y && sides[3] <= room.y + room.height, `${count} inside`);
    }
  }
});

test('shown big: a card keeps to one way, from where it lies to where it lands, without a jump', () => {
  for (const look of every.filter(look => look.travels === TRAVELS.shownBig)) {
    const cards = Array.from({length: 6}, (_, i) => card(i, look, {to: {...spot(600, 200), width: 40}})), ways = planStep(cards.map((one, i) => move([one], {from: i})), ROOM);
    for (const one of cards) {
      const {acts, lands} = ways.get(one), last = acts[acts.length - 1], up = acts[0].legs[0].path(0);
      for (const key of ['x', 'y', 'width']) assert.ok(Math.abs(up[key] - acts[0].start[key]) < 1, `${key} ${JSON.stringify(look)}`);
      const there = endOf(last.start, last.legs);
      for (const key of ['x', 'y', 'width']) assert.ok(Math.abs(there[key] - one.to[key]) < 1, `${key} ${JSON.stringify(look)}`);
      assert.ok(Math.abs(last.wait + last.legs.reduce((sum, leg) => sum + leg.ms, 0) - lands) < 1);
      // One stretch of the way ends where the next one begins
      const held = acts[0].legs.filter(leg => leg.path);
      held.slice(1).forEach((leg, i) => { for (const key of ['x', 'y', 'width', 'rx', 'ry']) assert.ok(Math.abs(held[i].path(1)[key] - leg.path(0)[key]) < 1, `${key} ${JSON.stringify(look)}`); });
    }
  }
});

test('the table is dark only behind cards that are held up, and light again when the last one lies', () => {
  for (const look of every) {
    const ways = [...planStep([0, 1, 2].map(i => move([card(i, look)], {from: i})), ROOM).values()], dark = darkness(ways);
    if (look.travels !== TRAVELS.shownBig) { assert.equal(dark, null); continue; }
    assert.ok(dark.from <= dark.full && dark.full < dark.until && dark.until < dark.ends, JSON.stringify(look));
    assert.ok(dark.ends <= Math.max(...ways.map(way => way.lands)) + 1, JSON.stringify(look));
  }
});

test('cards that burn together: each knows which one it is, however they got there', () => {
  for (const travels of Object.values(TRAVELS)) {
    const ways = planStep(Array.from({length: 6}, (_, i) => move([card(i, {leaves: LEAVES.burns, travels})], {from: i})), ROOM);
    const fires = [...ways.values()].map(way => way.acts[0].vanish);
    assert.deepEqual(fires.map(fire => fire.nth).sort(), [0, 1, 2, 3, 4, 5]);
    assert.ok(fires.every(fire => fire.of === 6 && fire.ms === MOVE_MS.burn));
  }
});

test('a step takes as long as step-times.json says (the server counts on the same: MoveLooksTests)', () => {
  const file = new URL('./step-times.json', import.meta.url), times = {};
  for (const look of every) {
    const lasts = moves => Math.round(Math.max(...[...planStep(moves, ROOM).values()].map(way => way.lands)));
    times[`${look.leaves} ${look.travels} ${look.lands}`] = [
      lasts([move([card(0, look, {offPile: true})])]),
      lasts([0, 1, 2, 3, 4, 5].map(i => move([card(i, look)], {from: i}))),
      lasts([move(Array.from({length: 13}, (_, i) => card(i, look, {place: 12 - i})), {spread: true})]),
      // Dealt to two hands that were empty, 13 cards to one and 5 to the other
      lasts([13, 5].map((count, hand) => move(Array.from({length: count}, (_, i) => card(0, look, {place: i, offPile: true})), {to: hand, ownPlaces: true, dealt: true}))),
      // Ten piles give a card each to one pile
      lasts(Array.from({length: 10}, (_, i) => move([card(i, look, {offPile: true})], {from: i}))),
    ];
  }
  // (after a change of the times: UPDATE=1 npm test, then the engine tests)
  if (process.env.UPDATE) writeFileSync(file, `{\n${Object.entries(times).map(([look, ms]) => `  "${look}": [${ms.join(', ')}]`).join(',\n')}\n}\n`);
  assert.deepEqual(times, JSON.parse(readFileSync(file, 'utf8')));
});

test('dealing: a card for each hand, then the next round, and a big deal takes no longer than its budget', () => {
  const deal = (hands, each) => hands.map(to => move(Array.from({length: each}, () => card(0)), {to, ownPlaces: true, dealt: true}));
  const goes = moves => { const ways = planStep(moves, ROOM); return moves.map(one => one.cards.map(card => Math.round(ways.get(card).acts[0].wait))); };
  assert.deepEqual(goes(deal([1, 2, 3], 2)), [[0, 390], [130, 520], [260, 650]]);
  // Card by card, as another rule may deal
  assert.deepEqual(goes([1, 2, 1, 2].flatMap(to => deal([to], 1))), [[0], [130], [260], [390]]);
  assert.ok(Math.max(...goes(deal([1, 2, 3, 4], 13)).flat()) <= MOVE_MS.dealBudget);
  // A hand of the same deal that holds cards already keeps the same pace; any other step goes on as it did
  assert.deepEqual(goes([...deal([1], 2), move([card(0), card(0)], {to: 2, ownPlaces: true})]), [[0, 260], [130, 390]]);
  assert.deepEqual(goes([1, 2].map(to => move([card(0)], {to, ownPlaces: true}))), [[0], [70]]);
});

test('a hand that is dealt: each card lands where it belongs by then, the others make room, the last place is its own', () => {
  const fan = Array.from({length: 5}, (_, i) => ({...spot(100 + i * 20, 300 - i), rotate: i * 4}));
  // The newest card lies on top (place 0), at the right end: the hand grows to the right around its middle
  const right = fillHand([4, 3, 2, 1, 0].map((place, nth) => ({to: fan[4 - place], place, lands: 500 + nth * 100})));
  assert.deepEqual(right.map(card => card[0].x), [140, 150, 160, 170, 180]);
  assert.deepEqual(right[0].map(({at, x}) => [at, x]), [[500, 140], [600, 130], [700, 120], [800, 110], [900, 100]]);
  // Sorted as they come: one lands between two others, and all of them lie side by side at every moment
  const mixed = [2, 0, 4, 1, 3], cards = fillHand(mixed.map((place, nth) => ({to: fan[place], place, lands: 500 + nth * 100})));
  cards.forEach((card, i) => assert.deepEqual([card.at(-1).x, card.at(-1).y, card.at(-1).rotate], [fan[mixed[i]].x, fan[mixed[i]].y, fan[mixed[i]].rotate]));
  for (const at of [500, 600, 700, 800, 900]) {
    const xs = cards.map((card, i) => [mixed[i], card.find(place => place.at === at)?.x]).filter(([, x]) => x !== undefined).sort((a, b) => a[0] - b[0]).map(([, x]) => x);
    xs.slice(1).forEach((x, i) => assert.ok(Math.abs(x - xs[i] - 20) < .01, `${at}`));
    assert.ok(Math.abs((xs[0] + xs.at(-1)) / 2 - 140) < .01, 'around the middle');
  }
  // All at once (one stack), and in two lines: straight to their own places
  assert.ok(fillHand(fan.map((to, place) => ({to, place, lands: 700}))).every((card, i) => card.length === 1 && card[0].x === fan[i].x));
  const lines = [0, 1, 2, 3, 4, 5].map(i => spot(100 + i % 3 * 60, 200 + (i > 2 ? 90 : 0)));
  assert.ok(fillHand(lines.map((to, place) => ({to, place, lands: 500 + place * 100}))).every((card, i) => card.length === 1 && card[0].x === lines[i].x));
});

test('the halves of a shuffled pile stay on the table', () => {
  const room = {x: 300, y: 80, width: 700, height: 600};
  for (const x of [335, 650, 965]) {
    for (const way of weaveWays(spot(x, 300), 12, room)) {
      const apart = endOf(way.acts[0].start, way.acts[0].legs.slice(0, 1));
      assert.ok(apart.x - 30 >= room.x && apart.x + 30 <= room.x + room.width, `${x}`);
    }
  }
});

test('what "automatic" comes to beside the other choices is how the cards move', () => {
  const A = {leaves: 0, travels: 0, lands: 0};
  assert.deepEqual(meant({}), A);
  assert.deepEqual(meant({leaves: LEAVES.slides, lands: LANDS.slams}), {leaves: LEAVES.slides, travels: 0, lands: LANDS.slams});
  assert.deepEqual(meant({lands: LANDS.appears}), {leaves: LEAVES.fades, travels: TRAVELS.each, lands: LANDS.appears});
  assert.deepEqual(meant({leaves: LEAVES.burns}), {leaves: LEAVES.burns, travels: TRAVELS.each, lands: LANDS.appears});
  assert.deepEqual(meant({leaves: LEAVES.burns, travels: TRAVELS.shownBig}), {leaves: LEAVES.burns, travels: TRAVELS.shownBig, lands: LANDS.appears});
  for (const look of every) {
    const drawn = leg => leg.path ? {ms: leg.ms, path: [0, .3, .7, 1].map(leg.path)} : leg;
    const ways = one => [...planStep([0, 1, 2].map(i => move([card(i, one)], {from: i})), ROOM).values()]
      .map(way => ({...way, acts: way.acts.map(act => ({...act, legs: act.legs.map(drawn)}))}));
    assert.deepEqual(ways(meant(look)), ways(look), JSON.stringify(look));
  }
});

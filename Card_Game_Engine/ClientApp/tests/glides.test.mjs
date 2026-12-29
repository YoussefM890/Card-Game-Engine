// v0.61: cards that glide from step to step of a timer (src/app/play-game/namespace/glides.ts), on a board of squares 100 wide. Run: npm test
import {strict as assert} from 'node:assert';
import {beforeEach, test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const made = await build({
  stdin: {
    contents: `export * from './play-game/namespace/glides'; export {GLIDE_MS} from './shared/card-moves/timing'; export {boxesOf} from './play-game/namespace/cards-on-board';`,
    resolveDir: fileURLToPath(new URL('../src/app/', import.meta.url)),
  }, bundle: true, write: false, format: 'esm',
});
const {GLIDE_MS, Glides, boxesOf, placeAt, wayMs} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

// ---- a page just big enough: a clock moved by hand, squares in a row, on each the cards that are seen of a pile

let now = 0, frames = [];
Object.defineProperty(globalThis, 'performance', {value: {now: () => now}, configurable: true});
globalThis.requestAnimationFrame = done => frames.push(done);
globalThis.getComputedStyle = () => ({translate: 'none'});
beforeEach(() => { now = 1000; frames = []; });

class El {
  dataset = {};
  style = {};
  runs = [];
  children = [];
  /** Of a square: the cards that show through the top one. */
  under = [];
  constructor(x, width = 100) { Object.assign(this, {x, offsetWidth: width, offsetHeight: width * 4 / 3}); }
  getBoundingClientRect() { return {left: this.x, top: 0, width: this.offsetWidth, height: this.offsetHeight}; }
  querySelector(what) {
    if (what.includes('.placed')) return null; // (no spread-out cells here)
    const nth = what.match(/\.under > app-card:nth-of-type\((\d+)\)/)?.[1];
    return (nth ? this.under[nth - 1] : this.children.find(one => !('under' in one.dataset))) ?? null;
  }
  querySelectorAll() { return this.children.filter(one => 'under' in one.dataset); }
  get firstChild() { return this.children[0] ?? null; }
  insertBefore(el) { this.children.unshift(el); el.parent = this; }
  remove() { this.parent.children = this.parent.children.filter(one => one !== this); }
  setAttribute() {}
  cloneNode() { return Object.assign(new El(this.x, this.offsetWidth), {card: this.card}); }
  animate(frames, timing) {
    const run = {frames, timing, startTime: null, cancelled: false, cancel() { this.cancelled = true; }, ready: new Promise(() => undefined), finished: new Promise(() => undefined)};
    this.runs.push(run);
    return run;
  }
}

/** Squares 0 to 9; card 7 lies on `at`. `put`: these cards are what is seen on a square now, from the top down. */
function table(at) {
  const cells = Array.from({length: 10}, (_, i) => Object.assign(new El(i * 100), {dataset: {cellId: `${i}`}}));
  const piles = cells.map(() => []), drawn = (place, card) => Object.assign(new El(place * 100), {card});
  const put = (place, ...cards) => {
    const [top, ...under] = piles[place] = cards;
    cells[place].children = [...cells[place].children.filter(one => 'under' in one.dataset), ...(top === undefined ? [] : [drawn(place, top)])];
    cells[place].under = under.map(card => drawn(place, card));
  };
  const lay = place => {
    cells.forEach((_, one) => put(one));
    put(place, 7);
  };
  lay(at);
  const lies = id => ({id, topCard: piles[id].length ? {id: piles[id][0]} : null, under: piles[id].length > 1 ? piles[id].slice(1).map(card => ({id: card})) : null, count: piles[id].length});
  return {cells, lay, put, lies, board: {el: new El(0, 1000), cell: id => cells[id], lies, taken: () => null}, card: place => cells[place].children.at(-1)};
}
/** What is drawn on a square, from the bottom up: "(7)" was there before and only stays until it is covered, "7>" glides. */
const look = ({cells}, place) => [...cells[place].under.toReversed(), ...cells[place].children]
  .map(one => 'under' in one.dataset ? `(${one.card})` : one.runs.some(run => !run.cancelled) ? `${one.card}>` : `${one.card}`).join(' ');

const glide = (from, to, glideMs = 300, card = 7) => ({kind: 0, step: 1, from, to, count: 1, cards: null, card: card ? {id: card} : null, places: [0], animation: 6, glideMs});
const step = (glides, t, updates, {behind = 0, goesOn = true, draws = 0} = {}) => {
  const go = glides.leave(updates, t.board, 1, behind, goesOn);
  now += draws;
  t.lay(updates.flat().at(-1).to);
  go();
  const run = t.card(updates.flat().at(-1).to).runs[0];
  run.startTime ??= now;
  return run;
};
/** Where it is seen at a moment, in squares, by what the browser was told. */
const seen = (run, place, at) => {
  const part = (at - run.startTime) / run.timing.duration, i = Math.max(1, run.frames.findIndex(frame => frame.offset >= part)), [a, b] = [run.frames[i - 1], run.frames[i]];
  const x = frame => parseFloat(frame.translate.match(/\+ (-?[\d.]+)%/)[1]) / 100;
  return +(place + x(a) + (x(b) - x(a)) * (part - a.offset) / (b.offset - a.offset)).toFixed(2);
};

test('a card goes evenly from its old place to its new one, as long as the timer runs', () => {
  const t = table(2), run = step(new Glides(), t, [[glide(2, 3)]]);
  assert.deepEqual([run.timing.duration, run.timing.easing], [300, 'linear']);
  assert.deepEqual([1000, 1075, 1150, 1300].map(at => seen(run, 3, at)), [2, 2.25, 2.5, 3]);
  // No timer moved it: the usual time, as fast as the game's cards go
  assert.equal(step(new Glides(), table(2), [[glide(2, 3, 0)]]).timing.duration, GLIDE_MS);
});

test('the next step is added to the one it is on: no stop and no jump, however long the drawing took', () => {
  for (const draws of [0, 20, 45]) {
    now = 1000;
    const t = table(2), glides = new Glides(), first = step(glides, t, [[glide(2, 3)]]);
    now = 1260;
    const second = step(glides, t, [[glide(3, 4)]], {draws});
    assert.ok(first.cancelled);
    assert.equal(second.startTime, 1000, 'it keeps the clock of the way it is on');
    assert.deepEqual([1290, 1300, 1450, 1600].map(at => seen(second, 4, at)), [2.97, 3, 3.5, 4], `drawn in ${draws} ms`);
  }
});

test('a step that comes too late sets off where the card stands', () => {
  const t = table(2), glides = new Glides();
  step(glides, t, [[glide(2, 3)]]);
  now = 1400;
  const second = step(glides, t, [[glide(3, 4)]]);
  assert.deepEqual([second.startTime, seen(second, 4, 1400), seen(second, 4, 1700)], [1400, 3, 4]);
});

test('two steps drawn as one go over the square between them', () => {
  const run = step(new Glides(), table(2), [[glide(2, 3)], [glide(3, 4)]]);
  assert.equal(run.frames.length, 3);
  assert.equal(seen(run, 4, run.startTime + run.timing.duration * run.frames[1].offset), 3);
  // Both steps' time, less what it gives back: it is a whole step behind
  assert.equal(run.timing.duration, wayMs(300, 300) * 2);
});

test('what is late is given back a little at a time, faster when it is much', () => {
  assert.deepEqual([0, 40, 50, 100, 150, 151, 1000].map(behind => wayMs(300, behind)), [300, 300, 290, 285, 285, 240, 240]);
  assert.deepEqual([-10, 0, 5, 10, 15, 20, 40].map(at => placeAt([{x: 0, y: 0, width: 1, at: 0}, {x: 1, y: 0, width: 1, at: 10}, {x: 1, y: 2, width: 1, at: 20}], at)).map(p => [p.x, p.y]),
    [[0, 0], [0, 0], [.5, 0], [1, 0], [1, 1], [1, 2], [1, 2]]);
});

test('the next table waits only for the card it lets go on', () => {
  const glides = new Glides(), t = table(2);
  assert.equal(glides.wait([glide(2, 3)], false), 0, 'nothing is on its way');
  step(glides, t, [[glide(2, 3)]]);
  assert.ok(glides.wait([glide(3, 4)], false) > 200 && glides.wait([glide(3, 4)], false) < 300);
  assert.equal(glides.wait([glide(3, 4, 0)], false), 0, 'a tap moved it: at once');
  assert.equal(glides.wait([glide(8, 9)], false), 0, 'another card');
  assert.equal(glides.wait([], true), 0, 'nothing to see in it, and time enough');
  now = 1260;
  assert.ok(glides.wait([], true) > 0, 'nothing to see in it, and the next step is due: that one is drawn on time');
});

test('a card that is moved again by a tap turns off from where it is seen', () => {
  const t = table(2), glides = new Glides();
  step(glides, t, [[glide(2, 3)]]);
  now = 1150;
  const second = step(glides, t, [[glide(3, 5, 0)]], {goesOn: false});
  assert.ok(Math.abs(seen(second, 5, second.startTime) - 2.6) < .1, 'half way to 3 (a little further: when it will be drawn)');
  assert.equal(seen(second, 5, second.startTime + 300), 5);
});

/** Cards glide while the table changes from these piles to those. */
const change = (t, motions, before, after, glides = new Glides()) => {
  Object.entries(before).forEach(([place, cards]) => t.put(+place, ...cards));
  const go = glides.leave([motions], t.board, 1, 0, true);
  Object.entries(after).forEach(([place, cards]) => t.put(+place, ...cards));
  go();
  return glides;
};

test('what lay on the new place is seen until the card covers it, and a card that is gone glides no more', () => {
  const t = table(2), glides = change(t, [glide(2, 3)], {3: [8]}, {2: [], 3: [7]});
  assert.equal(look(t, 3), '(8) 7>');
  assert.ok('glides' in t.cells[3].dataset);
  glides.keep([t.lies(3)]);
  assert.equal(look(t, 3), '(8) 7>', 'the same table again: it goes on');
  glides.keep([{id: 3, topCard: {id: 8}}]);
  assert.deepEqual([look(t, 3), 'glides' in t.cells[3].dataset], ['7', false]);
});

test('a place it has yet to come to is seen as it was until then', () => {
  // The next step is drawn 40 ms before the card is on 3: the 8 it is about to cover stays, the 9 put there now is not seen yet
  const t = table(2), glides = change(t, [glide(2, 3)], {3: [8]}, {2: [], 3: [7]});
  t.card(3).runs[0].startTime = 1000;
  now = 1260;
  change(t, [glide(3, 4)], {}, {3: [9], 4: [7]}, glides);
  const [old, piece] = t.cells[3].children, until = el => el.runs.at(-1).startTime + el.runs.at(-1).timing.duration;
  assert.deepEqual([old.card, 'under' in old.dataset, piece.card, t.cells[3].children.length], [8, true, 9, 2]);
  assert.deepEqual([until(old), until(piece)], [1300, 1300], 'to the moment the card is there');
  assert.deepEqual(piece.runs[0].frames, [{opacity: 0}, {opacity: 0}]);
  glides.land();
  assert.equal(look(t, 3), '9');
  // What lies there still, or shows through the card, is neither hidden nor drawn twice
  const same = table(2), on = change(same, [glide(2, 3)], {3: [8, 5]}, {2: [], 3: [7, 8, 5]});
  same.card(3).runs[0].startTime = 1260;
  now = 1520;
  change(same, [glide(3, 4)], {}, {3: [8, 5], 4: [7]}, on);
  assert.equal(look(same, 3), '5 8');
});

test('a card put in the place of one that is still on its way there goes on in its stead', () => {
  // The head turns: another card, on the same square, before the first one is there
  const turn = (staysThere, name = 7) => {
    now = 1000;
    const t = table(2), glides = change(t, [glide(2, 3)], {3: [8]}, {2: [], 3: [7]});
    t.card(3).runs[0].startTime = 1000;
    now = 1260;
    const away = {...glide(3, 9, 0, name), animation: 4}, comes = {...glide(9, 3, 0, 6), animation: 4};
    change(t, [...staysThere ? [] : [away], comes, {...glide(3, 4, 300, 6), places: [-1]}], {9: [6]}, {3: staysThere ? [7] : [], 4: [6], 9: staysThere ? [] : [7]}, glides);
    return t;
  };
  for (const name of [7, 0]) { // (0: it goes where this player may not look)
    const turned = turn(false, name), run = turned.card(4).runs[0];
    assert.deepEqual([run.startTime, seen(run, 4, 1290), seen(run, 4, 1300), seen(run, 4, 1450)], [1000, 2.97, 3, 3.5]);
    assert.equal(look(turned, 3), '(8)', 'the first head is gone at once, what it was about to cover is not');
  }
  assert.equal(turn(true).card(4).runs[0].startTime, null, 'the first one is still there: the other sets off by itself');
});

test('two steps drawn as one: the square between them changes as the card goes over it', () => {
  for (const card of [7, 0]) {
    const t = table(2), glides = new Glides();
    t.put(2, card);
    t.put(3, 8);
    const go = glides.leave([[glide(2, 3, 300, card)], [glide(3, 4, 300, card)]], t.board, 1, 0, true);
    t.put(2);
    t.put(3, 9);
    t.put(4, card);
    go();
    const way = t.card(4).runs[0];
    assert.deepEqual(t.cells[3].children.map(one => one.card), [8, 9]);
    for (const el of t.cells[3].children) assert.equal(el.runs.at(-1).timing.duration, way.frames[1].offset * way.timing.duration);
  }
});

test('of a pile that is seen through, all that is covered stays until then, and nothing is drawn twice', () => {
  const hides = table(2), sees = table(2), takes = table(2);
  change(hides, [glide(2, 3)], {3: [8, 9, 5]}, {2: [], 3: [7]});
  assert.equal(look(hides, 3), '(5) (9) (8) 7>', 'a card that hides them');
  change(sees, [glide(2, 3)], {3: [8, 9]}, {2: [], 3: [7, 8, 9]});
  assert.equal(look(sees, 3), '9 8 7>', 'a card they show through: they lie there');
  change(takes, [{...glide(3, 6, 0, 8), animation: 4}, glide(2, 3)], {3: [8, 9]}, {2: [], 3: [7, 9], 6: [8]});
  assert.equal(look(takes, 3), '9 (8) 7>', 'a piece that takes another one on its square');
  const moves = table(2);
  change(moves, [glide(3, 6, 300, 8), glide(2, 3)], {3: [8, 9]}, {2: [], 3: [7], 6: [8]});
  assert.deepEqual([look(moves, 3), look(moves, 6)], ['(9) 7>', '8>'], 'one that glides away in the same moment is not left lying there');
});

test('it is the card that came which glides, wherever it lies on the pile', () => {
  const under = table(2), unseen = table(2), both = table(2), two = table(2);
  change(under, [{...glide(2, 3), card: null, cards: [{id: 7}, {id: 6}]}], {2: [6, 7], 3: [8]}, {2: [], 3: [6, 7, 8]});
  assert.equal(look(under, 3), '8 7> 6>', 'both cards of one move');
  change(unseen, [glide(2, 3, 300, 0)], {3: [8]}, {2: [], 3: [8]});
  assert.equal(look(unseen, 3), '8', 'laid under a pile nobody sees through: the top card stays where it lies');
  change(both, [glide(2, 3), glide(4, 3, 300, 6)], {3: [8], 4: [6]}, {2: [], 4: [], 3: [6, 7, 8]});
  assert.equal(look(both, 3), '8 7> 6>', 'one after the other in one step');
  assert.deepEqual([both.cells[3].under[0], both.card(3)].map(one => seen({...one.runs[0], startTime: now}, 3, now)), [2, 4], 'each from where it lay');
  // Nobody has a name for a card back: a pile of backs takes one more
  change(two, [glide(2, 3, 300, 0)], {2: [0], 3: [0]}, {2: [], 3: [0]});
  assert.equal(look(two, 3), '(0) 0>');
  // Laid between a card that is seen through and the one under it; and two backs of which only the last one ends on top
  const between = table(2), backs = table(2);
  change(between, [{...glide(2, 3), card: null, cards: [{id: 7}]}], {3: [6, 8]}, {2: [], 3: [6, 7, 8]});
  assert.equal(look(between, 3), '8 7> 6');
  change(backs, [{...glide(2, 3), card: null, cards: [{id: 0}, {id: 0}]}], {2: [0, 0], 3: [8]}, {2: [], 3: [0, 0, 8]});
  assert.deepEqual([look(backs, 3), backs.card(3).runs.length], ['8 0 0>', 1]);
});

test('a card on which another one was laid lies there: the one on it does not take over its way', () => {
  const t = table(2), glides = change(t, [glide(2, 3)], {3: [8]}, {2: [], 3: [7, 8]});
  t.put(3, 6, 7, 8);
  glides.keep([t.lies(3)]);
  assert.deepEqual([look(t, 3), glides.wait([glide(3, 4)], false)], ['8 7 6', 0]);
});

/** Card 7 is turned over at this place of a cell (the server names it either way). */
const turn = (from, faceUp, index = 0, card = 7) => ({kind: 3, step: 1, from, to: from, count: 1, card: {id: card}, index, faceUp});

test('a card that is turned over on its way is the same card: it goes on gliding, also with the next step', () => {
  const t = table(2), glides = new Glides(), run = step(glides, t, [[glide(2, 3)]]);
  now = 1100;
  // Face down it has no name for this player (a pile's top card keeps its element)
  let drawn = glides.turn([turn(3, false)]);
  glides.keep([{id: 3, topCard: {id: 0}, count: 1}]);
  drawn();
  assert.deepEqual([look(t, 3), run.cancelled, seen(run, 3, 1150)], ['7>', false, 2.5]);
  drawn = glides.turn([turn(3, true)]);
  glides.keep([{id: 3, topCard: {id: 7}, count: 1}]);
  drawn();
  assert.equal(look(t, 3), '7>', 'and up again');
  glides.turn([turn(3, false)])();
  now = 1260;
  assert.ok(glides.wait([glide(3, 4, 300, 0)], false) > 0);
  change(t, [glide(3, 4, 300, 0)], {}, {3: [], 4: [0]}, glides);
  const next = t.card(4).runs[0];
  assert.deepEqual([next.startTime, seen(next, 4, 1300), seen(next, 4, 1450)], [1000, 3, 3.5]);
});

test('only the card that was turned over goes on: not one that another card covers', () => {
  for (const [motions, why] of [[[], 'nobody turned it'], [[turn(3, false, 1)], 'another place'], [[turn(3, false, 0, 9)], 'another card'],
    [[glide(5, 3, 0, 0), turn(3, false)], 'a card came there in the same step']]) {
    const t = table(2), glides = new Glides();
    step(glides, t, [[glide(2, 3)]]);
    const drawn = glides.turn(motions);
    glides.keep([{id: 3, topCard: {id: 0}, count: 2}]);
    drawn();
    assert.equal(look(t, 3), '7', why);
  }
});

test('a spread-out cell draws the other side as a new card: that one goes the rest of the way', () => {
  const t = table(2), [old, other] = [new El(300), new El(300)], glides = new Glides(), cards = ids => ({id: 3, cards: ids.map(id => ({id}))});
  let placed = old;
  t.cells[3].querySelector = what => what.includes('.placed[data-index="1"]') ? placed : null;
  const go = glides.leave([[{...glide(2, 3), cards: [{id: 7}], landsAt: [1]}]], {...t.board, lies: id => id === 3 ? cards([8, 7]) : t.lies(id)}, 1, 0, true);
  go();
  const [first] = old.runs;
  first.startTime = 1000;
  now = 1100;
  const drawn = glides.turn([turn(3, false, 1)]);
  placed = other;
  glides.keep([cards([8, 0])]);
  drawn();
  const [second] = other.runs;
  assert.deepEqual([first.cancelled, second.cancelled, second.startTime, second.timing.duration, seen(second, 3, 1150)], [true, false, 1000, 300, 2.5]);
  glides.land();
  assert.ok(second.cancelled);
});

test('a card that goes somewhere and is turned over there in the same step sets off all the same', () => {
  for (const [motions, before, after] of [[[glide(2, 3), turn(3, false)], 7, 0], [[glide(2, 3, 300, 0), turn(3, true)], 0, 7], [[turn(2, false), glide(2, 3, 300, 0)], 7, 0]]) {
    now = 1000;
    const t = table(2), glides = change(t, motions, {2: [before]}, {2: [], 3: [after]});
    assert.equal(look(t, 3), `${after}>`);
    glides.keep([t.lies(3)]);
    assert.equal(look(t, 3), `${after}>`);
  }
});

test('what is drawn for a card while it turns over goes its way with it', () => {
  const t = table(2), glides = new Glides(), air = new El(0);
  t.cells.forEach(cell => cell.parentElement = t.board.el);
  assert.equal(glides.along(3, 0, air, {x: 0, y: 0}), null, 'it does not glide');
  step(glides, t, [[glide(2, 3)]]);
  now = 1150;
  // (drawn with its middle where the card was seen just now: half way, at 300)
  const run = glides.along(3, 0, air, {x: 300, y: 200 / 3});
  assert.deepEqual([run.startTime, run.timing.duration, run.timing.fill], [1000, 300, 'both']);
  assert.deepEqual(run.frames.map(frame => [frame.offset, ...frame.translate.split(' ').map(parseFloat)]), [[0, -50, 0], [1, 50, 0]]);
});

test('a cell is as wide as its cards lie, also while one still glides or slides there (the name plate stands by it)', t => {
  const before = globalThis.getComputedStyle;
  t.after(() => { globalThis.getComputedStyle = before; });
  globalThis.getComputedStyle = el => ({getPropertyValue: () => el.lift ?? ''});
  const box = (left, top, width, height) => ({left, top, right: left + width, bottom: top + height});
  const rounded = boxes => boxes.map(one => ['left', 'top', 'right', 'bottom'].map(side => Math.round(one[side])));
  const here = {getBoundingClientRect: () => box(100, 200, 200, 100)};
  // (seen at 500,0: on its way to the place its style gives it)
  const placed = {style: {left: '40px', top: '10px', width: '60px', height: '80px'}, turn: '0', parentElement: here, getAttribute() { return this.turn; }, getBoundingClientRect: () => box(500, 0, 60, 80)};
  const cell = (dataset, pile, spread) => ({...here, dataset, querySelectorAll: what => what === ':scope > app-card' ? pile : spread});
  assert.deepEqual(rounded(boxesOf(cell({}, [], [placed]))), [[100, 200, 300, 300], [140, 210, 200, 290]]);
  placed.turn = '90';
  assert.deepEqual(rounded(boxesOf(cell({}, [], [placed])))[1], [130, 220, 210, 280], 'one that lies on its side');
  placed.lift = '-10%';
  assert.deepEqual(rounded(boxesOf(cell({}, [], [placed])))[1], [138, 220, 218, 280], 'raised, it stands out to the side it lies on');
  placed.turn = '0';
  assert.deepEqual(rounded(boxesOf(cell({}, [], [placed])))[1], [140, 202, 200, 282], 'raised, as a card you may play');
  const card = {getBoundingClientRect: () => box(90, 190, 220, 120)};
  assert.deepEqual(rounded(boxesOf(cell({}, [card], []))), [[100, 200, 300, 300], [90, 190, 310, 310]], 'the card of a pile');
  assert.deepEqual(rounded(boxesOf(cell({glides: ''}, [card], []))), [[100, 200, 300, 300]], 'one that still glides there');
});

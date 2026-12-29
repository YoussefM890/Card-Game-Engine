// v0.61: the last card of a messy pile lies anywhere in its cell (_reusable-components/cell-cards/cell-layouts.ts): the server
// says where, the page works out the pixels. Run: npm test
import {strict as assert} from 'node:assert';
import {readFileSync} from 'node:fs';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const load = async path => {
  const made = await build({entryPoints: [fileURLToPath(new URL(path, import.meta.url))], bundle: true, write: false, format: 'esm'});
  return import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));
};
const {placeCards} = await load('../src/app/_reusable-components/cell-cards/cell-layouts.ts');
const {jumpingCards} = await load('../src/app/_reusable-components/cell-cards/cell-jumps.ts');
const {LastPainted, sameKeys} = await load('../src/app/_reusable-components/cell-cards/last-painted.ts');
const {rotateGrid, turnSpots} = await load('../src/app/shared/services/signalr.functions.ts');

/** The box a turned card takes up. */
const box = ({x, y, width, height, rotate}) => {
  const turn = Math.abs(rotate) * Math.PI / 180;
  const w = (width * Math.cos(turn) + height * Math.sin(turn)) / 2, h = (width * Math.sin(turn) + height * Math.cos(turn)) / 2;
  return {left: x - w, right: x + w, top: y - h, bottom: y + h};
};
const near = (a, b) => assert.ok(Math.abs(a - b) < 0.01, `${a} is not ${b}`);
const SQUARE = {unitWidth: 60, unitHeight: 80};
// Three cards of a messy pile, worked out with v0.60's own cell-layouts.ts
const GOLD = [[90, 80, 0.125], [35.19, 44.341, -5.292], [39.229, 100.033, 27.86]];

test('all of the card is inside its cell, wherever it lies', () => {
  for (const [cols, rows] of [[1, 1], [2, 2], [3, 1], [1, 4]]) {
    const [W, H] = [cols * 60, rows * 80];
    for (let x = 0; x <= 1; x += 0.125) for (let y = 0; y <= 1; y += 0.125) {
      const [place] = placeCards('scatter', 1, W, H, [5], {...SQUARE, spots: [{x, y}]});
      const {left, right, top, bottom} = box(place);
      assert.ok(left > -0.01 && top > -0.01 && right < W + 0.01 && bottom < H + 0.01, `${cols} x ${rows} at ${x}, ${y}`);
      assert.ok(Math.abs(place.rotate) <= 6);
    }
  }
});

test('the corners of the cell are reached, and the card keeps the size it has on one square', () => {
  const at = spot => placeCards('scatter', 1, 180, 160, [5], {...SQUARE, spots: [spot]})[0];
  near(box(at({x: 0, y: 0})).left, 0);
  near(box(at({x: 0, y: 0})).top, 0);
  near(box(at({x: 1, y: 1})).right, 180);
  near(box(at({x: 1, y: 1})).bottom, 160);
  const [usual] = placeCards('scatter', 1, 180, 160, [5], SQUARE);
  assert.deepEqual([at({x: 0.3, y: 0.9}).width, at({x: 0.3, y: 0.9}).height], [usual.width, usual.height]);
});

test('a card lies at its own spot whatever lies on it', () => {
  const [a, b] = [{x: 0.1, y: 0.8}, {x: 0.7, y: 0.2}];
  const alone = placeCards('scatter', 1, 180, 160, [5], {...SQUARE, spots: [a]});
  const under = placeCards('scatter', 2, 180, 160, [9, 5], {...SQUARE, spots: [b, a]});
  assert.deepEqual(under[1], alone[0]);
});

test('without spots the last card lies in the middle as always', () => {
  const places = placeCards('scatter', 3, 180, 160, [9, 5, 0], SQUARE);
  assert.deepEqual([places[0].x, places[0].y], [90, 80]);
  assert.deepEqual(places.map(p => [p.x, p.y, p.rotate].map(n => +n.toFixed(3))), GOLD);
});

test('on a board turned for a seat the card lies in the same corner of the table', () => {
  // One cell of 2 x 1 squares; its card is near the left end
  for (const [turns, spot] of [[0, {x: 0.1, y: 0.2}], [1, {x: 0.8, y: 0.1}], [2, {x: 0.9, y: 0.8}], [3, {x: 0.2, y: 0.9}]]) {
    const cell = {topCard: {at: {x: 0.1, y: 0.2}}, cards: [{at: {x: 0.1, y: 0.2}}, {at: null}, {}]};
    turnSpots([cell, {}], turns);
    assert.deepEqual([cell.topCard.at, cell.cards[0].at], [spot, spot]);
  }
  // The same way round as the cells turn: the square of a 10 x 10 board the spot is in goes where the spot goes
  const board = Array.from({length: 100}, (_, i) => i === 1 * 10 + 7 ? {topCard: {at: {x: 0.75, y: 0.15}}} : {});
  const turned = rotateGrid(board, 10, 10, 1).grid;
  turnSpots(turned, 1);
  const found = turned.findIndex(cell => cell.topCard), {x, y} = turned[found].topCard.at;
  assert.deepEqual([Math.floor(y * 10), Math.floor(x * 10)], [Math.floor(found / 10), found % 10]);
});

test('a card that showed nothing until now does not slide, also when a sort put it on top', () => {
  // A target that comes up by a sort has both marks at once; the rules weigh the same, so the last one counts
  const styles = readFileSync(new URL('../src/app/_reusable-components/cell-cards/cell-cards.component.scss', import.meta.url), 'utf8');
  const there = styles.search(/^\.placed\.shows-now \{\s+transition: none;\s+animation: none;/m);
  const sorted = [...styles.matchAll(/^\.placed\.reordering[^{]*\{/gm)].map(rule => rule.index);
  assert.ok(sorted.length > 0 && there > Math.max(...sorted));
});

test('a card counts as unseen until the page was painted with it, however often it is worked out before', () => {
  const pictures = [], paint = () => pictures.splice(0).forEach(then => then());
  const unseen = new LastPainted(new Set(), then => pictures.push(then));
  unseen.next(new Set([1, 2, 3]));
  assert.equal(unseen.seen.has(1), false); // not painted yet: a card that is new here is none that showed nothing
  paint();
  // Card 1 lights up; the page is worked out twice before the next picture
  unseen.next(new Set([2, 3]));
  assert.deepEqual([unseen.seen.has(1), unseen.seen.has(1)], [true, true]);
  paint();
  assert.deepEqual([...unseen.seen], [2, 3]);
  // The same cards in another order are no change
  assert.deepEqual([sameKeys(new Set([1, 2]), new Set([2, 1])), sameKeys(new Set([1]), new Set([1, 2])), sameKeys(new Set([1]), new Set([2]))], [true, false, false]);
});

test('a card nobody sees never lifts over the others when they are sorted', () => {
  // Card 3 comes up; card 1, which lay on top, passes in front of it on its way down: not when nobody sees it
  assert.deepEqual(jumpingCards([1, 2, 3], [3, 2, 1]), [1]);
  assert.deepEqual(jumpingCards([1, 2, 3], [3, 2, 1], new Set([1, 2])), []);
  // Among cards that are seen, as before: one card moved across a sorted hand jumps, the others slide aside
  assert.deepEqual(jumpingCards([1, 2, 3, 4], [2, 3, 4, 1]), [1]);
  assert.deepEqual(jumpingCards([1, 2, 3, 4], [2, 3, 4, 1], new Set([3])), [1]);
  // Other cards, or none told apart: nothing jumps
  assert.deepEqual([jumpingCards([1, 2], [1, 3]), jumpingCards([1, 2], [2, 1, 3]), jumpingCards([0, 0], [0, 0])], [[], [], []]);
});

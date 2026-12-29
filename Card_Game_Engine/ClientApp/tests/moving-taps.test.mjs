// Taps on a card that moves (src/app/play-game/namespace/moving-taps.ts): what the browser no longer calls a click still counts for
// the card that was pressed. A row of squares, without a browser. Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const at = path => fileURLToPath(new URL(path, import.meta.url));
const made = await build({entryPoints: [at('../src/app/play-game/namespace/moving-taps.ts')], bundle: true, write: false, format: 'esm'});
const {MovingTaps} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

/** Squares of 40 wide; `cards`: which card lies on each. An element is only the number of its square. */
function table(cards) {
  const listeners = {}, told = [], state = {cards, dragging: false};
  globalThis.document = {addEventListener: (type, act) => (listeners[type] ??= []).push(act)};
  const cardAt = cell => cell === null || cell === undefined ? null : {cell, index: 0, cardId: state.cards[cell] ?? null};
  new MovingTaps({
    pressed: cell => state.cards[cell] ? {...cardAt(cell), actionId: -1} : null,
    cardAt, dragging: () => state.dragging,
    tap: (card, spot) => told.push(`${card.cardId} in ${card.cell} (${spot.up - spot.down} ms)`),
  }, x => Math.floor(x / 40));
  const point = (type, x, ms, more = {}) => listeners[type].forEach(act => act({pointerId: 1, button: 0, isPrimary: true, pointerType: 'mouse', clientX: x, clientY: 20, timeStamp: ms, target: Math.floor(x / 40), ...more}));
  /** Whether a click that the browser sends now gets to the table (`detail` 0: a key on a button makes it). */
  const click = (detail = 1) => {
    let stopped = false;
    listeners.click.forEach(act => act({detail, stopPropagation: () => stopped = true, preventDefault: () => undefined}));
    return !stopped;
  };
  return {state, told, point, click};
}

test('a table that stands still leaves every click to the browser', () => {
  const t = table([7, 8]);
  t.point('pointerdown', 20, 0);
  t.point('pointerup', 22, 90);
  assert.deepEqual([t.told, t.click()], [[], true]);
  t.point('pointerdown', 38, 200); // (a finger that rolls over the edge to the next card: the browser says which one it was)
  t.point('pointerup', 45, 290);
  assert.deepEqual([t.told, t.click()], [[], true]);
});

test('the card went on between press and release: the tap is its own, once, wherever the next one lies', () => {
  for (const after of [[null, 7], [8, 7], [null, null]]) {
    const t = table([7, null]);
    t.point('pointerdown', 20, 0);
    t.state.cards = after;
    t.point('pointerup', 20, 90);
    assert.deepEqual([t.told, t.click(), t.click()], [['7 in 0 (90 ms)'], false, true]);
  }
});

test('a mouse that goes along with the card is still on it; one that left it is not', () => {
  for (const [x, told] of [[60, ['7 in 0 (90 ms)']], [100, []]]) {
    const t = table([7, null, null]);
    t.point('pointerdown', 20, 0);
    t.state.cards = [null, 7, null];
    t.point('pointerup', x, 90);
    assert.deepEqual(t.told, told);
  }
});

test('the click it waits for may never come: a button pressed with a key works all the same', () => {
  const t = table([7, null]);
  t.point('pointerdown', 20, 0);
  t.state.cards = [null, 7];
  t.point('pointerup', 20, 90);
  assert.deepEqual([t.told.length, t.click(0), t.click(), t.click()], [1, true, false, true]);
});

test('a finger that wipes is no tap, also when it goes along with the card', () => {
  for (const [x, told] of [[60, []], [24, ['7 in 0 (90 ms)']]]) { // (a few px are a finger that isn't quite still)
    const t = table([7, null]);
    t.point('pointerdown', 20, 0, {pointerType: 'touch'});
    t.state.cards = [null, 7];
    t.point('pointerup', x, 90, {pointerType: 'touch'});
    assert.deepEqual(t.told, told);
  }
});

test('a drag, a finger that holds and a second finger are no taps; the next press starts anew', () => {
  const t = table([7, null]);
  const goes = (act, more) => {
    t.state.cards = [7, null];
    t.point('pointerdown', 20, 0, more);
    t.state.cards = [null, 7];
    act();
    return t.told.length;
  };
  assert.equal(goes(() => { t.state.dragging = true; t.point('pointerup', 20, 90); t.state.dragging = false; }), 0);
  assert.equal(goes(() => t.point('pointerup', 20, 600, {pointerType: 'touch'}), {pointerType: 'touch'}), 0);
  assert.equal(t.click(), false); // (nor a click on the square the card has left)
  assert.equal(goes(() => t.point('pointerup', 20, 90, {isPrimary: false}), {isPrimary: false}), 0);
  assert.equal(goes(() => { t.point('pointercancel', 20, 50); t.point('pointerup', 20, 90); }), 0);
  assert.equal(goes(() => t.point('pointerup', 20, 600)), 1); // (a mouse may take its time)
  t.point('pointerdown', 20, 700); // its click never came: the next one is not left out for it
  assert.equal(t.click(), true);
});

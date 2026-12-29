// v0.61: where the number that floats up from a card is drawn, when its value changes again before the last change ended
// (src/app/shared/card-values/card-values.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

/** As much of a page as a drawing over a card needs. */
class Element {
  childNodes = [];
  parentElement = null;
  attributes = {};
  style = {setProperty() {}};
  classList = {add() {}, remove() {}, toggle() {}, contains: () => false};
  constructor(tag) { this.tagName = tag; }
  get childElementCount() { return this.childNodes.length; }
  get lastChild() { return this.childNodes.at(-1); }
  setAttribute(name, value) { this.attributes[name] = value; }
  removeAttribute(name) { delete this.attributes[name]; }
  appendChild(child) { child.remove(); this.childNodes.push(child); child.parentElement = this; return child; }
  removeChild(child) { this.childNodes.splice(this.childNodes.indexOf(child), 1); child.parentElement = null; }
  replaceChild(made, old) { this.childNodes[this.childNodes.indexOf(old)] = made; made.parentElement = this; old.parentElement = null; }
  remove() { this.parentElement?.removeChild(this); }
  closest() { return null; }
  getBoundingClientRect() { return {left: 0, top: 0, width: 100, height: 150, ...this.lies}; }
}

let next = null;
const body = new Element('body');
Object.assign(globalThis, {
  document: {body, createElement: tag => new Element(tag), createElementNS: (_, tag) => new Element(tag)},
  requestAnimationFrame: draw => (next = draw, 1), cancelAnimationFrame: () => next = null,
});
const made = await build({
  stdin: {resolveDir: fileURLToPath(new URL('../src/app/shared/card-values/', import.meta.url)), loader: 'ts', contents: `
    export {CardValues} from './card-values'; export {readyShow, withSettings} from './settings';`},
  bundle: true, write: false, format: 'esm', logLevel: 'error',
});
const {CardValues, readyShow, withSettings} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

const shows = [readyShow({name: 'Energy', show: withSettings({id: 1, value: 'this.Energy', look: 'badge'}, {up: ['float'], down: ['float'], duration: 800})})];
const worth = number => [{id: 1, number, text: null, full: null, empty: null, normal: null}];
let now = 0;
const later = ms => { for (const end = now + ms; now < end;) { now += 16; next?.(now); } };
/** What is drawn over the table: where each drawing begins. */
const over = () => body.childNodes.flatMap(layer => layer.childNodes).map(drawing => drawing.style.left);
const cardAt = left => {
  const card = Object.assign(new Element('div'), {lies: {left}, offsetWidth: 100, offsetHeight: 150}), svg = card.appendChild(new Element('svg')), values = new CardValues(svg);
  values.set(shows, worth(10));
  return {card, values};
};

test('a number floats over its card, and nothing is left when the change ended', () => {
  const {values} = cardAt(300);
  values.play(shows, worth(9));
  later(100);
  assert.deepEqual(over(), ['300px']);
  later(3000);
  assert.deepEqual([over(), values.playing, body.childNodes.length], [[], false, 0]);
});

test('changes that never end follow the card: the next one floats where the card lies by then', () => {
  const {card, values} = cardAt(850);
  for (let n = 9; n > 5; n--) { values.play(shows, worth(n)); later(400); }
  assert.deepEqual([over(), values.playing], [['850px'], true]);
  card.lies = {left: 120};
  values.play(shows, worth(5));
  later(100);
  assert.deepEqual(over(), ['120px']);
  later(3000);
  assert.deepEqual(over(), []);
});

test('a card that gets another size (a phone was turned) takes the number along at once', () => {
  const {card, values} = cardAt(850);
  values.play(shows, worth(9));
  later(100);
  card.lies = {left: 40};
  values.size(70);
  later(50);
  assert.deepEqual(over(), ['40px']);
  later(3000);
  assert.deepEqual(over(), []);
});

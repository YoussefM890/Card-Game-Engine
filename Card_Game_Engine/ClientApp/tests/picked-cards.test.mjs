// On which cards a value is drawn: all of them or the picked ones, and what happens to a pick when the deck changes
// (src/app/shared/card-values/picked-cards.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {mkdtempSync, rmSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {fileURLToPath, pathToFileURL} from 'node:url';
import {build} from 'esbuild';

const folder = mkdtempSync(join(tmpdir(), 'cge-picked-cards-'));
const file = join(folder, 'picked-cards.mjs'), app = new URL('../src/app/', import.meta.url), at = path => JSON.stringify(fileURLToPath(new URL(path, app)));
await build({
  stdin: {resolveDir: fileURLToPath(app), loader: 'ts', contents: `
    export * from ${at('shared/card-values/picked-cards.ts')};
    export {normalizeCardShows, withLook, withSettings} from ${at('shared/card-values/settings.ts')};
    export {addDeck, deckOf, normalizeDeck, replaceDeck} from ${at('create-game/namespace/classes/decks.ts')};
    export {cardNameOf, resolveColumns} from ${at('create-game/namespace/classes/card-columns.ts')};`},
  bundle: true, outfile: file, format: 'esm', logLevel: 'error',
});
const {
  addDeck, cardNameOf, deckOf, followCards, isOnCard, leftOutOn, normalizeCardShows, normalizeDeck, putOn, replaceDeck, resolveColumns, shareACard,
  withLook, withRoom, withSettings,
} = await import(pathToFileURL(file).href);
rmSync(folder, {recursive: true, force: true});

const show = (id, cards, more = {}) => ({id, value: `this.V${id}`, look: 'badge', ...(cards ? {cards} : {}), ...more});
const names = ['Scout', 'Captain', 'Cannon'];

/** The Deck page as far as names go: cards that are renamed, copied and deleted, and one value. */
function page(cards, ...deck) {
  const picks = new Map(), nameOf = card => card.name.trim() || 'Card';
  const its = {deck: deck.map(name => ({name})), show: show(1, cards)};
  its.changed = () => (its.show = followCards(its.show, its.deck, nameOf, picks)).cards;
  its.type = (card, text) => [...text].map((_, i) => (its.deck[card].name = text.slice(0, i + 1), its.changed())).at(-1);
  its.changed();
  return its;
}

test('a value is on every card, or on the ones it names', () => {
  assert.deepEqual(names.map(name => isOnCard(show(1), name)), [true, true, true]);
  assert.deepEqual(names.map(name => isOnCard(show(1, [' captain', 'CANNON']), name)), [false, true, true]);
  assert.deepEqual(names.map(name => isOnCard(show(1, []), name)), [false, false, false]);
});

test('a renamed card stays picked, also while its name passes through another card\'s', () => {
  const deck = page(['Lives'], 'Lives', 'Shell', 'Lives');
  assert.deepEqual(deck.type(0, 'Shells of old'), ['Shells of old', 'Lives']);
  assert.deepEqual(deck.type(1, 'Pearl'), ['Shells of old', 'Lives']); // the Shell was never picked
  assert.deepEqual(deck.type(2, 'Heart'), ['Shells of old', 'Heart']);
});

test('one that is not picked stays so when it is called like a picked one for a moment', () => {
  const deck = page(['Shell'], 'Shell', 'Lives');
  assert.deepEqual(deck.type(1, 'Shells'), ['Shell']);
});

test('a copy is picked too, a new card is not, and a card that is gone leaves the list', () => {
  const deck = page(['Captain', 'Cannon'], ...names);
  deck.deck.push({name: 'Captain'}, {name: 'Medic'});
  assert.deepEqual(deck.changed(), ['Captain', 'Cannon']);
  deck.deck.splice(1, 1); // one of the two captains
  assert.deepEqual(deck.changed(), ['Captain', 'Cannon']); // the copy is still there
  deck.deck = deck.deck.filter(card => card.name !== 'Captain');
  assert.deepEqual(deck.changed(), ['Cannon']);
  deck.deck = [];
  assert.deepEqual(deck.changed(), []); // never all of them by itself
});

test('what is picked anew counts from then on, and nothing is written while nothing changed', () => {
  const deck = page(['Captain'], ...names), before = deck.show;
  deck.changed();
  assert.equal(deck.show, before);
  deck.show = {...deck.show, cards: ['Scout']};
  assert.deepEqual(deck.changed(), ['Scout']);
  assert.deepEqual(deck.type(0, 'Spy'), ['Spy']);
  deck.show = show(1);
  assert.equal(deck.changed(), undefined);
});

test('a name no card has is kept until the maker takes it off: the game check speaks of it', () => {
  const deck = page(['Captin', 'Cannon'], ...names);
  assert.deepEqual(deck.changed(), ['Captin', 'Cannon']);
  assert.deepEqual(deck.type(2, 'Gun'), ['Gun', 'Captin']);
});

test('four values fit on one card, not in one game', () => {
  const all = [1, 2, 3, 4].map(id => show(id)), five = show(5), some = show(6, ['Cannon']);
  assert.deepEqual(leftOutOn([...all, five], five, names), names);
  assert.deepEqual(withRoom(all, false, names), []);
  const picked = [show(1, ['Scout']), show(2, ['Scout']), show(3, ['Scout']), show(4), five, some];
  assert.deepEqual(leftOutOn(picked, five, names), ['Scout']);
  assert.deepEqual(leftOutOn(picked, some, names), []);
  assert.deepEqual(withRoom(picked, false, names), ['Captain', 'Cannon']);
  assert.deepEqual(withRoom(all, true, names), names); // states are counted by themselves
  assert.equal(withRoom(all, false, []).length, 0); // a game without cards yet
  assert.deepEqual(leftOutOn([show(1, null, {value: ''}), ...all], all[3], names), []); // one that says nothing takes no room
  assert.deepEqual([shareACard(show(1, ['Scout']), show(2), names), shareACard(show(1, ['Scout']), show(2, ['Cannon']), names)], [true, false]);
});

test('on a card\'s own form a value is put on it or taken off it', () => {
  assert.deepEqual(putOn(show(1), 'Captain', false, names).cards, ['Scout', 'Cannon']);
  assert.deepEqual(putOn(show(1, ['Cannon']), 'Scout', true, [...names, 'Scout']).cards, ['Scout', 'Cannon']);
  assert.equal('cards' in putOn(show(1, ['Scout', 'Cannon']), 'captain', true, names), false); // on all of them again
});

test('its cards stay when its look or its settings change, and are read from any file', () => {
  const one = show(1, ['Scout']);
  assert.deepEqual([withLook(one, 'liquid').cards, withSettings(one, {size: 2}).cards], [['Scout'], ['Scout']]);
  assert.deepEqual(withSettings(show(1, []), {size: 2}).cards, []);
  const read = cards => normalizeCardShows([{id: 1, value: 'this.Health', cards}])[0];
  assert.deepEqual([read([' Scout ', 7, '', 'Cannon']).cards, read('Scout').cards, read([]).cards], [['Scout', 'Cannon'], ['Scout'], []]);
  assert.deepEqual([null, undefined, 7].map(cards => 'cards' in read(cards)), [false, false, false]);
});

test('a deck takes its picks along', () => {
  const card = (value, suit, name) => ({value, suit, ...(name ? {name} : {})});
  const game = {startingDeck: [card(1, 1, 'Scout'), card(7, 1)], cardColumns: null, variables: [], pictures: null, cardShows: [show(1, ['Scout', '7 of Hearts'])]};
  const deck = normalizeDeck(JSON.parse(JSON.stringify(deckOf(game, 'Mine'))));
  const empty = {startingDeck: [], cardColumns: null, variables: [], pictures: null, cardShows: null};
  assert.deepEqual(replaceDeck(empty, deck).cards.cardShows[0].cards, ['Scout', '7 of Hearts']);
  // the suit with their id is called something else there: the added cards keep their names, so they stay picked
  const other = {...empty, startingDeck: [card(2, 1)], cardColumns: {suit: {options: [{id: 1, name: 'Coeurs', number: 1}]}}};
  const added = addDeck(other, deck).cards, columns = resolveColumns(added.cardColumns);
  assert.deepEqual(added.startingDeck.map(one => cardNameOf(one, columns)).filter(name => isOnCard(added.cardShows[0], name)), ['Scout', '7 of Hearts']);
});

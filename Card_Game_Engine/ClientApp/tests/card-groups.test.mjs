// The same cards of a deck as one on the Deck page (src/app/create-game/namespace/classes/card-groups.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const made = await build({
  entryPoints: [fileURLToPath(new URL('../src/app/create-game/namespace/classes/card-groups.ts', import.meta.url))],
  bundle: true, write: false, format: 'esm', logLevel: 'error',
});
const {MOST_CARDS, groupCards, keptCard, sameText, shownGroups, withCount} =
  await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

const ids = new Set([1, 2]), text = card => sameText(card, ids);
/** "a a b" as a deck: a letter is a card's name. */
const deckOf = letters => letters.split(' ').map(name => ({value: 1, suit: 1, name}));
const said = deck => deck.map(card => card.name).join(' ');

/** The Deck page as far as its groups go. */
function page(letters, grouping = true) {
  const its = {deck: deckOf(letters), grouping, editing: new Set()};
  its.show = (joined = false) => {
    Object.assign(its, shownGroups(its.deck, ids, its.grouping, its.editing, joined));
    its.editing = new Set(its.edited?.cards);
    return its.groups.map(group => group.cards[0].name + (group.cards.length > 1 ? group.cards.length : '')).join(' ');
  };
  its.open = place => (its.editing = new Set([its.deck[place]]), its.show(true));
  its.close = () => (its.editing = new Set(), its.show(true));
  its.change = what => (its.editing.forEach(what), its.show());
  its.count = count => {
    const {deck, added} = withCount(its.deck, its.edited, count);
    its.deck = deck;
    its.editing = new Set([...its.edited.cards, ...added]);
    return its.show();
  };
  its.show(true);
  return its;
}

test('a group stands where its first card is, and the deck keeps its order', () => {
  const its = page('a b a c b a');
  assert.equal(its.show(), 'a3 b2 c');
  assert.deepEqual(its.groups.map(group => group.places), [[0, 2, 5], [1, 4], [3]]);
  assert.equal(its.different, 3);
  assert.equal(said(its.deck), 'a b a c b a');
  its.grouping = false;
  assert.equal(its.show(), 'a b a c b a');
  assert.equal(its.different, 3);
});

test('two cards are the same only when everything about them is', () => {
  const card = {value: 7, suit: 2, name: 'Seven', face: 'pic:seven', behind: 'none', showName: false, values: {1: '3', 2: 'Yes'}};
  assert.equal(text({...card, values: {2: 'Yes', 1: '3'}}), text(card));
  for (const other of [{value: 8}, {suit: 3}, {name: 'Eight'}, {name: undefined}, {face: 'none'}, {face: undefined}, {behind: 'card'}, {behind: undefined},
    {showName: true}, {showName: undefined}, {values: {1: '3'}}, {values: {1: '4', 2: 'Yes'}}, {values: undefined}])
    assert.notEqual(text({...card, ...other}), text(card), JSON.stringify(other));
});

test('what the game does not keep of a card makes no difference', () => {
  const plain = {value: 7, suit: 2};
  for (const more of [{name: ''}, {name: '  '}, {face: null}, {behind: ''}, {showName: null}, {values: {}}, {values: {1: ' '}}, {values: {9: 'of a variable that is gone'}}])
    assert.equal(text({...plain, ...more}), text(plain), JSON.stringify(more));
  assert.deepEqual({...keptCard({...plain, name: ' Seven ', values: {1: '3', 9: 'x'}}, ids)}, {...plain, name: 'Seven', values: {1: '3'}});
});

test('more copies go right after the last one, fewer takes the last ones away', () => {
  const [a, b] = groupCards(deckOf('a b a c b a d'), text);
  const deck = deckOf('a b a c b a d'), groups = groupCards(deck, text);
  assert.deepEqual([a.places, b.places], [[0, 2, 5], [1, 4]]);
  assert.equal(said(withCount(deck, groups[1], 4).deck), 'a b a c b b b a d');
  assert.equal(said(withCount(deck, groups[0], 5).deck), 'a b a c b a a a d');
  assert.equal(said(withCount(deck, groups[0], 2).deck), 'a b a c b d');
  assert.equal(said(withCount(deck, groups[0], 1).deck), 'a b c b d');
  assert.equal(said(withCount(deck, groups[0], 0).deck), 'a b c b d', 'at least one stays');
  assert.equal(said(withCount(deck, groups[0], 3).deck), said(deck));
  // The cards that stay are the same ones, and a copy shares nothing with its card
  const some = {value: 1, suit: 1, values: {1: '3'}}, {deck: two, added: [copy]} = withCount([some], groupCards([some], text)[0], 2);
  assert.equal(two[0], some);
  copy.values[1] = '4';
  assert.equal(some.values[1], '3');
});

test('a card being edited stays by itself while it passes through another one, and joins it when its form is left', () => {
  const its = page('a a b b c');
  its.open(0);
  assert.equal(its.change(card => card.name = 'b'), 'b2 b2 c');
  assert.equal(its.twins, 2);
  // The next letter is typed on the first two only
  assert.equal(its.change(card => card.name = 'be'), 'be2 b2 c');
  assert.equal(its.twins, 0);
  assert.equal(said(its.deck), 'be be b b c');
  its.change(card => card.name = 'b');
  assert.equal(its.close(), 'b4 c');
  assert.equal(its.open(3), 'b4 c');
  assert.equal(its.change(card => card.name = 'd'), 'd4 c');
});

test('more and fewer of a card that is still by itself are only its own', () => {
  const its = page('a a b b c');
  its.open(0);
  its.change(card => card.name = 'b');
  assert.equal(its.count(3), 'b3 b2 c');
  assert.equal(its.count(1), 'b b2 c');
  assert.equal(its.edited.cards.length, 1);
  assert.equal(its.close(), 'b3 c');
});

test('not grouped, only the card that is open changes', () => {
  const its = page('a a a', false);
  its.open(1);
  assert.equal(its.change(card => card.name = 'b'), 'a b a');
  assert.equal(its.twins, 0);
  its.grouping = true;
  assert.equal(its.show(true), 'a2 b');
  assert.equal(its.edited.cards[0].name, 'b');
});

test('a card of a group changed elsewhere leaves it, and one whose cards are gone is closed', () => {
  const its = page('a a a b');
  its.open(0);
  its.deck[2].values = {1: '5'};
  its.show();
  assert.deepEqual([its.edited.cards.length, its.show()], [2, 'a2 a b']);
  its.deck = its.deck.slice(2);
  assert.equal(its.show(), 'a b');
  assert.equal(its.edited, null);
});

test('any numbers one after the other: each card keeps its number, the others their order', () => {
  let seed = 7;
  const random = most => (seed = seed * 16807 % 2147483647) % most;
  const its = page(Array.from({length: 60}, () => 'abcdefgh'[random(8)]).join(' '));
  for (let i = 0; i < 300; i++) {
    its.open(random(its.deck.length));
    const {name} = its.edited.cards[0], count = 1 + random(9), rest = said(its.deck.filter(card => card.name !== name)), first = its.deck.findIndex(card => card.name === name);
    its.count(count);
    assert.equal(its.deck.filter(card => card.name === name).length, count);
    assert.equal(said(its.deck.filter(card => card.name !== name)), rest);
    assert.equal(its.deck.findIndex(card => card.name === name), first);
    assert.equal(its.edited.cards.length, count);
  }
});

test('a full deck is worked out quickly', () => {
  const deck = Array.from({length: MOST_CARDS}, (_, i) => ({value: i % 31, suit: i % 7, name: `Card ${i % 217}`, values: {1: '3'}}));
  const start = performance.now();
  for (let i = 0; i < 10; i++) shownGroups(deck, ids, true, new Set([deck[0]]), false);
  assert.ok((performance.now() - start) / 10 < 50, 'it is done for every letter typed');
});

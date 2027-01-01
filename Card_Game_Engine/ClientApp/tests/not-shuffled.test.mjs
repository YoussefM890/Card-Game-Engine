// The rule that shuffles the deck, as the Deck page adds it: at the deck's cell, and before anything is dealt.
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const app = join(dirname(fileURLToPath(import.meta.url)), '../src/app');
const load = async file => {
  const bundle = await build({entryPoints: [join(app, file)], bundle: true, write: false, format: 'esm'});
  return import('data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64'));
};
const {shuffleRule, placeOfShuffle} = await load('create-game/edit-deck/not-shuffled.ts');

const start = {triggers: [{id: 0}]}, button = {triggers: [{id: -1}]}, condition = {triggers: [{id: 8}]};

test('it shuffles the deck where the deck is, when the game starts', () => {
  const rule = shuffleRule(12);
  assert.equal(rule.description, 'Shuffle the deck');
  assert.deepEqual(rule.triggers.map(t => t.id), [0]);
  assert.deepEqual(rule.actions, [{id: 3, parameters: [{id: 5, value: '12'}]}]);
});

test('it comes before the first rule that starts with the game, else last', () => {
  assert.equal(placeOfShuffle([]), 0);
  assert.equal(placeOfShuffle([start, button]), 0);
  assert.equal(placeOfShuffle([button, condition, start, start]), 2);
  assert.equal(placeOfShuffle([button, condition]), 2);
  assert.equal(placeOfShuffle([{triggers: [{id: ''}]}, {triggers: null}, {}]), 3, 'a rule nobody finished starts with nothing');
});

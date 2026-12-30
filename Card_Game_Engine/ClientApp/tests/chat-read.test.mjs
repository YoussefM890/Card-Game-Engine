// The number a chat with the AI is saved under (chat-number.ts), and an answer as the owner reads it (chat-read.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const made = async path => {
  const out = await build({entryPoints: [fileURLToPath(new URL(`../src/app/${path}`, import.meta.url))], bundle: true, write: false, format: 'esm'});
  return import('data:text/javascript;base64,' + Buffer.from(out.outputFiles[0].text).toString('base64'));
};
const {ChatNumber} = await made('create-game/ai-chat/chat-number.ts');
const {readAnswer, tokensText, aiName} = await made('manage/chats-part/chat-read.ts');

test('a chat keeps one number, a new one gets another', () => {
  const chat = new ChatNumber();
  assert.equal(chat.saved, null);
  assert.equal(chat.saves(true), true);
  const first = chat.begins(true);
  assert.deepEqual(chat.begins(true), first);
  assert.equal(chat.saved, first.id);
  chat.anew();
  assert.notEqual(chat.begins(true).id, first.id);
  for (let i = 0; i < 2000; i++) {
    const one = new ChatNumber();
    assert.ok(Number.isSafeInteger(one.begins(true).id) && one.saved > 0);
  }
});

test('the page says it as long as the chat is saved, and never saves without having said it', () => {
  const chat = new ChatNumber();
  chat.begins(true);
  chat.sees(false); // switched off
  assert.equal(chat.saves(false), false);
  assert.equal(chat.saves(true), false); // on again: what was written meanwhile must not come in later
  assert.equal(chat.begins(true).noted, false);
  assert.equal(chat.saved, null);
  chat.anew();
  assert.equal(chat.saves(true), true);

  const own = new ChatNumber(); // began with "Use your own AI"
  own.begins(false);
  assert.deepEqual([own.saves(true), own.begins(true).noted], [false, false]);

  const early = new ChatNumber(); // before the server said how the switch stands
  early.sees(false);
  assert.equal(early.saves(true), true);
});

test('an answer as the person saw it', () => {
  assert.deepEqual(readAnswer('**Hello**\n\n\n\nWhat kind?', false), {words: 'Hello\n\nWhat kind?', game: null});
  const asks = readAnswer('Let me think...\n```questions\n[{"header": "Size", "question": "How many cards?", "options": ["5", "7"], "suggested": 1}]\n```', false);
  assert.match(asks.words, /^1\. How many cards\?\n\s+Options: 5 \/ 7/);
  const game = readAnswer('I check the grid first.\n```say\nHere is **Dragons**.\n```\n```python\ngame = Game("Dragons")\n```', true);
  assert.deepEqual(game, {words: 'Here is Dragons.', game: 'game = Game("Dragons")'});
  assert.equal(readAnswer('', false).words, '');
  assert.equal(readAnswer('```guide\ntables\n```', false).words, '');
  assert.equal(readAnswer('```json\n{"players": 2}\n```', false).game, null); // (what a step before the build found out)
});

test('what it took, in words', () => {
  assert.equal(tokensText({in: 25, out: 15, cacheWritten: 300, cacheRead: 41000}), '41,325 tokens read (41,000 from the cache), 15 written');
  assert.equal(tokensText({in: null, out: null, cacheWritten: null, cacheRead: null}), '');
  assert.deepEqual([aiName('claude', 'claude-sonnet-5-5'), aiName('gemini', null), aiName('local', null)], ['Claude, claude-sonnet-5-5', 'Gemini', 'local']);
});

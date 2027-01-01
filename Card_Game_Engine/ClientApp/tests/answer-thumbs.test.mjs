// The thumb under an answer of the AI (kept-answer.ts), and an answer that broke off (ai-context.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {readFileSync} from 'node:fs';
import {test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const here = path => fileURLToPath(new URL(path, import.meta.url));
const made = async path => {
  const out = await build({entryPoints: [here(`../src/app/${path}`)], bundle: true, write: false, format: 'esm'});
  return import('data:text/javascript;base64,' + Buffer.from(out.outputFiles[0].text).toString('base64'));
};
const {KeptAnswer, REASONS, LONGEST_NOTE} = await made('shared/components/answer-thumbs/kept-answer.ts');
const {thumbText, thumbsText} = await made('manage/chats-part/chat-read.ts');
const {withoutOpenBlock} = await made('create-game/ai-chat/ai-context.ts');

/** A server that takes what it is told, or says why not. */
function server() {
  const it = {told: [], why: null, waits: [], slow: false};
  it.tell = thumb => {
    it.told.push(thumb);
    return it.slow ? new Promise(done => it.waits.push(done)) : Promise.resolve(it.why);
  };
  return it;
}

test('a thumb is pressed, changed and taken back', async () => {
  const it = new KeptAnswer(7, 99), at = server();
  assert.equal(await it.press(true, at.tell), true);
  assert.deepEqual([it.now.up, it.open], [true, false]);
  await it.press(false, at.tell); // counts at once, the reasons come after
  assert.deepEqual([it.now.up, it.open, it.isNew], [false, true, false]);
  await it.press(false, at.tell);
  assert.deepEqual([it.now.up, it.open], [null, false]);
  assert.deepEqual(at.told.map(t => t.up), [true, false, null]);
  assert.deepEqual(at.told[0], {chat: 7, answer: 99, up: true, reasons: [], note: ''});
});

test('reasons and a note are sent when somebody presses Send, and can be changed', async () => {
  const it = new KeptAnswer(7, 99), at = server();
  await it.press(false, at.tell);
  it.pick('wrong');
  it.pick('notfound');
  it.pick('wrong'); // (picked again: not that)
  it.draft.note = '  Seven cards  ';
  assert.equal(at.told.length, 1);
  assert.equal(it.isNew, true);
  assert.equal(await it.send(at.tell), true);
  assert.deepEqual(at.told[1], {chat: 7, answer: 99, up: false, reasons: ['notfound'], note: 'Seven cards'});
  assert.deepEqual([it.open, it.saysWhy, it.isNew], [false, true, false]);
  it.pick('notfound');
  it.draft.note = '';
  await it.send(at.tell);
  assert.deepEqual([it.saysWhy, at.told[2].reasons, at.told[2].note], [false, [], '']);
  // Up takes them away
  it.draft.note = 'typed, not sent';
  await it.press(true, at.tell);
  assert.deepEqual([it.open, at.told[3].note], [false, '']);
});

test('what did not arrive is shown as it was before, with the reason', async () => {
  const it = new KeptAnswer(7, 99), at = server();
  at.why = 'No connection';
  assert.equal(await it.press(false, at.tell), false);
  assert.deepEqual([it.now.up, it.open, it.problem], [null, false, 'No connection']);
  at.why = null;
  await it.press(false, at.tell);
  assert.equal(it.problem, null);
  it.draft.note = 'Kept in the box';
  at.why = 'Too many';
  assert.equal(await it.send(at.tell), false);
  assert.deepEqual([it.now.up, it.saysWhy, it.open, it.sending, it.draft.note, it.problem], [false, false, true, false, 'Kept in the box', 'Too many']);
});

test('pressed quickly, the last one stays', async () => {
  const it = new KeptAnswer(7, 99), at = server();
  at.slow = true;
  const first = it.press(true, at.tell);
  await new Promise(resolve => setTimeout(resolve));
  const second = it.press(false, at.tell), third = it.press(true, at.tell);
  assert.equal(at.told.length, 1); // (one after the other)
  at.waits[0](null);
  await first;
  assert.equal(await second, false); // never sent: something else was pressed meanwhile
  at.waits[1]('No connection');
  assert.equal(await third, false);
  assert.deepEqual([at.told.map(t => t.up), it.now.up, it.problem], [[true, true], true, 'No connection']);
});

test('the page and the server know the same reasons and the same length', () => {
  const code = readFileSync(here('../../Services/Stats/AnswerThumbs.cs'), 'utf8');
  assert.deepEqual(REASONS.map(r => r.id), [.../Reasons = \{([^}]*)\}/.exec(code)[1].matchAll(/"(\w+)"/g)].map(m => m[1]));
  assert.equal(LONGEST_NOTE, Number(/LongestNote = (\d+)/.exec(code)[1]));
});

test('what the owner reads', () => {
  assert.equal(thumbText({up: true, reasons: []}), 'Helpful');
  assert.equal(thumbText({up: false, reasons: []}), 'Not helpful');
  assert.equal(thumbText({up: false, reasons: ['misunderstood', 'later']}), 'Not helpful: Didn\'t understand me, later');
  assert.deepEqual([thumbsText({up: 2, down: 1}), thumbsText({up: 0, down: 3}), thumbsText({up: 0, down: 0})], ['2 helpful, 1 not helpful', '3 not helpful', '']);
});

test('an answer that broke off keeps its words, not the block for the app it was in', () => {
  assert.equal(withoutOpenBlock('Half a sent'), 'Half a sent');
  assert.equal(withoutOpenBlock('Look:\n```json\n{"a": 1}\n```\nand then'), 'Look:\n```json\n{"a": 1}\n```\nand then');
  assert.equal(withoutOpenBlock('Here it is.\n\n```json\n{"rules": ['), 'Here it is.');
  assert.equal(withoutOpenBlock('Here it is.\n\n```pyt'), 'Here it is.');
  assert.equal(withoutOpenBlock('Thinking.\n```say\nThe game is'), 'Thinking.\n```say\nThe game is');
  assert.equal(withoutOpenBlock('Two things.\n```questions\n[{"header": "Si'), 'Two things.');
  const asked = '```questions\n[{"question": "How many cards?", "options": ["5"]}, {"quest';
  assert.equal(withoutOpenBlock(asked), asked); // (what it had asked is shown)
});

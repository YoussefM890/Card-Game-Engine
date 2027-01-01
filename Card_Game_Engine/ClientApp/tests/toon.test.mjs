// Sam's voice and sounds (tutorial/toon.ts): short, soft at both ends, never cut off at the top, and each mood goes its own way.
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const app = join(dirname(fileURLToPath(import.meta.url)), '..', 'src/app/tutorial');
const bundle = await build({stdin: {contents: "export * from './toon'; export {MOODS} from './chapter'; export * from './sam-says';", resolveDir: app, loader: 'ts'}, bundle: true, write: false, format: 'esm'});
const {babble, happening, RATE, VOICES, MOODS, ...says} = await import('data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64'));

/** Every text Sam has. */
const lines = [];
(function read(it) { if (typeof it === 'string') lines.push(it); else if (it && typeof it === 'object') Object.values(it).forEach(read); })(says);
const peak = x => x.reduce((most, value) => Math.max(most, Math.abs(value)), 0);
const loudest = x => { let most = 0; for (let at = 0; at < x.length; at += RATE / 20) { const part = x.subarray(at, at + RATE / 20); most = Math.max(most, Math.sqrt(part.reduce((s, v) => s + v * v, 0) / (RATE / 20))); } return most; };
/** Its pitch in the stretch from one second to another (how often it goes up through zero). */
const pitch = (x, from, to) => { let ups = 0; for (let i = Math.round(from * RATE) + 1; i < to * RATE; i++) if (x[i - 1] < 0 && x[i] >= 0) ups++; return ups / (to - from); };
const sound = (x, longest, name) => {
  assert.ok(x.length && x.every(Number.isFinite), name + ' is a sound');
  assert.ok(x.length / RATE <= longest, `${name} lasts ${(x.length / RATE).toFixed(2)} s`);
  assert.ok(Math.abs(x[0]) < .01 && Math.abs(x.at(-1)) < .01, name + ' begins and ends without a click');
  assert.ok(peak(x) <= .91, name + ' is not cut off');
};

test('whatever Sam says begins with a tune of about half a second at most', () => {
  assert.ok(lines.length > 300);
  VOICES.forEach((_, voice) => MOODS.forEach((mood, m) => lines.filter((_, i) => i % 7 === m).forEach(line => sound(babble(voice, mood, line), .62, `voice ${voice + 1}, ${mood}, "${line}"`))));
});

test('the same line sounds the same, others differ', () => {
  const [one, again] = [babble(0, 'smile', 'Hello Nora!'), babble(0, 'smile', 'Hello Nora!')];
  assert.deepEqual(one, again);
  assert.ok(new Set(lines.slice(0, 60).map(line => babble(0, 'smile', line).slice(0, 1200).join())).size > 3);
});

test('a surprise shoots up, and what is sad sinks', () => {
  for (const [mood, up] of [['wow', true], ['sad', false]]) for (const line of ['Oh!', 'My ace? Against a two? That can not be!']) {
    const x = babble(0, mood, line), long = x.length / RATE, [before, end] = [pitch(x, long - .15, long - .1), pitch(x, long - .06, long - .02)];
    assert.equal(end > before, up, `${mood}: ${before} to ${end}`);
  }
});

test('the voices are about as loud as each other, and softer than what happens', () => {
  for (const what of ['sparkle', 'plop', 'right', 'wrong', 'card', 'caught']) sound(happening(what), what === 'card' ? 1.3 : .65, what);
  assert.ok(peak(happening('plop', 40)) <= .91);
  VOICES.forEach((_, voice) => assert.ok(loudest(babble(voice, 'smile', 'Hello Nora!')) < .12));
});

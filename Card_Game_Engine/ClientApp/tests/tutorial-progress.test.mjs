// Learn with Sam, for the owner's page: what the page tells of who learns, when it tells it, and how it reads there. Run: npm test
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {build} from 'esbuild';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';

const client = join(dirname(fileURLToPath(import.meta.url)), '..');
const bundle = await build({
  stdin: {
    contents: `import '@angular/compiler'; export {signal, Injector, ɵINJECTOR_SCOPE as SCOPE, ɵEffectScheduler as Effects, ɵChangeDetectionScheduler as Changes} from '@angular/core'; export {BehaviorSubject} from 'rxjs';
      export {ProgressService} from './tutorial/progress.service'; export {TutorialService} from './tutorial/tutorial.service'; export {SamsRoomService} from './tutorial/sams-room.service';
      export {SignalRService} from './shared/services/signalr.service'; export * from './tutorial/told'; export * from './manage/sam-part/learners'; export {CHAPTERS} from './tutorial/chapters';`,
    resolveDir: join(client, 'src/app'), loader: 'ts',
  },
  bundle: true, write: false, format: 'esm', platform: 'node', logLevel: 'silent', tsconfig: join(client, 'tsconfig.json'),
});
const {signal, Injector, SCOPE, Effects, Changes, BehaviorSubject, ProgressService, TutorialService, SamsRoomService, SignalRService, isTold, tellsHim, numberOfHis, alsoWords, chapterWords, furthest, finishedWords, stepWords, stops, CHAPTERS} =
  await import('data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64'));

/** A browser with nothing in it yet. */
function browser(kept = {}) {
  globalThis.localStorage = {getItem: key => kept[key] ?? null, setItem: (key, value) => { kept[key] = value; }};
  return kept;
}

test('the number of a browser is made once, only when it can be kept', () => {
  const kept = browser(), number = numberOfHis();
  assert.match(number, /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/);
  assert.deepEqual([numberOfHis(), Object.values(kept)], [number, [number]]);
  browser();
  localStorage.setItem = () => { throw new Error('full'); };
  tellsHim();
  assert.deepEqual([numberOfHis(), isTold()], [null, false]);
  // (a page without https has no randomUUID)
  const {crypto} = globalThis;
  Object.defineProperty(globalThis, 'crypto', {value: {}, configurable: true});
  try { assert.deepEqual([browser(), numberOfHis()], [{}, null]); } finally { Object.defineProperty(globalThis, 'crypto', {value: crypto, configurable: true}); }
});

/** The page in a chapter, and what it tells the server. */
function page(t, kept) {
  const local = browser(kept), told = [], connection = new BehaviorSubject('connected'), info = new BehaviorSubject({roomId: 'r'});
  const lesson = signal(null), finished = signal(new Set()), here = signal(true), room = {connectionState$: connection, userInfo$: info, playerName: 'Nora', tell: async (method, what) => { told.push(method === 'Learns' ? what : method); return true; }};
  t.mock.timers.enable({apis: ['setTimeout', 'Date'], now: 1_000_000});
  const injector = Injector.create({providers: [{provide: SCOPE, useValue: 'root'}, {provide: Changes, useValue: {notify() {}}}, {provide: SignalRService, useValue: room}, {provide: TutorialService, useValue: {lesson, finished}},
    {provide: SamsRoomService, useValue: {here}}, {provide: ProgressService, useFactory: () => new ProgressService()}]});
  injector.get(ProgressService);
  const passes = (ms = 0) => { injector.get(Effects).flush(); t.mock.timers.tick(ms); };
  const at = (chapter, step, ms = 0) => { lesson.set({chapter, at: step - 1, steps: ['a', 'b', 'c', 'd']}); passes(ms); };
  return {local, told, connection, info, lesson, finished, here, room, passes, at};
}

test('before the page has said who sees it, it tells neither the name nor the number nor what was finished', t => {
  const it = page(t);
  it.finished.set(new Set(['two']));
  it.at('joins', 1);
  assert.deepEqual([it.told, it.local], [[{chapter: 'joins', step: 1, steps: 4}], {}]);
  tellsHim();
  it.at('joins', 2, 2000);
  const {id, ...rest} = it.told[1];
  assert.deepEqual([rest, id], [{chapter: 'joins', step: 2, steps: 4, name: 'Nora', finished: ['two']}, it.local['cge.learner']]);
});

test('a quick player: the first step at once, then not more often than every 2 seconds, and always the last one', t => {
  const it = page(t, {'cge.sam-told': 'yes'}), steps = () => it.told.map(report => report?.step ?? null);
  it.at('two', 1);
  for (const step of [2, 3, 4]) it.at('two', step, 300);
  assert.deepEqual(steps(), [1]);
  it.passes(2000);
  assert.deepEqual(steps(), [1, 4]);
  // The same once more is nothing new; a chapter that is finished is, and a new name too
  it.at('two', 4, 5000);
  it.finished.set(new Set(['two']));
  it.passes(5000);
  it.room.playerName = 'Nora B.';
  it.info.next({roomId: 'r'});
  it.passes(5000);
  assert.deepEqual(it.told.slice(2).map(report => [report.finished, report.name]), [[['two'], 'Nora'], [['two'], 'Nora B.']]);
  // The next chapter has no steps for a moment: then he hasn't left
  it.lesson.set({chapter: 'joins', at: 0});
  it.passes(5000);
  it.at('joins', 1, 5000);
  assert.deepEqual(it.told.slice(4).map(report => report?.chapter), ['joins']);
});

test('who leaves the chapter says so once, and a lost connection is told all of it again', t => {
  const it = page(t, {'cge.sam-told': 'yes'});
  it.lesson.set(null);
  it.passes(5000);
  assert.deepEqual(it.told, [], 'he was in none');
  it.at('two', 1, 5000);
  it.connection.next('reconnecting');
  it.at('two', 2, 5000);
  assert.equal(it.told.length, 1);
  it.connection.next('connected');
  it.passes(5000);
  assert.deepEqual(it.told.map(report => report.step), [1, 2]);
  it.connection.next('reconnecting');
  it.passes();
  it.connection.next('connected');
  it.passes(5000);
  assert.deepEqual(it.told.map(report => report.step), [1, 2, 2]);
  it.here.set(false);
  it.passes(5000);
  it.lesson.set(null);
  it.passes(5000);
  assert.deepEqual(it.told.slice(3), [null]);
});

test('a chapter by its number and title, and one of another version by its key', () => {
  assert.deepEqual([chapterWords('three'), chapterWords('own'), chapterWords('from-later')], ['Chapter 5: First to three', `Chapter ${CHAPTERS.length}: Your own game`, 'from-later']);
});

test('how far somebody came: the last chapter they were in, also when they went back to an earlier one', () => {
  const keys = CHAPTERS.map(chapter => chapter.key), at = (chapter, ...finished) => furthest({chapter, finished});
  assert.deepEqual([at('two'), at('won', 'two', 'joins', 'cheating'), at('two', 'joins', 'cheating', 'two'), at('from-later', 'two'), at('from-later')], ['two', 'won', 'cheating', 'two', 'from-later']);
  const stoppedAt = (chapter, ...finished) => stepWords({chapter, finished, step: 3, steps: 12});
  assert.deepEqual([stoppedAt('joins', 'two'), stoppedAt('joins', 'two', 'joins'), stoppedAt('two', 'two', 'joins')], ['step 3 of 12', '', '']);
  assert.equal(finishedWords({finished: ['two', 'from-later', 'joins']}), `2 of ${CHAPTERS.length} chapters finished`);
  assert.deepEqual([alsoWords({earlier: ['Omar', 'Mia']}), alsoWords({earlier: []}), alsoWords()], ['also Omar, Mia', '', '']);
  const people = [[], ['two'], keys.slice(0, 5), keys.slice(0, 10), [...keys, 'from-later']].map(finished => ({finished}));
  assert.deepEqual(stops(people), [['chapter 1', 4], ['chapter 5', 3], ['chapter 10', 2], [`all ${keys.length}`, 1]]);
});

// Learn with Sam, the strip: a quick player clicks before Sam has looked again. The real methods of tutorial.component.ts, with a
// small chapter and nothing of the app around them (the chapters themselves: tutorial-walks.test.mjs).
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {build} from 'esbuild';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';

const client = join(dirname(fileURLToPath(import.meta.url)), '..');
const bundle = await build({
  stdin: {
    contents: `import '@angular/compiler'; export {signal} from '@angular/core'; export {TutorialComponent} from './tutorial/tutorial.component'; export {Course} from './tutorial/course'; export {Injector} from '@angular/core'; export {TutorialService} from './tutorial/tutorial.service';
      export {SignalRService} from './shared/services/signalr.service'; export {HandedOutService} from './shared/places/handed-out.service'; export {GameVariantsService} from './shared/services/game-variants.service'; export {SamsRoomService} from './tutorial/sams-room.service';
      export {NoPracticeRoom} from './shared/services/signalr.service'; export {LearnWithSamComponent} from './tutorial/learn-with-sam.component'; export {Router, NavigationEnd} from '@angular/router'; export {BehaviorSubject, Subject} from 'rxjs'; export {runInInjectionContext} from '@angular/core'; export {HOME} from './tutorial/sam-says';`,
    resolveDir: join(client, 'src/app'), loader: 'ts',
  },
  bundle: true, write: false, format: 'esm', platform: 'node', logLevel: 'silent', tsconfig: join(client, 'tsconfig.json'),
});
const {TutorialComponent, Course, signal, Injector, TutorialService, NoPracticeRoom, LearnWithSamComponent, Router, NavigationEnd, BehaviorSubject, Subject, runInInjectionContext, HOME, ...SERVICES} = await import('data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64'));

const SHOWN = {say: 'Look!', mood: 'smile', lit: [], toPress: true, next: null, fill: null, choices: [], task: null, asksLink: false, back: null};

/** The strip at a step of a chapter in which Sam's button leads from each step to the next. */
function stripAt(at) {
  const chapter = {key: 'x', parts: [], steps: ['a', 'b', 'c', 'd'].map(id => ({id, on: 'rules', say: id, next: 'Go on'}))}, strip = Object.create(TutorialComponent.prototype), went = [];
  Object.assign(strip, {
    went, at: signal(at), chapter: signal(chapter), step: () => chapter.steps[strip.at()], course: new Course(chapter), shown: signal({...SHOWN, next: 'Go on'}),
    did: signal(false), here: signal(true), made: signal(true), filling: signal(false), handing: false, setsUp: null, later: null, variants: {busy: () => false},
    panels: {arranging: signal(false)}, unused: new Set(), dialogs: {closeAll() {}}, room: {putInBuilder() {}}, json: () => '{}', keep() {}, read: () => ({}),
    arrive(to) { strip.at.set(to); went.push(to); },
    trail: {made: step => step === 1 ? {last: 1, stop: {at: 2, game: '{}', shown: []}} : null, before: () => null},
  });
  strip.course.at = at;
  return strip;
}

test('the buttons of a step are gone with it: a second click doesn’t press one in the step after it', () => {
  const strip = stripAt(0);
  strip.shown.set({...SHOWN, next: 'Go on', choices: [{label: 'Yes'}], fill: {label: 'Write it'}, asksLink: true, back: {kind: 'game', label: 'Put it back'}});
  strip.goTo(1);
  const {next, fill, choices, asksLink, back} = strip.shown();
  assert.deepEqual([next, fill, choices, asksLink, back], [null, null, [], false, null]);
  strip.pressNext();
  assert.deepEqual(strip.went, [1], 'step b is left out');
  // (Sam looked, and says his line of step b)
  strip.shown.set({...SHOWN, next: 'Go on'});
  strip.pressNext();
  strip.pressNext();
  assert.deepEqual(strip.went, [1, 2]);
});

test('“Do it for me” and Sam’s own button, pressed right after each other, go one step on', () => {
  globalThis.document ??= {querySelector: () => null, querySelectorAll: () => []};
  const strip = stripAt(1);
  strip.makeAgain();
  strip.pressNext();
  strip.makeAgain();
  assert.deepEqual(strip.went, [2]);
});

test('what is pressed while Sam is busy happens as soon as he isn’t, and only in its own step', () => {
  globalThis.document ??= {querySelector: () => null, querySelectorAll: () => []};
  const busy = [it => { it.handing = true; }, it => { it.setsUp = {}; }, it => { it.filling.set(true); }, it => { it.variants.busy = () => true; }];
  const free = it => { it.handing = false; it.setsUp = null; it.filling.set(false); it.variants.busy = () => false; };
  for (const begins of busy) {
    const strip = stripAt(1);
    begins(strip);
    strip.makeAgain();
    assert.deepEqual(strip.went, []);
    free(strip);
    strip.waited();
    assert.deepEqual([strip.went, strip.later], [[2], null]);
    const other = stripAt(1);
    begins(other);
    other.makeAgain();
    free(other);
    other.goTo(3);
    other.waited();
    assert.deepEqual(other.went, [3], 'the work of step b in step d');
    // Back too, and on the first page in the middle it still leads out of the step
    const back = stripAt(2), asked = [];
    Object.assign(back, {trail: {before: at => (asked.push(at), {stop: {at: 1}})}, goBackTo: way => back.went.push(way.stop.at)});
    back.course.turnsBack = () => true;
    begins(back);
    back.goBack(true);
    assert.deepEqual([back.went, asked], [[], []]);
    free(back);
    back.waited();
    assert.deepEqual([back.went, asked], [[1], [2]]);
  }
});

/** A browser of his own, and the page opened in it. */
function browser(kept = {}) {
  const store = it => ({getItem: key => it[key] ?? null, setItem: (key, value) => { it[key] = value; }, removeItem: key => { delete it[key]; }}), local = {...kept}, tab = {};
  const opens = () => {
    Object.assign(globalThis, {localStorage: store(local), sessionStorage: store(tab)});
    return Injector.create({providers: [...Object.values(SERVICES).map(it => ({provide: it, useValue: {}})), {provide: TutorialService, useFactory: () => new TutorialService()}]}).get(TutorialService);
  };
  return {local, tab, opens};
}

test('the browser keeps the finished chapters by key; the number that was there is read once and written anew', () => {
  const his = browser({'cge.tutorial': '3'}), one = his.opens(), other = his.opens();
  assert.deepEqual([[...one.finished()], his.local['cge.tutorial']], [['two', 'joins', 'cheating'], '["two","joins","cheating"]']);
  // Two tabs: the one that finishes later doesn't forget what the other one did; the same chapter once more changes nothing
  one.finish('won');
  other.finish('joins', {theme: 'ink'});
  assert.deepEqual([[...other.finished()], [...his.opens().finished()]], Array(2).fill(['two', 'joins', 'cheating', 'won']));
  // No room in the browser: the page opens all the same
  localStorage.setItem = () => { throw new Error('full'); };
  other.finish('three');
  assert.ok(other.finished().has('three'));
  // Somebody new: nothing is written before he has finished something
  const nobody = browser();
  assert.equal(nobody.opens().finished().size, 0);
  assert.deepEqual(nobody.local, {});
});

test('a chapter in progress is kept by key with the names of its steps, also when the tab has no room for his game', () => {
  const his = browser(), page = his.opens(), lesson = {chapter: 'own', at: 3, steps: ['a', 'b'], most: 3, answered: undefined, good: 'big'};
  page.keep(lesson);
  assert.deepEqual(his.opens().lesson(), {chapter: 'own', at: 3, steps: ['a', 'b'], most: 3, good: 'big'});
  const full = sessionStorage.setItem;
  sessionStorage.setItem = (key, value) => { if (value.includes('big')) throw new Error('full'); full(key, value); };
  page.keep(lesson);
  assert.deepEqual(his.opens().lesson(), {chapter: 'own', at: 3, steps: ['a', 'b'], most: 3});
});

test('Sam is on the builder and the table of his room, and nowhere else: what isn’t his page is never held back', () => {
  const {SamsRoomService, SignalRService} = SERVICES, his = browser();
  his.opens();
  const info = new BehaviorSubject(null), practice = signal(true), events = new Subject(), router = {url: '/home', events};
  const sam = Injector.create({providers: [{provide: SignalRService, useValue: {practice, userInfo$: info}}, {provide: Router, useValue: router}, {provide: SamsRoomService, useFactory: () => new SamsRoomService()}]}).get(SamsRoomService);
  const at = url => { router.url = url; events.next(new NavigationEnd(1, url, url)); return sam.here(); };
  // Right after a reload the tab knows of the room, the server hasn't said yet that it is there (or can't be reached)
  assert.deepEqual(['/home', '/create', '/play', '/manage'].map(at), [false, false, false, false]);
  info.next({roomId: 'r'});
  assert.deepEqual(['/home', '/create', '/play', '/create?x=1', '/manage', '/manage/errors', '/what-we-keep', '/join/r'].map(at), [false, true, true, true, false, false, false, false]);
  // His own real room, and a room of somebody else
  practice.set(false);
  sam.comesTo('r');
  assert.deepEqual(['/create', '/play', '/home'].map(at), [true, true, false]);
  info.next({roomId: 'other'});
  assert.equal(at('/create'), false);
});

/** The page's side of the rooms, with nothing around it. */
function pageAt(url, {userInfo = null, practice}) {
  globalThis.sessionStorage = {getItem: () => null, setItem() {}, removeItem() {}};
  const Page = class extends SERVICES.SignalRService { buildCreateGameForm() {} }, said = [], room = runInInjectionContext({get: () => ({})}, () => new Page());
  Object.defineProperty(room, 'userInfo', {value: userInfo});
  return Object.assign(room, {said, practice: signal(practice), practiceGone: signal(false), router: {url}, snackbar: {open: say => said.push(say)}, resetRoom: () => said.push('home')});
}

test('the server has no room for him: Sam’s room is over on every page, and his part of the first page says it instead of an alert', () => {
  const after = (...page) => { const room = pageAt(...page); room.noRoom(); return [room.practice(), room.practiceGone(), room.said]; };
  for (const url of ['/home', '/manage', '/what-we-keep', '/']) assert.deepEqual(after(url, {practice: true}), [false, true, []], 'reloaded, now at ' + url);
  assert.deepEqual(after('/create', {practice: true, userInfo: {roomId: 'r'}}), [false, true, ['home']]);
  // Any other room, as before
  assert.deepEqual(after('/home', {practice: false}), [false, false, []]);
  const [, gone, [says, home]] = after('/play', {practice: false, userInfo: {roomId: 'r'}});
  assert.deepEqual([gone, home], [false, 'home']);
  assert.match(says, /room has closed/);
});

test('no room came: the page knows why, and the game that waited for it lands in no other one', async () => {
  const asks = answer => Object.assign(pageAt('/home', {practice: false}), {app: {state: () => ({rooms: true})}, whenConnected: async () => {}, hubConnection: {invoke: async () => answer}});
  for (const why of ['full', 'closed']) {
    const room = asks(why);
    await assert.rejects(room.createRoomWith({game: {}, practice: true}), e => e instanceof NoPracticeRoom && e.why === why);
    assert.equal(room.pendingGame, null);
  }
  const room = asks(undefined); // (a room to play in: the server has said why in an alert)
  await room.createRoomWith({game: {}, practice: false});
  assert.equal(room.pendingGame, null);
});

test('Sam’s part of the first page: his table is gone, and the button begins that chapter again; or there is no table for him now', async () => {
  const practiceGone = signal(false), lesson = signal(null), finished = signal(new Set()), started = [], his = browser();
  his.opens();
  let fails = null;
  globalThis.window = {matchMedia: () => ({matches: true, addEventListener() {}, removeEventListener() {}})};
  const tutorial = {lesson, finished, start: async key => { started.push(key); if (fails) throw fails; }};
  const injector = Injector.create({providers: [{provide: TutorialService, useValue: tutorial}, {provide: SERVICES.SignalRService, useValue: {practiceGone}}]});
  const part = runInInjectionContext(injector, () => new LearnWithSamComponent()), first = part.next().key;
  assert.equal(part.words(), HOME.begin);
  assert.deepEqual(his.local, {}); // (who only looks at the first page was told nothing yet)
  // (the very first chapter too, and one that he played a second time)
  lesson.set({chapter: first, at: 4});
  assert.equal(part.words(), HOME.begin);
  practiceGone.set(true);
  assert.equal(part.words(), 'Oops, our table is gone! No problem, we just begin chapter 1 again: A table for two');
  finished.set(new Set(['two', 'joins', 'cheating']));
  lesson.set({chapter: 'joins', at: 4});
  assert.deepEqual([part.words(), part.next().key], ['Oops, our table is gone! No problem, we just begin chapter 2 again: Sam joins', 'joins']);
  practiceGone.set(false);
  assert.deepEqual([part.words(), part.next().key], ['Welcome back! Next is chapter 4: Who won?', 'won']);
  // No table now: he says it in his words, and the button works again
  for (const [error, says] of [[new NoPracticeRoom('full'), HOME.full], [new NoPracticeRoom('closed'), HOME.closed], [new Error('no new rooms'), HOME.closed]]) {
    fails = error;
    await part.start('won');
    assert.deepEqual([part.words(), part.opening(), his.local], [says, false, {'cge.sam-told': 'yes'}]);
  }
  fails = null;
  await part.start('won');
  assert.deepEqual([part.words(), started.length], ['Welcome back! Next is chapter 4: Who won?', 4]);
});

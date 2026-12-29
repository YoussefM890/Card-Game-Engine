// What stays on the table when another game begins (src/app/play-game/game-messages): nothing; and the offer to play the
// game's music, which gives way to all of it. The component runs here without
// a screen: its services are stand-ins, and only what it keeps to show is looked at. Run: npm test
import {strict as assert} from 'node:assert';
import {mkdtempSync, rmSync, writeFileSync} from 'node:fs';
import {tmpdir} from 'node:os';
import {join} from 'node:path';
import {test} from 'node:test';
import {fileURLToPath, pathToFileURL} from 'node:url';
import {build} from 'esbuild';

const app = new URL('../src/app/', import.meta.url), at = path => JSON.stringify(fileURLToPath(new URL(path, app)));
/** The services it asks for would bring the whole app along. */
const standIns = {name: 'stand-ins', setup(b) {
  b.onResolve({filter: /(signalr|sound|table-panels)\.service$/}, a => ({path: a.path.match(/([a-z-]+)\.service$/)[1], namespace: 'stand-in'}));
  const names = {signalr: 'SignalRService', sound: 'SoundService', 'table-panels': 'TablePanelsService'};
  b.onLoad({filter: /.*/, namespace: 'stand-in'}, a => ({contents: `export class ${names[a.path]} {}`, loader: 'js'}));
}};
const made = await build({
  stdin: {resolveDir: fileURLToPath(app), loader: 'ts', contents: `
    import '@angular/compiler';
    export {Injector, NgZone, ElementRef, DestroyRef, runInInjectionContext, ɵINJECTOR_SCOPE as SCOPE, ɵChangeDetectionScheduler as Scheduler} from '@angular/core';
    export {Subject, BehaviorSubject} from 'rxjs';
    export {GameMessagesComponent} from ${at('play-game/game-messages/game-messages.component.ts')};
    export {hidesNothing} from ${at('play-game/game-messages/toast-place.ts')};
    export {AnimationClockService} from ${at('play-game/namespace/animation-clock.service.ts')};
    export {MessageStyleEnum} from ${at('shared/models/classes/game-message.ts')};
    export {SignalRService} from 'signalr.service';
    export {SoundService} from 'sound.service';
    export {TablePanelsService} from 'table-panels.service';`},
  bundle: true, write: false, format: 'esm', platform: 'node', plugins: [standIns],
  tsconfigRaw: {compilerOptions: {experimentalDecorators: true, useDefineForClassFields: false}},
});
const folder = mkdtempSync(join(tmpdir(), 'cge-messages-')), file = join(folder, 'made.mjs'); // (Angular comes along: too big for a data: address)
writeFileSync(file, made.outputFiles[0].text);
const ng = await import(pathToFileURL(file)).finally(() => rmSync(folder, {recursive: true}));
globalThis.requestAnimationFrame ??= () => 0;

/** The messages of a table that plays `game`, and how to send it another game or a message. */
function table(game, t, music = {offerMusic: () => false, musicAsked() {}}) {
  const game$ = new ng.BehaviorSubject(game), gameMessage$ = new ng.Subject(), gone = [];
  const element = {parentElement: null, querySelector: () => null};
  const injector = ng.Injector.create({providers: [
    {provide: ng.SCOPE, useValue: 'root'},
    {provide: ng.Scheduler, useValue: {notify() {}, runningTick: false}},
    {provide: ng.SignalRService, useValue: {game$, gameMessage$}},
    {provide: ng.SoundService, useValue: {play() {}, playNamed: () => true, ...music}},
    {provide: ng.TablePanelsService, useValue: {}},
    {provide: ng.NgZone, useValue: {run: work => work()}},
    {provide: ng.ElementRef, useValue: new ng.ElementRef(element)},
    {provide: ng.DestroyRef, useValue: {onDestroy: work => { gone.push(work); return () => {}; }}},
  ]});
  const shown = ng.runInInjectionContext(injector, () => new ng.GameMessagesComponent());
  shown.ngOnInit();
  t.after(() => { gone.forEach(work => work()); shown.ngOnDestroy(); });
  return {shown, clock: injector.get(ng.AnimationClockService), update: next => game$.next(next),
    say: (style, text, more = {}) => gameMessage$.next({style, text, ...more})};
}

const {Toast, Title, Banner, Splash, Strip, Bubble} = ng.MessageStyleEnum;
const vote = {question: 'A new round?', result: 'passed', yes: 1, no: 0, votes: [{player: 1, yes: true}]};
const onShow = shown => ({banner: shown.banner?.text ?? null, title: shown.title?.text ?? null, splash: shown.splash?.text ?? null,
  toasts: shown.toasts.map(toast => toast.text), bubbles: shown.bubbles.length});
const nothing = {banner: null, title: null, splash: null, toasts: [], bubbles: 0};

/** Every kind of message at once, more than fit, and one the board has not reached. */
function fill({shown, clock, say}) {
  say(Banner, 'Pass 3 cards'); say(Title, 'Round 1'); say(Splash, 'The vote', {vote}); say(Splash, 'Later'); say(Strip, 'Your turn');
  for (const text of ['One', 'Two', 'Three']) say(Toast, text);
  shown.bubbles = [{id: 1, playerId: 1, text: 'Hello', leaving: false, tail: 'up'}];
  clock.set(4);
  say(Banner, 'Not reached yet', {step: 9});
}

test('a move of the same game leaves the messages where they are', t => {
  const at = table({gameNumber: 3, started: true}, t);
  fill(at);
  at.update({gameNumber: 3, started: true});
  assert.deepEqual(onShow(at.shown), {banner: 'Pass 3 cards', title: 'Round 1', splash: 'The vote', toasts: ['One', 'Two'], bubbles: 1});
});

for (const [name, next] of [['the lobby of another game', {gameNumber: 4, started: false}], ['Restart and Play again', {gameNumber: 4, started: true}]]) {
  test(`${name}: nothing of the last game is on the table, and nothing of it comes later`, async t => {
    const at = table({gameNumber: 3, started: true}, t);
    fill(at);
    at.update(next);
    assert.deepEqual(onShow(at.shown), nothing);
    at.clock.set(9);
    await new Promise(done => setTimeout(done, 450)); // (a splash that fades out would bring the next one)
    assert.deepEqual(onShow(at.shown), nothing);
  });
}

test('the new game says its own things, which come after it', t => {
  const at = table({gameNumber: 3, started: true}, t);
  fill(at);
  at.update({gameNumber: 4, started: true});
  at.clock.set(Number.MAX_SAFE_INTEGER);
  at.say(Banner, 'Choose a colour'); at.say(Splash, 'Round 1'); at.say(Toast, 'Your turn');
  at.update({gameNumber: 4, started: true});
  assert.deepEqual(onShow(at.shown), {...nothing, banner: 'Choose a colour', splash: 'Round 1', toasts: ['Your turn']});
});

/** A table whose tune this player was not asked about. */
const withTune = (t, game = {gameNumber: 3, started: true}) => {
  let wanted = true, asked = 0;
  const at = table(game, t, {offerMusic: () => wanted, musicAsked: () => { asked++; wanted = false; }, playMusic: () => { wanted = false; }});
  return {...at, asked: () => asked};
};

test('the music is offered at a running game only, not in the lobby or after the end', t => {
  assert.equal(withTune(t).shown.offer, true);
  assert.equal(withTune(t, {gameNumber: 3, started: false}).shown.offer, false);
  assert.equal(withTune(t, {gameNumber: 3, started: true, ended: true}).shown.offer, false);
  const at = withTune(t);
  at.update({gameNumber: 3, started: true, ended: true});
  assert.equal(at.shown.offer, false);
});

test('the offer gives way to every message and comes back when the table is quiet', t => {
  for (const style of [Toast, Title, Splash, Strip]) {
    const at = withTune(t);
    at.say(style, 'Only you see this');
    assert.equal(at.shown.offer, false);
    at.update({gameNumber: 3, started: true}); // (a move does not bring it back while that is read)
    assert.equal(at.shown.offer, false);
    if (style !== Toast) continue;
    at.shown.closeToast(at.shown.toasts[0]);
    assert.deepEqual([at.shown.offer, at.asked()], [true, 0]);
  }
});

test('taken or shown for its whole time, it is not made again', t => {
  const at = withTune(t);
  at.shown.takeOffer();
  at.update({gameNumber: 3, started: true});
  assert.equal(at.shown.offer, false);
  const seen = withTune(t);
  seen.shown.offerSince = Date.now() - 9000; // (on screen for 9 of its 10 seconds)
  seen.say(Toast, 'Your turn');
  seen.shown.closeToast(seen.shown.toasts[0]);
  assert.deepEqual([seen.shown.offer, seen.asked()], [false, 1]);
});

test('it may stand only where it covers nothing', () => {
  const pill = {left: 12, top: 5, right: 200, bottom: 49}, below = {left: 0, top: 49, right: 400, bottom: 90};
  assert.equal(ng.hidesNothing(pill, [below, null, {left: 208, top: 5, right: 400, bottom: 49}]), true);
  assert.equal(ng.hidesNothing(pill, [below, {left: 150, top: 40, right: 230, bottom: 120}]), false);
});

// ---- v0.61: what stands at the top belongs to the game, so Undo takes it back

const game = (said, banner, more = {}) => ({gameNumber: 3, started: true, said, banner, ...more});
const heap = (number, words, step = 0) => ({number, style: Banner, text: words, step});
const END = Number.MAX_SAFE_INTEGER;

test('Undo: the banner before stands again, or none', t => {
  const at = table(game(0, null), t);
  at.update(game(1, heap(1, 'Heap 3'))); at.say(Banner, 'Heap 3', {number: 1});
  at.update(game(2, heap(2, 'Heap 6'))); at.say(Banner, 'Heap 6', {number: 2});
  assert.equal(at.shown.banner.text, 'Heap 6');
  at.update(game(1, heap(1, 'Heap 3')));
  assert.equal(at.shown.banner.text, 'Heap 3');
  at.update(game(0, null));
  assert.equal(at.shown.banner, null);
  at.update(game(3, heap(3, 'Heap 5'))); at.say(Banner, 'Heap 5', {number: 3});
  assert.equal(at.shown.banner.text, 'Heap 5');
});

test('who joins or reloads reads what stands there, and hears nothing', t => {
  const heard = [], sounds = {offerMusic: () => false, musicAsked() {}, play: name => heard.push(name), playNamed: name => { heard.push(name); return true; }};
  const at = table(game(7, heap(5, 'Heap 3', 40)), t, sounds);
  assert.deepEqual([at.shown.banner.text, heard], ['Heap 3', []]);
  at.update(game(8, heap(8, 'Heap 6', 41)));
  at.say(Banner, 'Heap 6', {number: 8, step: 41});
  assert.deepEqual([at.shown.banner.text, heard], ['Heap 6', ['message']]); // (once)
});

test('another seat has its own banner', t => {
  const at = table(game(5, heap(5, 'Only you, North')), t);
  at.update(game(5, heap(3, 'Heap 3')));
  assert.equal(at.shown.banner.text, 'Heap 3');
  at.update(game(5, {number: 4, style: Banner, text: ''}));
  assert.equal(at.shown.banner, null);
});

test('banners of one update come with their steps; one that Undo took back never comes', t => {
  const at = table(game(1, heap(1, 'Heap 3')), t);
  at.clock.set(4);
  at.update(game(3, heap(3, 'Then', 9)));
  at.say(Banner, 'First', {number: 2, step: 6}); at.say(Banner, 'Then', {number: 3, step: 9});
  assert.equal(at.shown.banner.text, 'Heap 3');
  at.clock.set(6);
  assert.equal(at.shown.banner.text, 'First');
  at.update(game(1, heap(1, 'Heap 3')));
  assert.equal(at.shown.banner.text, 'Heap 3');
  at.clock.set(END);
  assert.equal(at.shown.banner.text, 'Heap 3');
});

test('on a board that plays no steps the last of them stands', t => {
  const at = table(game(1, heap(1, 'Heap 3')), t);
  at.update(game(3, heap(3, 'Then', 9)));
  at.say(Banner, 'First', {number: 2, step: 6}); at.say(Banner, 'Then', {number: 3, step: 9});
  assert.equal(at.shown.banner.text, 'Then');
});

test('Undo takes the messages of a moment back too, and brings none again', async t => {
  const at = table(game(1, null), t);
  at.say(Toast, 'Before', {number: 1});
  at.update(game(8, null));
  at.say(Title, 'You won!', {number: 2}); at.say(Splash, 'A 1!', {number: 3}); at.say(Strip, 'Later', {number: 4});
  for (const [i, text] of ['One', 'Two', 'Three'].entries()) at.say(Toast, text, {number: 5 + i});
  at.clock.set(4);
  at.say(Toast, 'Not reached yet', {number: 8, step: 9});
  at.shown.bubbles = [{id: 1, number: 8, playerId: 1, text: 'Hello', leaving: false, tail: 'up'}];
  at.update(game(1, null));
  at.clock.set(END);
  await new Promise(done => setTimeout(done, 450));
  assert.deepEqual(onShow(at.shown), {...nothing, toasts: ['Before']});
  at.update(game(0, null));
  assert.deepEqual(onShow(at.shown), nothing);
});

test('a banner this player closed stays closed, also after Undo and a reload', t => {
  const kept = new Map(), before = Object.getOwnPropertyDescriptor(globalThis, 'sessionStorage');
  Object.defineProperty(globalThis, 'sessionStorage', {configurable: true, value: {getItem: key => kept.get(key) ?? null, setItem: (key, value) => kept.set(key, value)}});
  t.after(() => before ? Object.defineProperty(globalThis, 'sessionStorage', before) : delete globalThis.sessionStorage);
  const at = table(game(1, heap(1, 'Heap 3')), t);
  at.shown.closeBanner();
  at.update(game(2, heap(2, 'Heap 6')));
  assert.equal(at.shown.banner.text, 'Heap 6');
  at.update(game(1, heap(1, 'Heap 3')));
  assert.equal(at.shown.banner, null);
  assert.equal(table(game(1, heap(1, 'Heap 3')), t).shown.banner, null);
  assert.equal(table(game(2, heap(2, 'Heap 6')), t).shown.banner.text, 'Heap 6');
});

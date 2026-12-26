// What stays on the table when another game begins (src/app/play-game/game-messages): nothing. The component runs here without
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
function table(game, t) {
  const game$ = new ng.BehaviorSubject(game), gameMessage$ = new ng.Subject(), gone = [];
  const element = {parentElement: null, querySelector: () => null};
  const injector = ng.Injector.create({providers: [
    {provide: ng.SCOPE, useValue: 'root'},
    {provide: ng.Scheduler, useValue: {notify() {}, runningTick: false}},
    {provide: ng.SignalRService, useValue: {game$, gameMessage$}},
    {provide: ng.SoundService, useValue: {play() {}, playNamed: () => true}},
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

const {Toast, Title, Banner, Splash, Bubble} = ng.MessageStyleEnum;
const vote = {question: 'A new round?', result: 'passed', yes: 1, no: 0, votes: [{player: 1, yes: true}]};
const onShow = shown => ({banner: shown.banner?.text ?? null, title: shown.title?.text ?? null, splash: shown.splash?.text ?? null,
  toasts: shown.toasts.map(toast => toast.text), bubbles: shown.bubbles.length});
const nothing = {banner: null, title: null, splash: null, toasts: [], bubbles: 0};

/** Every kind of message at once, more than fit, and one the board has not reached. */
function fill({shown, clock, say}) {
  say(Banner, 'Pass 3 cards'); say(Title, 'Round 1'); say(Splash, 'The vote', {vote}); say(Splash, 'Later');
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

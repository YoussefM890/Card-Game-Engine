// v0.61: a game can switch off the big card (a card the mouse rests on, or a finger holds): who decides (shared/services/
// theme.service.ts), and what stays in the game file (create-game/import-rules/game-json.ts). v0.63: and when the mouse looks at a
// card at all (shared/services/card-zoom.service.ts). Run: npm test
import {strict as assert} from 'node:assert';
import {mock, test} from 'node:test';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';

const here = path => fileURLToPath(new URL('../src/app/' + path, import.meta.url)).replaceAll('\\', '/');
const made = await build({
  stdin: {
    contents: `import '@angular/compiler';
      export {FormBuilder} from '@angular/forms';
      export {applyGameToForm, parseGameJson} from '${here('create-game/import-rules/game-json.ts')}';
      export {Injector, NgZone} from '@angular/core'; export {CardZoomService} from '${here('shared/services/card-zoom.service.ts')}';
      export {ThemeService} from '${here('shared/services/theme.service.ts')}';`,
    resolveDir: fileURLToPath(new URL('..', import.meta.url)),
  },
  bundle: true, write: false, format: 'esm', tsconfigRaw: {compilerOptions: {experimentalDecorators: true}},
});
const {CardZoomService, FormBuilder, Injector, NgZone, ThemeService, applyGameToForm, parseGameJson} = await import('data:text/javascript;base64,' + Buffer.from(made.outputFiles[0].text).toString('base64'));

/** A player's page with what they chose before (no browser here: only what the service touches). */
const page = choice => {
  const kept = new Map(choice ? [['cge-appearance', JSON.stringify(choice)]] : []);
  globalThis.localStorage = {getItem: key => kept.get(key) ?? null, setItem: (key, value) => kept.set(key, value)};
  globalThis.document = {body: {classList: {add() {}, remove() {}, toggle() {}}}};
  return new ThemeService();
};

test('a card is shown big only when the game and the player both want it', () => {
  for (const [player, game, big] of [[undefined, undefined, true], [undefined, false, false], [false, undefined, false], [false, false, false], [true, false, false], [true, true, true]]) {
    const theme = page(player === undefined ? null : {cardZoom: player});
    theme.setGameAppearance(game === undefined ? {theme: 'felt'} : {cardZoom: game});
    assert.equal(theme.current.cardZoom, big, `player ${player}, game ${game}`);
    assert.equal(theme.current.cardZoomOffHere, game === false);
  }
});

test('a game that has it off leaves the choice of the player alone, and it counts again after the game', () => {
  for (const cardZoom of [true, false]) {
    const theme = page({cardZoom, cardZoomAfter: 0.4});
    theme.setGameAppearance({cardZoom: false});
    assert.deepEqual(theme.playerChoice, {cardZoom, cardZoomAfter: 0.4});
    theme.setGameAppearance(null);
    assert.equal(theme.current.cardZoom, cardZoom);
    assert.equal(theme.current.cardZoomOffHere, false);
    assert.equal(theme.current.cardZoomAfter, 0.4);
  }
});

test('only "off" is written in the game file', () => {
  const fb = new FormBuilder();
  const look = appearance => {
    const form = fb.group({
      rules: fb.array([]), width: 9, height: 5, startingDeck: fb.array([]), cardColumns: [null], pictures: [null], files: [null], effects: [null],
      cardShows: [null], startingPosition: 0, grid: {}, manualTriggers: fb.array([]), players: fb.array([]), modules: [null], teams: [[]],
      variables: [[]], permissions: [null], name: [''], description: [''], howToPlay: [''], appearance: [{}], board: [null], allowUndo: [false],
      botGoal: [''], playersChooseSeats: [false], tests: [[]], variants: [[]], variantsLabel: [''], baseName: [''], safeChecks: [[]],
    });
    applyGameToForm(form, fb, parseGameJson(JSON.stringify({name: 'Chess', width: 1, height: 1, grid: {}, rules: [], players: [{id: 1, name: 'White'}], startingDeck: [], appearance})));
    return form.value.appearance;
  };
  assert.equal(look({cardZoom: false}).cardZoom, false);
  for (const said of [undefined, null, true, 'no', 0]) assert.equal('cardZoom' in look({theme: 'felt', cardZoom: said}), false, String(said));
});

test('the mouse looks at a card that it was moved to, not at one that lands under it', () => {
  mock.timers.enable({apis: ['setTimeout']});
  const theme = page(null), heard = {}, after = theme.current.cardZoomAfter * 1000;
  globalThis.Element = class { isConnected = true; parentElement = null; getBoundingClientRect() { return {left: 0, top: 0, width: 50, height: 70}; } };
  globalThis.document.addEventListener = (name, act) => { heard[name] = act; };
  const zoom = Injector.create({providers: [{provide: CardZoomService}, {provide: NgZone, useValue: {runOutsideAngular: run => run()}}, {provide: ThemeService, useValue: theme}]}).get(CardZoomService);
  const [mine, his, table] = [new Element(), new Element(), new Element()], card = name => ({card: () => ({name}), under: () => null});
  zoom.add(mine, card('mine'));
  zoom.add(his, card('his'));
  const event = (target, x) => ({target, clientX: x, clientY: 100, pointerType: 'mouse', buttons: 0, pointerId: 1}), now = () => zoom.shown()?.card.name ?? null;
  // (the browser says what the mouse is over, then that it moved; when a card lands under it, only the first)
  const moves = (target, x) => { heard.pointerover(event(target, x)); heard.pointermove(event(target, x)); }, lands = (target, x) => heard.pointerover(event(target, x)), waits = (ms = after) => mock.timers.tick(ms);
  moves(table, 10);
  moves(mine, 60);
  waits(after - 1);
  assert.equal(now(), null, 'not before it rests there');
  waits(1);
  assert.equal(now(), 'mine');
  moves(table, 200);
  assert.equal(now(), null);
  lands(his, 200);
  waits();
  assert.equal(now(), null, 'it came to the mouse');
  moves(his, 206);
  waits();
  assert.equal(now(), null, 'a hand that shakes');
  moves(his, 220);
  waits();
  assert.equal(now(), 'his', 'now he looks');
  lands(mine, 220);
  waits();
  assert.equal(now(), null, 'another one came in its place');
  moves(table, 300);
  moves(mine, 260);
  waits();
  assert.equal(now(), 'mine');
  mock.timers.reset();
});

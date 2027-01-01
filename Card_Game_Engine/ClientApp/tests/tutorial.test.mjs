// The tutorial's chapters: every place a step names is in the list of places and worn by a template, nothing is handed out that
// nobody explains, nothing lights up that wasn't handed out, the ready games are what the steps ask for, Sam finds every likely
// mistake in what the player builds, and outside of the tutorial nothing is ever taken away.
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {readdirSync, readFileSync} from 'node:fs';
import {basename, dirname, join, sep} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';
import {ready, wayOf} from './tutorial-games.mjs';

const client = join(dirname(fileURLToPath(import.meta.url)), '..'), app = join(client, 'src/app');
const bundle = await build({
  stdin: {
    contents: `export * from './shared/places/places'; export * from './shared/places/handed-out'; export * from './tutorial/walk';
      export * from './tutorial/chapters/index'; export * from './tutorial/chapters'; export * from './tutorial/sam-says';
      export * from './tutorial/chapters/high-card'; export * from './tutorial/chapters/rule-check'; export {MY_MOVE} from './tutorial/chapters/one'; export {LOOKS} from './tutorial/chapter';
      export * from './tutorial/chapters/formula'; export * from './tutorial/chapters/usable'; export * from './tutorial/chapters/wishes';
      export * from './tutorial/chapters/points'; export {SHUFFLE_RULE, ALL_OF_IT} from './tutorial/chapters/cheating'; export {BUILT_IN_4} from './tutorial/chapters/won';
      export {isSeen, variableOf, pointsAt} from './tutorial/chapters/points'; export {checkDeck} from './tutorial/chapters/one'; export {checkUnused} from './tutorial/chapters/joins'; export * from './tutorial/finished'; export * from './tutorial/sent';
      export * from './tutorial/chapters/permissions'; export {TRICKS} from './tutorial/chapters/break'; export {ruleOf} from './tutorial/chapters/hand'; export * from './tutorial/chapters/clock'; export * from './tutorial/writing';
      export {doTheRest, isForThree} from './tutorial/chapters/sister'; export {dealt, refilled, drawRules} from './tutorial/chapters/deals'; export {givesPoints, winsWithMore, showsPoints} from './tutorial/chapters/power'; export {asOwn, OWN as OWN_GAME} from './tutorial/chapters/own'; export {keepsTrying} from './tutorial/keeps-trying'; export * from './tutorial/kept'; export {Course} from './tutorial/course'; export {SamsTurn} from './tutorial/sams-turn';`,
    resolveDir: app, loader: 'ts',
  },
  bundle: true, write: false, format: 'esm',
});
const {
  cardOf, cardAround, cellBox, isSeen, variableOf, pointsAt, wholeSelector, PLACES, ALWAYS, placeOf, splitPlace, placeSelector, isHandedOut, sheetOf, LESSONS, FROM_START, CHAPTERS, walk, wanted, toRedo, isDone, inWords, givenAt,
  givenNow, checkMove, MY_MOVE, COMMON, deckAt, LOOKS, valueOf, wordsIn, wrongIn, checkUsable, checkRule, ruleWith, checkVariable,
  SCORE, ROUND, POINTS_RULE, WIN_RULE, SHUFFLE_RULE, ALL_OF_IT, BUILT_IN_4, checkDeck, checkUnused, isFinished, rightsOf, readingTime, givesOf, WORD, arrivingSheetOf, sentNow, lookedAt, isOldGame,
  checkLine, keepsMine, mayMine, mayBoth, mayMove, TRICKS, ruleOf, checkClock, clockRuleAt, START_RULE, END_RULE, STOP_RULE, WHOLE, writingTime, nextLetter, newFrom, isCall, givesPoints, winsWithMore, showsPoints, asOwn, OWN_GAME, chapterOf, doTheRest, isForThree, dealt, refilled, drawRules, keepsTrying, Course, SamsTurn, isAwake, finishedIn, lessonIn, goesOn, namesOf, nextChapter, chapterAfter, collection,
} = await import('data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64'));

const table = more => ({old: false, variant: '', picked: () => false, started: true, ended: false, busy: false, game: 1, seat: -1, sam: null, mia: null, won: [], cards: () => 0, top: () => null, lay: () => '', value: () => 0, shown: () => false, arranging: false, clock: false, refused: () => false, ...more});
const state = (game, more = {}) => ({player: 'Nora', page: 'board', variant: '', game, draft: game, edited: false, theme: 'Felt Lounge', dialog: false, table: table(), pressed: () => false, ...more});
const nowhere = () => null;

const templates = (function read(dir) {
  return readdirSync(dir, {withFileTypes: true}).flatMap(f => f.isDirectory() ? read(join(dir, f.name)) : /\.(html|component\.ts)$/.test(f.name) ? [readFileSync(join(dir, f.name), 'utf8')] : []);
})(app).join('\n');

/** Where a step can happen besides one page of the builder. */
const NO_PAGE = ['any', 'builder', 'table', 'lobby'];
const refs = at => typeof at === 'string' ? [at] : at;
/** A game after what Sam broke in it on purpose. */
const brokenBy = ({trick}, game) => { const it = structuredClone(game); trick.does(it); return it; };
const breaksIt = step => !!step.trick?.until;
/** The games a step goes through (in its own variant), some of them half made: what the lights of a step depend on. */
const gamesOf = (at, {in: way} = {}) => {
  const [from, to] = [way ? wayOf(ready(at + 1)) : ready(at), wayOf(ready(at + 1), way)];
  return [from, to, {...to, rules: []}, {...to, manualTriggers: []}, {...to, manualTriggers: [...to.manualTriggers, ...to.manualTriggers, ...to.manualTriggers]}, {...to, grid: from.grid}, {...to, players: from.players}, {...to, width: 2, height: 2},
    {...to, variables: [...to.variables, {id: 99, name: 'Points', type: 0, scope: 1, initialValue: '0'}]},
    {...to, rules: to.rules.map(rule => ({...rule, actions: rule.actions.map(step => ({...step, parameters: []}))}))},
    ...LESSONS[at].steps.filter(it => breaksIt(it) && it.in === way).map(it => brokenBy(it, to))];
};
const findingsOf = (step, at) => !step.task ? [] : gamesOf(at, step).flatMap(game => step.task.check(state(game)));
/** Every place the lights and the fillings of a step can name. */
function placesOf(step, at) {
  const games = gamesOf(at, step).map(game => state(game));
  const lights = [...step.light ?? [], ...[...step.asides ?? [], ...step.task?.notes ?? []].flatMap(a => a.light ?? []), ...findingsOf(step, at).flatMap(f => f.light)];
  const written = step.fill?.fields ?? [], fills = [...typeof written === 'function' ? written(games[1]) : written, ...step.task?.name?.fields(games[1]) ?? []];
  return [
    ...lights.flatMap(light => typeof light.at === 'function' ? games.flatMap(now => refs(light.at(now))) : refs(light.at)),
    ...fills.map(field => field.type ?? field.pick), ...[step.fill?.without, step.fill?.until].filter(Boolean),
  ];
}
/** Where a line of Sam's points at, in the game the step makes. */
const tellAt = (tell, at) => typeof tell.at === 'function' ? tell.at(state(ready(at + 1))) : tell.at;
const each = run => LESSONS.forEach((chapter, at) => chapter.steps.forEach((step, i) => run(step, `${chapter.key}, ${step.id}`, chapter, at, i)));

test('every place a chapter names is in the list of places', () => {
  each((step, name, chapter, at) => {
    const all = [...placesOf(step, at), ...(step.tells ?? []).map(t => tellAt(t, at)), ...(step.talk ?? []).flatMap(t => [...t.about ?? [], ...t.more ? [t.more] : []]), ...givesOf(step),
      ...typeof step.works === 'function' ? gamesOf(at, step).flatMap(game => step.works(state(game))) : step.works ?? []];
    for (const ref of all) if (!ref.startsWith('piece:') && !ref.startsWith(WORD)) assert.ok(placeOf(ref), `${name}: ${ref}`);
  });
});

test('the first thing Sam asks is which look the player likes, and nobody has to change it', () => {
  const themes = readFileSync(join(app, 'shared/services/theme.service.ts'), 'utf8').match(/THEMES[^=]*= \[([^]*?)\n\]/)[1];
  assert.deepEqual([...themes.matchAll(/name: '([^']+)'/g)].map(m => m[1]), [...LOOKS]);
  const steps = LESSONS[0].steps, step = steps[1], now = state(ready(0));
  assert.deepEqual(steps.slice(0, 4).map(s => s.id), ['hello', 'theme', 'only-you', 'today']);
  const at = (more, there = []) => walk(step, {...now, ...more}, now, ref => there.includes(ref) ? {pressed: false, disabled: false} : null);
  const all = LOOKS.map(look => 'bar.theme:' + look);
  const [closed, open] = [at({}), at({}, all)];
  assert.deepEqual([closed.lit, closed.toPress, closed.next], [['bar.look'], true, 'I like this one']);
  assert.deepEqual([open.lit, open.toPress, open.next], [all, true, 'I like this one']);
  for (const look of LOOKS) {
    const tried = at({theme: look, pressed: ref => ref === 'bar.theme:' + look});
    assert.ok(tried.say.startsWith(look) && !tried.toPress && tried.next, look);
  }
});

test('the known cards are in the deck of the game, there are none before it is shuffled, and Sam speaks of what really lies there', () => {
  LESSONS.forEach((chapter, at) => {
    const deck = ready(at + 1).startingDeck;
    chapter.steps.forEach((step, i) => {
      for (const {value, suit} of deckAt(chapter, i).flat()) assert.ok(deck.some(card => card.value === value && card.suit === suit), `${chapter.key}, ${step.id}: ${value} ${suit}`);
      // (one line is one shuffle: a card for the player and one for Sam)
      for (const round of deckAt(chapter, i)) assert.ok(round.length > 1, `${chapter.key}, ${step.id}: only one card is known`);
    });
  });
  // "Nobody shuffled": then the cards lie as they are on the Deck page, the ace on top
  let shuffled = false;
  each((step, name, chapter, at, i) => {
    assert.equal(deckAt(chapter, i).length > 0 && !shuffled, false, name);
    shuffled ||= step.id === 'mix';
  });
  assert.deepEqual(ready(1).startingDeck.slice(0, 2).map(card => [card.value, card.suit]), [[1, 1], [2, 1]]);
  const says = (key, id, name) => {
    const step = LESSONS.find(c => c.key === key).steps.find(s => s.id === id);
    const now = state(ready(2), {page: 'table', table: table({seat: step.seat ?? -1, top: () => ({name, faceUp: true}), cards: () => 1})});
    return inWords(walk(step, now, now, nowhere).say, now, {mine: 7, his: 1});
  };
  assert.match(says('two', 'look', 'Ace of Hearts'), /^An ace!/);
  assert.match(says('two', 'look', 'Queen of Spades'), /^The Queen!/);
  assert.match(says('joins', 'caught', '2 of Hearts'), /only a 2\./);
  assert.match(says('joins', 'caught', 'Ace of Hearts'), /only an Ace\./);
  assert.match(says('joins', 'caught', 'King of Clubs'), /A king! I never lie/);
});

test('every place of the list is worn by a template', () => {
  for (const place of PLACES) {
    if (place.find?.startsWith('.panel-')) {
      assert.ok(templates.includes(`tablePanel="${place.find.slice(7)}"`), place.id);
      continue;
    }
    const find = place.find && (place.find.match(/\[([\w-]+)=/) ?? place.find.match(/^\.?([\w-]+)/))[1];
    const worn = find === 'cdk-overlay-pane' ? templates.includes('mat-option') : find === 'mat-column-availableWhen' ? templates.includes('matColumnDef="availableWhen"')
      : find ? templates.includes(find) : templates.includes(`data-place="${place.id}"`) || templates.includes(`'${place.id}:' +`);
    assert.ok(worn, `${place.id}: ${placeSelector(place.id)}`);
  }
  assert.equal(new Set(PLACES.map(p => p.id)).size, PLACES.length, 'an id twice');
});

test('a place without a word which one is any of its kind, and never a search the browser refuses', () => {
  for (const place of PLACES) {
    assert.ok(!/\{}|nth-child\(\)|=""/.test(placeSelector(place.id)), place.id + ': ' + placeSelector(place.id));
    if (place.whole !== ALWAYS) assert.ok(!/\{}|nth-child\(\)|=""/.test(wholeSelector(place)), place.id);
  }
  assert.equal(placeSelector('rules.value:/0/actions/0|2'), '[data-focus="/rules/0/actions/0"] .param-item:nth-child(2) .value-field');
  assert.equal(placeSelector('rules.value'), '.rules-page .value-field');
});

test('a mark in a template that the list does not have is a mistake', () => {
  for (const [, id] of templates.matchAll(/data-place\]?="(?:')?([\w.-]+)/g)) assert.ok(placeOf(id), id);
});

test('outside of the tutorial nothing is taken away', () => {
  assert.equal(sheetOf(null), '');
  for (const place of PLACES) assert.ok(isHandedOut(place.id, null));
  for (const ref of ['piece:moveCard', 'piece:moveCard.toPosition', 'menu:features', 'whatever']) assert.ok(isHandedOut(ref, null));
  // ... whatever the tab still holds: only a room to practise in asks for it
  const service = readFileSync(join(app, 'shared/places/handed-out.service.ts'), 'utf8');
  assert.match(service, /given = computed<HandedOut>\(\(\) => this\.room\.practice\(\) \? this\.kept\(\) : null\)/);
});

test('in the tutorial only what was handed out is there', () => {
  const sheet = sheetOf(new Set(['board.tool:Who sees it', 'players.add']));
  assert.ok(!sheet.includes('"players.add"') && sheet.includes('"deck.decks"'));
  // A button that sets its own "display: … !important" would stay on the page (the cell picker did)
  assert.match(sheet, /^:is\([^]*\):not\(#_\) \{ display: none !important; \}$/);
  assert.ok(sheet.includes('[data-place^="board.tool:"]:not([data-place="board.tool:Who sees it"])'), 'one tool is left of its kind');
  for (const place of PLACES.filter(p => p.whole === ALWAYS)) assert.ok(!sheet.includes(`"${place.id}"`), place.id);
  assert.ok(!isHandedOut('piece:moveCard', new Set()) && isHandedOut('board.tool:Name', new Set(['board.tool'])));
});

test('nothing is handed out that nobody explains, and nothing twice', () => {
  const given = new Set(FROM_START);
  each((step, name, chapter, at, i) => {
    for (const ref of givesOf(step)) {
      assert.ok(!given.has(ref), `${name}: ${ref} was handed out before`);
      given.add(ref);
    }
    // Told in a line, named by the talk, or lit up while Sam speaks of it
    const next = chapter.steps[i + 1], steps = next?.on === step.on ? [step, next] : [step];
    const told = steps.flatMap(s => [...(s.tells ?? []).map(t => tellAt(t, at)), ...(s.talk ?? []).flatMap(t => t.about ?? []), ...placesOf(s, at)]).map(ref => splitPlace(ref).id);
    const words = [step.say, step.go, step.way, ...(step.later ?? []).map(it => it.say), ...(step.talk ?? []).flatMap(t => [t.say, t.title])].filter(Boolean).join(' ');
    for (const ref of givesOf(step)) {
      if (ref.startsWith('piece:') || ref.startsWith('menu:') || ref.startsWith(WORD)) continue;
      // (the plus and minus of a size, a panel around what is lit in it)
      const kind = splitPlace(ref).id;
      const around = {'rules.remove-option': 'rules.option', 'board.size': 'board.fewer-columns', 'table.side': 'table.players', 'table.host': 'table.play-as', 'buttons.when': 'buttons.usable', 'variables.row': 'variables.name', 'deck.value': 'deck.open', 'deck.exceptions': 'deck.add-exception'}[kind];
      // "save" of "Save & play": said by name on the way
      const byName = words.includes(placeOf(ref).name) && placeOf(ref).name.length > 3;
      assert.ok(told.includes(kind) || told.includes(around) || around && words.includes(placeOf(around).name) || byName, `${name}: nobody explains ${ref}`);
    }
  });
});

test('what lights up, or is spoken of, is there by then', () => {
  each((step, name, chapter, at, i) => {
    const given = givenAt(LESSONS, chapter.key, i + 1, FROM_START);
    const all = [...placesOf(step, at), ...(step.tells ?? []).map(t => tellAt(t, at)), ...(step.talk ?? []).flatMap(t => t.about ?? [])];
    // (what lights up only while it is there has another light after it)
    const maybe = new Set(findingsOf(step, at).flatMap(f => f.light.slice(0, -1)).filter(light => light.there).flatMap(light => refs(light.at)));
    for (const ref of all) assert.ok(placeOf(ref).whole === ALWAYS || isHandedOut(ref, given) || maybe.has(ref) || ['decks.', 'seats.'].some(dialog => ref.startsWith(dialog)), `${name}: ${ref}`);
    if (!NO_PAGE.includes(step.on)) assert.ok(given.has('menu:' + step.on), `${name}: its page is in the menu`);
  });
});

test('nobody tells that the deck is not shuffled before the player finds out in chapter 3', () => {
  const finds = LESSONS.findIndex(chapter => chapter.key === 'cheating');
  assert.equal(finds, 2);
  for (const chapter of LESSONS.slice(0, finds + 1)) {
    const given = givenAt(LESSONS, chapter.key, 99, FROM_START);
    for (const ref of ['deck.shuffle', 'builder.checks', 'menu:checks']) assert.ok(!isHandedOut(ref, given), `${chapter.key}: ${ref}`);
    assert.ok(sheetOf(given).includes('[data-place="deck.shuffle"]'), chapter.key);
  }
});

test('of triggers and of steps never just one is there', () => {
  const pieces = givenAt(LESSONS, LESSONS.at(-1).key, 99, FROM_START);
  const steps = ['moveCard', 'shuffleDeck'].filter(key => pieces.has('piece:' + key));
  assert.ok(steps.length >= 2);
  assert.ok(pieces.has('piece:gameStart'), 'beside the buttons');
});

test('a later chapter starts with everything from the chapters before it', () => {
  const [one, joins] = LESSONS;
  const start = givenAt(LESSONS, joins.key, 0, FROM_START);
  for (const ref of one.steps.flatMap(givesOf)) assert.ok(start.has(ref), ref);
  assert.ok(!start.has('players.perspective'));
  assert.deepEqual([...givenAt(LESSONS, one.key, 0, FROM_START)], [...FROM_START]);
});

test('a page of the menu is there before it is open, its fields only on it', () => {
  const size = LESSONS[0].steps.find(s => s.id === 'size');
  assert.deepEqual(givenNow(size, state(ready(0), {page: 'players'})), ['menu:board']);
  assert.equal(givenNow(size, state(ready(0), {page: 'board'})).length, size.gives.length);
});

test('the pages of the steps are pages of the builder', () => {
  const pages = readFileSync(join(app, 'create-game/create-game.component.ts'), 'utf8').match(/type BuilderSection =([^;]*);/)[1];
  each(step => {
    if (!NO_PAGE.includes(step.on)) assert.ok(pages.includes(`'${step.on}'`), step.on);
  });
});

test('every step can be done, and names steps that are there', () => {
  each((step, name, chapter, at, i) => {
    const ids = chapter.steps.map(s => s.id);
    assert.equal(ids.indexOf(step.id), i, name + ': an id twice');
    assert.ok(step.done || step.next || step.task || step.talk || step.tells || step.choices, name + ': no way on');
    assert.ok(step.say || step.talk || step.tells, name + ': says nothing');
    if (step.choices) assert.equal(step.choices.filter(c => c.right).length, 1, name + ': one right answer');
    if (breaksIt(step)) assert.ok(ids.indexOf(step.trick.until) > i, name);
    if (step.until) {
      const [key, id] = step.until.includes('/') ? step.until.split('/') : [chapter.key, step.until];
      assert.ok(LESSONS.find(c => c.key === key).steps.some(s => s.id === id), name);
    }
    if (step.redo) assert.ok(step.done && (step.redo === 'end' || ids.indexOf(step.redo) > i), name);
  });
});

test('Sam stands in the middle for a few short lines, never twice in a row on the same page', () => {
  each((step, name, chapter, at, i) => {
    if (!step.talk) return;
    assert.ok(step.talk.length <= 3, name + ': too many pages');
    for (const page of step.talk) assert.ok(page.say.length <= 230, `${name}: ${page.say.length} letters`);
    const before = chapter.steps[i - 1];
    if (before?.talk && !before.done && !before.task) assert.notEqual(before.on, step.on, name + ': two talks in a row');
  });
});

test('every page is introduced the first time it opens', () => {
  const seen = new Set();
  each((step, name, chapter, at) => {
    if (NO_PAGE.includes(step.on) || seen.has(step.on)) return;
    seen.add(step.on);
    const [first] = step.tells ?? [];
    assert.ok(step.talk || first && (tellAt(first, at) === 'menu:' + step.on || placeOf(tellAt(first, at)).page === step.on), name);
  });
  LESSONS.forEach(chapter => assert.ok(chapter.steps[0].talk, chapter.key + ' begins with what we make'));
});

test('the ready game of a chapter is what its steps ask for, and the one before is not', () => {
  LESSONS.forEach((chapter, at) => {
    const made = wanted(LESSONS, chapter, chapter.steps.length);
    assert.ok(made.length > 2);
    const file = ready(at + 1), after = state(file), before = state(ready(at));
    const ways = ['', ...(file.variants ?? []).map(it => it.id)], inWay = (variant, game = wayOf(file, variant)) => state(game, {variant});
    for (const way of ways) made.forEach((check, i) => assert.ok(check(inWay(way), inWay(way)), `${chapter.key}, ${way}, check ${i}`));
    // (a variant begins as a copy of the game, with nothing beside its name; one that was there already as it was)
    const old = ready(at), there = id => old.variants?.some(it => it.id === id) ? wayOf(old, id) : null;
    for (const step of chapter.steps.filter(it => it.in && !['table', 'lobby'].includes(it.on) && (it.done || it.task))) {
      // (what he breaks on purpose is broken until the step that repairs it)
      const breaks = chapter.steps.slice(0, chapter.steps.indexOf(step)).filter(breaksIt).at(-1), whole = inWay(step.in);
      const begun = inWay(step.in, breaks ? brokenBy(breaks, whole.game) : there(step.in) ?? {...file, baseName: '', variants: file.variants.map(({description, ...it}) => it)});
      assert.ok(step.task ? step.task.check(begun).length : !step.done(begun, begun), `${chapter.key}, ${step.id} is done before it began`);
      assert.deepEqual(step.task?.check(inWay(step.in)) ?? [], [], step.id);
      assert.ok((step.task?.name?.has ?? (() => step.task || step.done(whole, whole) || step.mended?.when(whole, whole)))(wayOf(file, step.in)), step.id);
    }
    const tricked = structuredClone(after.game);
    for (const {trick} of chapter.steps) trick?.does(tricked);
    // (and so may what the player hid himself)
    const hidden = {...after.game, variables: (after.game.variables ?? []).map(it => ({...it, visibility: {audiences: [], playerIds: [], teamIds: []}}))};
    for (const step of chapter.steps.filter(s => !s.in && (s.done || s.task) && !['table', 'lobby', 'any'].includes(s.on)))
      assert.ok(step.task ? [before, state(tricked), state(hidden)].some(now => step.task.check(now).length) : !step.done(before, before), `${chapter.key}, ${step.id} is done before it began`);
  });
});

test('no feature is on before Sam hands it out, and both players sit at the bottom until he complains', () => {
  for (let chapter = 0; chapter <= LESSONS.length; chapter++) {
    const game = ready(chapter), counts = chapter > 3;
    assert.deepEqual([game.modules, game.teams, game.movePermissions ?? [], !!game.cardColumns], [[...counts ? ['variables'] : [], ...chapter > 6 ? ['variants'] : [], ...chapter > 10 ? ['cardValues'] : []], [], [], chapter > 10]);
    for (const {id} of game.variants ?? []) assert.equal(wayOf(game, id).modules.includes('permissions'), chapter > 7 && ['three-cards', 'power-cards'].includes(id), `${chapter}, ${id}`);
    for (const {id} of game.variants ?? []) assert.equal(wayOf(game, id).modules.includes('timers'), chapter > 9 && ['three-cards', 'power-cards'].includes(id), `${chapter}, ${id}`);
    assert.deepEqual(game.variables.map(v => v.name), chapter > 4 ? ['Score', 'Round'] : counts ? ['Score'] : []);
    assert.deepEqual(game.players.map(p => p.perspective), chapter > 1 ? [1, 2] : game.players.map(() => 1));
    // "I don't like that the first chapter uses rules with conditions"
    if (chapter < 3) assert.ok(!/"(availableWhen|shownWhen|condition)":"[^"]/.test(JSON.stringify(game)));
  }
});

const move = (from, to, more = []) => ({id: 2, parameters: [...from === null ? [] : [{id: 1, value: from}], ...to === null ? [] : [{id: 2, value: to}], ...more]});
const rule = (triggers, actions) => ({description: '', triggers: triggers.map(id => ({id, parameters: []})), actions});
const asked = rules => checkMove(state({...ready(1), rules}), MY_MOVE);

test('Sam finds every likely mistake in a rule, and has a place to light for it', () => {
  const wrong = {
    none: [], emptied: [rule([], [])], 'no-when': [rule([], [move('0', '7')])], 'when-open': [rule([null], [move('0', '7')])], 'when-wrong': [rule([0], [move('0', '7')])],
    'second-when:1': [rule([-1, 0], [move('0', '7')])], 'no-do': [rule([-1], [])], 'do-open': [rule([-1], [{id: null, parameters: []}])],
    'do-wrong': [rule([-1], [{id: 3, parameters: []}])], 'second-do:1': [rule([-1], [move('0', '7'), move('0', '7')])],
    'no-from-1': [rule([-1], [move(null, '7')])], 'no-from0': [rule([-1], [{id: 2, parameters: [{id: null, value: ''}]}])], 'no-to-1': [rule([-1], [move('0', null)])],
    'from-empty': [rule([-1], [move('', '7')])], 'to-empty': [rule([-1], [move('0', '')])], 'from-odd': [rule([-1], [move('deck', '7')])], 'to-odd': [rule([-1], [move('0', '7, 8')])],
    backwards: [rule([-1], [move('7', '0')])], 'from-wrong': [rule([-1], [move('3', '7')])], 'to-wrong': [rule([-1], [move('0', '4')])],
    count: [rule([-1], [move('0', '7', [{id: 0, value: '2'}])])], 'option-open': [rule([-1], [move('0', '7', [{id: null, value: ''}])])],
    'second:1': [rule([-1], [move('0', '7')]), rule([-1], [move('0', '7')])],
  };
  for (const [key, rules] of Object.entries(wrong)) {
    const [first] = asked(rules);
    if (key !== 'emptied') assert.equal(first?.key, key);
    assert.ok(first.say && first.hint && first.light.length, key);
    assert.ok(!/[{}]/.test(first.say + first.hint), first.say + first.hint);
  }
  const ways = [
    [rule([-1], [move('0', '7')])], [rule([-1], [move(' 0', '7 ')])], [rule([-1], [move(0, 7)])], [rule([-1], [{id: 2, parameters: [{id: 8, value: '7'}, {id: 7, value: '0'}]}])],
    [rule([-1], [move('0', '7', [{id: 0, value: '1'}])])], [rule([0], [{id: 3, parameters: []}]), rule([-1], [move('0', '7')])],
  ];
  for (const rules of ways) assert.deepEqual(asked(rules), [], 'any way that does the same is right');
  assert.match(asked([rule([-1], [move('0', '4')])])[0].say, /cell 4\. Nobody sits there/);
  assert.match(asked([rule([-1], [move('0', '1')])])[0].say, /my place/);
});

test('a task: Sam says nothing until he is asked, then what is wrong, then the name', () => {
  const step = LESSONS[0].steps.find(s => s.id === 'rule'), there = () => ({pressed: false, disabled: false});
  const at = (rules, along) => walk(step, state({...ready(1), rules}, {page: 'rules'}), state(ready(1)), there, {told: 9, ...along});
  const none = at([], {}), wrong = [rule([-1], [move('0', '4')])];
  assert.deepEqual([none.lit, none.task.map(l => l.ok)], [[], [null, null]]);
  const check = at(wrong, {asked: {how: 'check', key: 'to-wrong'}}), hint = at(wrong, {asked: {how: 'hint', key: 'to-wrong'}});
  assert.deepEqual(check.task.map(l => l.ok), [true, false]);
  // The grid when it is open: the cell, then Done; else the box
  const lit = there => walk(step, state({...ready(1), rules: wrong}, {page: 'rules'}), state(ready(1)), ref => there[ref] ?? null, {told: 9, asked: {how: 'check', key: 'to-wrong'}}).lit;
  const free = {pressed: false, disabled: false}, cell = 'board.cell:7', box = 'rules.value:/0/actions/0|2', its = {'rules.board-done': free, [box]: {...free, open: true}};
  assert.deepEqual([lit({}), lit({[cell]: free, ...its}), lit({[cell]: {pressed: true, disabled: false}, ...its}), lit({[cell]: free, ...its, [box]: free})],
    [[box], [cell], ['rules.board-done'], [box]], 'and never in the grid of another box');
  assert.match(hint.say, /Press the grid and click it, or write 7/);
  assert.equal(at(wrong, {asked: {how: 'hint', key: 'no-to'}}).say, COMMON.better[0], 'mended what he spoke of');
  const praised = COMMON.better.map((_, times) => at(wrong, {asked: {how: 'hint', key: 'no-to', times}}).say);
  assert.ok(new Set(praised).size === praised.length && praised.length > 3, 'another short line each time');
  const done = at([rule([-1], [move('0', '7')])], {answered: true});
  assert.equal(done.choices.length, 2);
  assert.ok(done.choices.every(c => c.right), 'yes or no: he writes it');
});

test('a step shows the way: to its page, then to the place, then to Apply', () => {
  const [one] = LESSONS, addMe = one.steps.find(s => s.id === 'add-me'), start = ready(0), two = {...start, players: ready(1).players};
  const at = (now, more) => walk(addMe, now, now, nowhere, more);
  assert.deepEqual(at(state(start)).lit, ['menu:players']);
  assert.equal(at(state(start)).back, null);
  assert.deepEqual([at(state(start), {wandered: true}).back, at(state(start), {wandered: true}).lit], [null, ['menu:players']]);
  assert.deepEqual(at(state(start, {page: 'table'})).lit, ['bar.build']);
  assert.deepEqual(at(state(start, {page: 'players'})).lit, ['players.add']);
  assert.deepEqual(at(state(start, {page: 'players', draft: two, edited: true})).lit, ['builder.apply']);
  const three = {...start, players: [...two.players, {id: -3}]};
  assert.deepEqual(at(state(start, {page: 'players', draft: three, edited: true})).lit, ['players.remove']);
  assert.ok(isDone(addMe, state(two, {page: 'rules'}), state(start)), 'done is done, whatever page is open');
  assert.equal(at(state(start), {broken: true}).back.kind, 'game');
});

test('at the table: the old game, the wrong chair, and a card that is gone', () => {
  const [one, joins] = LESSONS, game = ready(1), first = one.steps.find(s => s.id === 'first-card');
  const at = more => walk(first, state(game, {page: 'table', table: table(more)}), state(game), nowhere);
  assert.deepEqual(at({old: true}).lit, ['bar.build']);
  assert.deepEqual([at({seat: -2}).back, at({seat: -2}).lit], [null, ['table.play-as']]);
  assert.deepEqual(at({}).lit, ['table.button:Play a card']);
  const look = one.steps.findIndex(s => s.id === 'look');
  assert.equal(toRedo(one, look, state(game, {page: 'table', table: table({cards: () => 1})})), null);
  assert.equal(one.steps[toRedo(one, look, state(game, {page: 'table'}))].id, 'first-card');
  const chair = joins.steps.find(s => s.id === 'chair'), now = state(game, {page: 'table', table: table({sam: {seat: null}})});
  assert.ok(isDone(chair, state(game, {page: 'table', table: table({started: false, sam: {seat: -2}})}), now));
});

test('Sam gets the link once Invite was pressed, and plays only while he has no card', () => {
  const joins = LESSONS[1], find = id => joins.steps.find(s => s.id === id), game = ready(1);
  const lobby = pressed => state(game, {page: 'table', table: table({started: false}), pressed: () => pressed});
  assert.deepEqual([false, true].map(pressed => walk(find('invite'), lobby(pressed), lobby(false), nowhere).asksLink), [false, true]);
  assert.equal(find('sam').samPlays(state(ready(2))), -2);
  assert.equal(find('sam').samPlays(state(ready(2), {table: table({cards: () => 1})})), null);
});

test('Sam leaves no brackets in what he says', () => {
  const now = state(ready(2), {page: 'table', table: table({top: () => ({name: 'King of Hearts', faceUp: true}), value: () => 2})});
  const said = LESSONS.flatMap(c => [c.end, ...c.steps.flatMap(s => [s.say, s.apply, s.go, s.way, ...(s.asides ?? []).map(a => a.say), ...(s.talk ?? []).map(t => t.say),
    ...(s.tells ?? []).map(t => t.say), ...(s.light ?? []).map(l => l.say), ...(s.remarks ?? []).flatMap(r => r.say), ...(s.choices ?? []).map(c => c.say)])]);
  for (const text of said.filter(Boolean)) assert.ok(!/[{}]/.test(inWords(text, now, {mine: 7, his: 1})), text);
});

test('the first chapters are the hearts, the next ones spades, the own game is the joker, and those that are written are ready', () => {
  assert.deepEqual(CHAPTERS.map(c => c.card.rank + c.card.suit), ['A♥', '2♥', '3♥', '4♥', '5♥', '6♥', '7♥', '8♥', '9♥', '10♥', 'J♥', 'Q♥', 'K♥', 'A♠', 'Joker']);
  assert.deepEqual([12, 13, 14, 25, 26].map(at => Object.values(cardOf('more', at)).join('')), ['K♥', 'A♠', '2♠', 'K♠', 'A♦']);
  assert.deepEqual(CHAPTERS.filter(c => c.ready).map(c => c.key), [...LESSONS.map(c => c.key), OWN_GAME.key]);
  assert.deepEqual([undefined, 'two', 'power', 'own', 'more'].map(it => chapterOf(it)?.key ?? null), [null, 'two', 'power', 'own', null]);
});

// (the browsers of 0.63's first days kept a number; the next version has chapters before the Joker)
const LATER = [...CHAPTERS.slice(0, 14), {key: 'turns', ready: true}, {key: 'more', ready: true}, CHAPTERS[14]];

test('finished chapters go by their key: others that come between them take nobody’s card away, and nobody gets one he didn’t win', () => {
  const all = CHAPTERS.map(c => c.key), keys = (kept, chapters = LATER) => collection(new Set(finishedIn(kept)), chapters);
  assert.deepEqual([null, '', '0', '-1', 'x', '{}', '"two"', 'null'].map(finishedIn), Array(8).fill([]));
  assert.deepEqual([finishedIn('3'), finishedIn('15'), finishedIn('99')], [all.slice(0, 3), all, all], 'the first n of the 15 that were there');
  assert.ok(finishedIn('15').every(key => chapterOf(key)), 'and each of them is still a chapter');
  assert.deepEqual(finishedIn('["two","turns",4,"own"]'), ['two', 'turns', 'own'], 'what an older page doesn’t know isn’t lost');
  // He had all 15: the Joker stays his, and what is new comes next
  const friend = keys('15'), names = of => friend.filter(c => c[of]).map(c => c.key);
  assert.deepEqual([friend.filter(c => !c.done).map(c => c.key), names('next')], [['turns', 'more'], ['turns']]);
  assert.deepEqual(friend.filter(c => !c.open).map(c => c.key), ['more'], 'and all he had can be played again');
  // In the middle, at the beginning, and when all is done
  assert.deepEqual(['14', '3', '0', JSON.stringify(LATER.map(c => c.key))].map(kept => nextChapter(new Set(finishedIn(kept)), LATER)?.key ?? null), ['turns', 'won', 'two', null]);
  assert.deepEqual(keys('3', CHAPTERS).map(c => +c.done + 2 * c.next + 4 * c.open), [5, 5, 5, 6, ...Array(11).fill(0)]);
  assert.equal(nextChapter(new Set(finishedIn('14')), LATER.map(c => c.key === 'turns' ? {...c, ready: false} : c)), null, 'one that isn’t written yet can’t be played');
  // The card at the end leads to the one behind it
  assert.deepEqual(['power', 'more', 'own', 'gone', undefined].map(key => chapterAfter(key, LATER)?.key ?? null), ['turns', 'own', null, null, null]);
});

test('a chapter he is in the middle of goes on after a reload, and when it has changed meanwhile it begins again', () => {
  const two = LESSONS[1], names = namesOf(two), at5 = {chapter: two.key, at: 5, most: 7, steps: names, good: '{}', trail: {}};
  assert.deepEqual([lessonIn('{"chapter":2,"at":5}'), lessonIn('{"chapter":"joins","at":5}'), lessonIn('{"chapter":15,"at":1}').chapter], [{chapter: 'joins', at: 5}, {chapter: 'joins', at: 5}, 'own']);
  assert.deepEqual([null, 'x', 'null', '{"at":3}', '{"chapter":0}', '{"chapter":77}'].map(lessonIn), Array(6).fill(null));
  assert.equal(goesOn(two, at5), at5);
  for (const steps of [names.slice(1), [...names, 'new'], [names[1], names[0], ...names.slice(2)], undefined]) {
    assert.equal(goesOn(two, {...at5, steps}), null, 'other steps: a place in the old ones says nothing');
    assert.equal(goesOn(two, {...at5, at: 0, steps}), null, 'also when he had gone back to the first one');
    assert.ok(goesOn(two, {chapter: two.key, at: 0, steps}), 'nothing played yet, nothing to begin again');
  }
  // His own game is never begun again: he stands at the same step, or where the building begins, and all he made is there
  const own = namesOf(OWN_GAME), was = {chapter: 'own', at: own.indexOf('play'), most: own.indexOf('match'), steps: own, good: '{"name":"Mine"}', base: 'x', answered: true, trail: {}};
  const comes = steps => { const {at, most, good, trail} = goesOn(OWN_GAME, {...was, steps}); return [own[at], own[most], good, trail]; };
  assert.equal(goesOn(OWN_GAME, was), was);
  assert.deepEqual([comes(['x', ...own].map((name, i, all) => i === was.at ? 'play' : name)), comes(own.map(name => name + '?')), comes(undefined)], ['play', 'build', 'build'].map(name => [name, name, was.good, undefined]));
  // ... and Sam says first why it begins again
  const course = new Course(two), now = state(ready(1));
  course.saysFirst({say: COMMON.anew});
  assert.deepEqual(course.talk(now).map(it => it.say), [COMMON.anew, ...two.steps[0].talk.map(it => it.say)]);
  course.wasHeard();
  assert.equal(course.talk(now), null);
});

test('Sam reads a formula, and knows when it is not one', () => {
  const words = wordsIn({cards: {7: 1, 1: 0}, ranks: {7: 9, 1: 4}});
  const values = {
    'cards(7) = 0': false, 'cards(7)=1': true, ' Cards( 7 )  >  0 ': true, 'cell(7).count = 1': true, 'cards(7) = 1 and cards(1) = 1': false, 'cards(7) = 1 or cards(1) = 1': true,
    'not (cards(7) = 1)': false, '(cards(7) = 1) and (cards(1) = 0)': true, 'cards(7) + cards(1) = 1': true, 'cell(7).top.rank > cell(1).top.rank': true,
    'cell(7).top.Rank - cell(1).top.Rank > 5': false, 'cards(4) = 0': true, 'cards(7) <> 0': true, 'cards(7) != 1': false, '2 * 3 = 6 and 1 < 2': true, 'cards(7)': 1,
  };
  for (const [text, value] of Object.entries(values)) assert.equal(valueOf(text, words), value, text);
  const not = {'': 'empty', '  ': 'empty', 'cards(7) =': 'unfinished', 'cards(7) = 1 and': 'unfinished', '= 0': 'unfinished', '(cards(7) = 0': 'unfinished', 'cards(7) = 0)': 'unfinished', 'card(7) = 0': 'word', 'cards(7) = 0 , 1': 'word', 'cards(seven) = 0': 'word', 'my card > your card': 'word', 'cards(7) is 0': 'word'};
  for (const [text, why] of Object.entries(not)) assert.throws(() => valueOf(text, words), found => found.why === why, `"${text}"`);
});

test('Usable: every way to say it is right, and every mistake has its own answer', () => {
  const at = (mine, his) => state({...ready(3), manualTriggers: ready(3).manualTriggers.map(b => ({...b, availableWhen: b.visibleTo[0] === -1 ? mine : his}))});
  for (const text of ['cards(7) = 0', 'cards(7)=0', 'cards(7) < 1', 'not cards(7) > 0', 'cell(7).count = 0', '0 = cards(7)']) assert.deepEqual(checkUsable(at(text, ''), -1), [], text);
  const wrong = {'': 'empty', 'cards(7) =': 'unfinished', 'cards(7)': 'unfinished', 'card(7) = 0': 'word', 'cards(1) = 0': 'other', 'cards(7) = 1': 'backwards', 'cards(7) > 0': 'backwards', 'cards(0) = 0': 'wrong'};
  for (const [text, key] of Object.entries(wrong)) {
    const [first] = checkUsable(at(text, ''), -1);
    assert.equal(first?.key, '-1:' + key, text);
    assert.ok(first.say && first.hint && first.more && first.light.length && !/[{}]/.test(first.say + first.hint), text);
  }
  assert.deepEqual(checkUsable(at('cards(7) = 0', 'cards(1) = 0'), -2), []);
  assert.equal(checkUsable(at('cards(7) = 0', 'cards(7) = 0'), -2)[0].key, '-2:other');
});

test('a variable: Sam looks at its name, whose it is and where it starts', () => {
  const v = more => ({id: 1, name: 'Score', type: 0, scope: 1, initialValue: '0', ...more}), at = (...variables) => state({...ready(5), variables});
  assert.deepEqual([checkVariable(at(v()), SCORE), checkVariable(at(v({name: ' score '})), SCORE), checkVariable(at(v(), v({id: 2, name: 'Round', scope: 0, initialValue: '1'})), ROUND, [SCORE])], [[], [], []]);
  const lines = found => found.map(f => f.line);
  assert.deepEqual(lines(checkVariable(at(), SCORE)), [0, 1, 2]);
  assert.deepEqual(lines(checkVariable(at(v({name: 'Variable_1', scope: 0})), SCORE)), [0, 1]);
  assert.deepEqual(lines(checkVariable(at(v({scope: 3, initialValue: '5'})), SCORE)), [1, 2]);
  assert.equal(checkVariable(at(v(), v({id: 2, name: 'Points'})), SCORE)[0].key, 'many');
  assert.deepEqual(lines(checkVariable(at(v()), ROUND, [SCORE])), [0, 1, 2], 'Score is not the new one');
});

/** The light of a check when these places are on the page (those after `open`: open). */
const litAt = (step, game, there, open = [], how = 'check') => {
  const now = state(game, {page: step.on}), [first] = step.task.check(now);
  return walk(step, now, now, ref => there.includes(ref) || open.includes(ref) ? {pressed: false, disabled: false, name: {'variables.row:2': 'Round'}[ref], open: open.includes(ref)} : null, {asked: {how, key: first.key}});
};

test('the light belongs to the thing that Sam speaks of: the card of Round is opened first, and the box of Score is never lit for it', () => {
  const step = LESSONS.find(it => it.key === 'three').steps.find(it => it.id === 'round'), to = ready(5);
  const game = {...to, variables: to.variables.map(it => it.name === 'Round' ? {...it, initialValue: '0'} : it)}, round = variableOf(game, 'Round').id, score = variableOf(game, 'Score').id;
  const scoreOpen = ['variables.start', 'variables.start:' + score], rows = ['variables.row:' + round], says = step.task.check(state(game))[0];
  const closed = litAt(step, game, [...scoreOpen, ...rows], ['variables.row:' + score]);
  assert.deepEqual([closed.lit, closed.toPress, closed.say], [rows, true, says.say + ' First open Round: click on it.']);
  assert.equal(litAt(step, game, [...scoreOpen, ...rows], [], 'hint').say, 'First open Round: click on it.');
  const there = ['variables.start', 'variables.start:' + round], open = litAt(step, game, there, rows, 'hint');
  assert.deepEqual([open.lit, open.say], [['variables.start:' + round], says.hint]);
  assert.deepEqual(rightsOf(step, state(game, {page: 'variables'}), state(game), ref => rows.includes(ref) ? {} : null, {asked: {how: 'check', key: says.key}}, closed).places.filter(ref => ref.startsWith('variables.')).sort(), [...rows, ...rows, 'variables.start:' + round].sort());
});

test('a list or a board that hangs open is lit only for the box it belongs to', () => {
  const step = LESSONS.find(it => it.key === 'three').steps.find(it => it.id === 'round'), to = ready(5);
  const game = {...to, variables: to.variables.map(it => it.name === 'Round' ? {...it, scope: 1} : it)}, {id} = variableOf(game, 'Round'), box = 'variables.belongs-to:' + id, rows = ['variables.row:' + id];
  assert.deepEqual([litAt(step, game, ['list.option:Game', box], rows).lit, litAt(step, game, ['list.option:Game'], [box, ...rows]).lit], [[box], ['list.option:Game']]);
  const light = cellBox(8, 'rules.value:/0/actions/0|2');
  assert.deepEqual(light.map(it => it.of), ['rules.value:/0/actions/0|2', 'rules.value:/0/actions/0|2', undefined]);
});

test('every check says which one it is about, wherever there can be several or a card can be closed', () => {
  /** A place that several things have: of which one has to be said. */
  const several = ({card, find, last}) => !!card || !!last || /^\[data-focus="\w+:\{}"]/.test(find ?? ''), which = ref => splitPlace(ref).which;
  each((step, name, chapter, at) => {
    const games = gamesOf(at, step).map(game => state(game)), lights = [...step.light ?? [], ...[...step.asides ?? [], ...step.task?.notes ?? []].flatMap(it => it.light ?? [])];
    for (const light of [...lights, ...findingsOf(step, at).flatMap(it => it.light)]) {
      const places = typeof light.at === 'function' ? games.flatMap(now => refs(light.at(now))) : refs(light.at);
      for (const ref of places) {
        // (the newest one, after Add: nobody can say yet which it is)
        if (several(placeOf(ref)) && !['rules.add', 'players.remove'].includes(ref)) assert.ok(which(ref), `${name}: which ${ref}?`);
        const hangs = ref.startsWith('list.option:') || ref === 'rules.board-done' || ref.startsWith('board.cell:') && ['rules', 'permissions'].includes(step.on);
        if (hangs) assert.ok(light.of, `${name}: whose ${ref}?`);
      }
    }
    const written = [...step.task?.name?.fields ? games.slice(1, 2).flatMap(now => step.task.name.fields(now)) : []];
    for (const field of written) if (several(placeOf(field.type ?? field.pick))) assert.ok(which(field.type ?? field.pick), `${name}: writes into ${field.type ?? field.pick}`);
  });
  for (const place of PLACES) if (place.card) assert.ok(placeOf(place.card) && place.find?.includes('{}') || place.id.startsWith('deck.delete'), place.id);
  assert.deepEqual(['rules.value:/2/actions/0/rule/actions/1|2', 'variables.start:3', 'variables.start', 'deck.exception-when:Points|1', 'buttons.name:0', 'rules.add'].map(cardAround), ['rules.closed:/2', 'variables.row:3', null, 'deck.open:Points', null, null]);
  assert.equal(placeSelector('deck.exception-when:Points|1'), ':has(> [data-place="deck.open:Points"]) [data-place="deck.exception-when:1"]');
});

test('the deck: the player says where it starts and that nobody looks, and Sam sees every mistake', () => {
  const done = ready(1), at = (cell, seen) => state({...done, startingPosition: cell, grid: {...done.grid, 0: {...done.grid[0], ...seen}}});
  assert.deepEqual(checkDeck(state(done)), []);
  assert.equal(checkDeck(state(ready(0))).length, 2, 'nothing is right before he begins');
  const said = [4, 7, 1, 5].map(cell => checkDeck(at(cell, {}))[0]);
  assert.equal(new Set(said.map(f => f.say)).size, 4, 'each wrong place has its own words');
  assert.match(said[3].say, /cell 5/);
  const looks = [{visibility: 2}, {visibility: 4, visibleTo: [-1]}, {visibility: 4, visibleTo: [-2]}].map(seen => checkDeck(at(0, seen))[0]);
  assert.deepEqual([looks.map(f => f.line), new Set(looks.map(f => f.say)).size], [[1, 1, 1], 3]);
  for (const finding of [...said, ...looks, ...checkDeck(state(ready(0)))]) assert.ok(finding.say && finding.hint && finding.light.length && !/[{}]/.test(finding.say + finding.hint), finding.key);
  // It doesn't lie right before he puts it there
  const step = LESSONS[0].steps.find(s => s.id === 'deck'), size = LESSONS[0].steps.find(s => s.id === 'size');
  assert.ok(LESSONS[0].steps.indexOf(step) > LESSONS[0].steps.findIndex(s => s.id === 'cards') && step.on === 'board');
  assert.ok(!LESSONS[0].steps.slice(0, LESSONS[0].steps.indexOf(step)).some(s => givesOf(s).includes('board.deck-here')));
  assert.ok(!size.works(state({...ready(1), width: 2, height: 2})).some(ref => ref.includes('fewer')), 'the cell of the deck stays');
});

test('the empty cells: Sam sees which are still there, and when a place of theirs is gone', () => {
  const marked = cells => { const game = ready(1); return state({...game, grid: Object.fromEntries(Object.entries(game.grid).map(([id, c]) => [id, {...c, unused: cells.includes(+id)}]))}); };
  const all = [2, 3, 4, 5, 6, 8], keys = cells => checkUnused(marked(cells)).map(f => f.key);
  assert.deepEqual([keys(all), keys([]), keys([2, 3]), keys([...all, 7]), keys([1, 7])], [[], ['left'], ['left'], ['mine'], ['mine', 'his', 'left']]);
  assert.match(checkUnused(marked(all.slice(1)))[0].say, /cell 2/);
  for (const cells of [[], [2], all.slice(1), [1, 7]]) for (const f of checkUnused(marked(cells))) assert.ok(f.say && f.hint && f.light.length && !/[{}]/.test(f.say + f.hint), f.key);
  for (let chapter = 0; chapter <= LESSONS.length; chapter++) assert.deepEqual(Object.values(ready(chapter).grid).filter(c => c.unused).map(c => c.id), chapter > 1 ? all : [], 'chapter ' + chapter);
});

test('what was made before a step is finished, what he makes now is not', () => {
  const all = ready(1), before = {...all, players: all.players.slice(0, 1)}, later = {...before, players: [...before.players, {id: -2}], manualTriggers: [...before.manualTriggers, {id: 99}]};
  const is = (thing, draft, goesOn, adds, base = before) => isFinished(thing, base, draft, goesOn, adds);
  assert.deepEqual(['player:0', 'player:1', 'button:0', 'button:1'].map(thing => is(thing, later)), [true, false, true, false]);
  assert.deepEqual([is('variable:' + ready(4).variables[0].id, ready(5), null, false, ready(4)), is('variable:' + ready(5).variables[1].id, ready(5), null, false, ready(4))], [true, false]);
  const own = {description: '', triggers: [], actions: []}, withNew = {...before, rules: [own, ...before.rules]};
  assert.deepEqual([is('/rules/0', withNew), is('/rules/1', withNew), is('/rules/1/actions/0', withNew), is('/rules/1', withNew, null, true)], [false, true, true, true], 'wherever it stands now');
  const twice = {...before, rules: [...before.rules, ...before.rules]};
  assert.deepEqual([is('/rules/0', twice), is('/rules/' + before.rules.length, twice)], [true, false], 'a copy is his');
  // He goes on with a rule of before: its own parts stay, more can be added
  const four = ready(4), index = four.rules.length - 1, goesOn = game => ruleWith(game, POINTS_RULE, BUILT_IN_4);
  assert.ok(goesOn(four));
  const more = {...four, rules: four.rules.map((r, i) => i === index ? {...r, actions: [...r.actions, {id: 2, parameters: []}]} : r)}, at = '/rules/' + index;
  const last = four.rules[index].actions.length;
  assert.deepEqual([is(at, more, goesOn, false, four), is(at, more, goesOn, true, four), is(`${at}/actions/0`, more, goesOn, false, four), is(`${at}/actions/${last}`, more, goesOn, false, four), is('/rules/0', more, goesOn, false, four)],
    [true, false, true, false, true]);
});

test('only what the step needs works', () => {
  const there = {'bar.build': {pressed: false}, 'board.tool:Who sees it': {pressed: false}};
  const at = (id, more = {}, along = {told: 9}, game = ready(1)) => {
    const step = LESSONS.flatMap(c => c.steps).find(s => s.id === id), now = state(game, more), look = ref => there[ref] ?? null;
    return rightsOf(step, now, now, look, along, walk(step, now, now, look, along));
  };
  // At the table: the lit button, nothing else, and no page is his
  const first = at('first-card', {page: 'table'});
  assert.deepEqual([first.places.includes('table.button:Play a card'), first.page], [true, false]);
  assert.ok(!first.places.some(ref => ref.startsWith('seats.') || ref === 'table.again' || ref === 'bar.build'));
  // While he builds, the page is his; once Sam has said it is right, or before all was told, it is not
  const none = {...ready(1), rules: []}, told = LESSONS[1].steps.find(s => s.id === 'rule');
  assert.ok(told.tells.length && !at('usable', {page: 'buttons'}, {told: 0}).page && at('usable', {page: 'buttons'}).page, 'not before all was told');
  assert.deepEqual([at('rule', {page: 'rules'}, {told: 9}, none).page, at('rule', {page: 'rules'}, {told: 9, answered: true}, none).page], [true, false]);
  // On another page only the way back works
  assert.deepEqual(at('rule', {page: 'players'}, {told: 9}, none), {places: ['menu:rules'], page: false});
});

test('a second time through a step nothing is told again, and Sam has a short line for it', () => {
  each((step, name) => {
    if (step.redo) assert.ok(step.again && step.again.length <= 60, `${name}: ${step.again}`);
  });
  const sit = LESSONS[0].steps.find(s => s.id === 'sit'), lobby = state(ready(1), {page: 'table', table: table({started: false, seat: null})});
  const say = again => walk(sit, lobby, lobby, nowhere, {told: again ? Infinity : 0, again}).say;
  assert.notEqual(say(true), say(false));
  assert.equal(say(true), sit.again);
  const look = LESSONS[0].steps.find(s => s.id === 'look');
  assert.deepEqual([isDone(look, lobby, lobby, {}), isDone(look, lobby, lobby, {again: true})], [false, true], 'what is only told is left out');
  const rule = LESSONS[0].steps.find(s => s.id === 'rule'), built = state(ready(1)), empty = state({...ready(1), rules: []});
  assert.deepEqual([isDone(rule, built, built, {}), isDone(rule, built, built, {again: true}), isDone(rule, empty, empty, {again: true})], [false, true, false], 'what is right already is not checked again');
});

test('what Sam says stays as long as it takes to read', () => {
  assert.ok(readingTime('No? Too late!') >= 1500 && readingTime(COMMON.wandered) < 6000);
  const long = LESSONS.flatMap(c => c.steps.flatMap(s => (s.choices ?? []).map(c => c.say))).filter(Boolean).sort((a, b) => b.length - a.length)[0];
  assert.ok(readingTime(long) > 2000);
});

test('Sam writes what he says: quick, never longer than it takes to read, and his calls are there at once', () => {
  const said = LESSONS.flatMap(c => c.steps.flatMap(s => [s.say, s.again, ...(s.talk ?? []).map(t => t.say), ...(s.tells ?? []).map(t => t.say), ...(s.asides ?? []).map(a => a.say), ...(s.remarks ?? []).flatMap(r => r.say)])).filter(Boolean);
  for (const line of said) assert.ok(writingTime(line) <= 2500 && writingTime(line) < readingTime(line), line);
  assert.equal(Math.max(...said.map(writingTime)), 2500);
  assert.ok(writingTime('Your card, Nora!') < 500);
  // Letter by letter through all the texts of a line ("When" and the rest of it are two), to the last one
  const texts = ['When', ': it starts.', '', 'Do'], whole = texts.join('');
  const seen = Array.from({length: whole.length}, (_, i) => nextLetter(texts, (i + .5) / whole.length)).map(({text, at}) => texts[text][at]).join('');
  assert.equal(seen, whole);
  assert.deepEqual([nextLetter(texts, 1), nextLetter([], 0), nextLetter([''], 0)], [null, null, null]);
  // What stood there already isn't written and said again: "First open Round" is the new part, and when it is open nothing is new
  const wrong = 'Round 1!', more = wrong + ' First open Round.';
  assert.deepEqual([newFrom(wrong, ''), newFrom(wrong, 'Yes!'), newFrom(more, wrong), newFrom(wrong, more), newFrom(wrong, wrong), newFrom('Yes', 'Yesterday'), newFrom('', wrong)], [0, 0, 9, 8, 8, 0, 0]);
  assert.deepEqual(['HEY! I was still thinking!', 'Hey, that is MY button!', 'They lie there.', 'Your card!'].map(isCall), [true, true, false, false]);
});

test('in a formula only the words he handed out are offered, and none before chapter 3', () => {
  const words = key => [...givenAt(LESSONS, key, 99, FROM_START)].filter(ref => ref.startsWith(WORD)).map(ref => ref.slice(WORD.length));
  assert.deepEqual(LESSONS.slice(0, 5).map(c => words(c.key)), [[], [], ['cards'], ['cards', 'and', 'cell', 'top', 'rank'], ['cards', 'and', 'cell', 'top', 'rank', 'changed']]);
});

test('what is on its way keeps its room and is not seen', () => {
  assert.equal(arrivingSheetOf([]), '');
  assert.equal(arrivingSheetOf(['menu:whatever-else', 'piece:moveCard'].filter(ref => !placeOf(ref))), '');
  const sheet = arrivingSheetOf(['buttons.usable', 'board.tool:Pick']);
  assert.ok(sheet.includes('opacity: 0 !important') && sheet.includes('"board.tool:Pick"') && !sheet.includes('display: none'));
});

const step = (id, ...parameters) => ({id, parameters: parameters.map(([key, value]) => ({id: key, value}))});
const inner = (condition, ...actions) => ({rule: {description: '', triggers: condition === null ? [] : [step(8, ...condition === undefined ? [] : [[13, condition]])], actions}});
const BOTH = 'cards(7) = 1 and cards(1) = 1', HIGHER = 'cell(7).top.rank > cell(1).top.rank', LOWER = 'cell(1).top.rank > cell(7).top.rank';
const four = ready(4), five = ready(5), score = String(four.variables[0].id), round = String(five.variables[1].id);
const point = who => step(7, [12, score], [10, who]);
/** The rules of chapter 3, and the new one behind them. */
const points = (when, ...actions) => ({...five, rules: [...ready(3).rules, {description: '', triggers: when === null ? [] : [step(8, ...when === undefined ? [] : [[13, when]])], actions}]});
const checkPoints = (game, asks) => checkRule(state(game), POINTS_RULE, asks);

test('the point: any way that asks the same is right, the pieces are looked at one by one', () => {
  const whole = {when: 0, mine: 0, 'mine.point': 1, his: 0, 'his.point': 1};
  assert.deepEqual(BUILT_IN_4, whole);
  const [mine, his] = [inner(HIGHER, point('-1')), inner(LOWER, point('-2'))];
  for (const does of [[mine, his], [his, mine], [inner('cell(1).top.rank < cell(7).top.rank', point('-1')), his], [inner(HIGHER, step(7, [12, score], [10, '-1'], [9, '1'])), his]])
    for (const when of [BOTH, 'cards(1) = 1 and cards(7) = 1', 'cards(7) + cards(1) = 2', 'cards(1) > 0 and cards(7) > 0']) assert.deepEqual(checkPoints(points(when, ...does), whole), [], when);
  const first = (when, does, asks = whole) => checkPoints(points(when, ...does), asks)[0];
  const about = {
    'no when': [first(null, []), /no When/], 'no option': [first(undefined, []), /which one/], 'only mine': [first('cards(7) = 1', []), /my card\?/], 'only his': [first('cards(1) = 1', []), /your card\?/],
    or: [first('cards(7) = 1 or cards(1) = 1', []), /We need both/], word: [first('both cards', []), /both/], 'no if': [first(BOTH, []), /nobody looks/],
    'his if': [first(BOTH, [mine]), /And I get nothing/], 'no question': [first(BOTH, [inner(null, point('-1')), his]), /no question/], lower: [first(BOTH, [inner(LOWER, point('-1'))], {mine: 0, 'mine.point': 1}), /other way round/],
    equal: [first(BOTH, [inner(HIGHER.replace('>', '>='), point('-1')), his]), /same/], 'no point': [first(BOTH, [inner(HIGHER), his]), /nothing happens/],
    everybody: [first(BOTH, [inner(HIGHER, step(7, [12, score])), his]), /BOTH/], 'other player': [first(BOTH, [inner(HIGHER, point('-2')), his]), /not fair/], both: [first(BOTH, [inner(HIGHER, point('-1,-2')), his]), /Only you/],
    'no variable': [first(BOTH, [inner(HIGHER, step(7, [10, '-1'])), his]), /to what/], three: [first(BOTH, [inner(HIGHER, step(7, [12, score], [10, '-1'], [9, '3'])), his]), /One at a time/],
    'an if too many': [first(BOTH, [mine, his, inner(HIGHER, point('-1'))]), /./],
  };
  for (const [name, [found, words]] of Object.entries(about)) {
    assert.ok(found?.light.length && found.hint, name + ' ' + JSON.stringify(found));
    assert.match(found.say, words, name);
    assert.ok(!/[{}]/.test(found.say + found.hint), name);
  }
  assert.equal(first(BOTH, [], {when: 0}), undefined, 'only its When is asked for');
  assert.equal(first(BOTH, [mine], {when: 0, mine: 0, 'mine.point': 1}), undefined);
  assert.ok(ruleWith(points(BOTH, mine, step(null)), POINTS_RULE, {mine: 0, 'mine.point': 1}), 'a new empty Do breaks nothing that was made');
});

test('the next round: what goes back, in which order, and the round', () => {
  const [mine, his] = [inner(HIGHER, point('-1')), inner(LOWER, point('-2'))], back = from => step(2, [1, from], [2, '0']), pause = step(11, [20, '2']), mix = step(3, [5, '0']), next = step(7, [12, round]);
  const all = {pause: 0, 'back-mine': 1, 'back-his': 2, mix: 3, round: 4}, check = (...does) => checkPoints(points(BOTH, mine, his, ...does), all);
  assert.deepEqual([check(pause, back('7'), back('1'), mix, next), check(pause, back('1'), back('7'), next, mix), check(next, pause, back('7'), back('1'), mix)], [[], [], []]);
  const first = (...does) => check(...does)[0];
  for (const [found, words] of [
    [first(), /fly away/], [first(step(11), back('7'), back('1'), mix, next), /one second/], [first(pause, back('1'), mix, next), /Your card still/], [first(pause, back('7'), mix, next), /And my card/],
    [first(pause, back('7'), back('7'), mix, next), /./], [first(pause, back('7'), back('1'), next), /on top/], [first(pause, back('7'), back('1'), mix), /old number/],
    [first(back('7'), pause, back('1'), mix, next), /other way round/], [first(pause, mix, back('7'), back('1'), next), /everybody knows/],
  ]) assert.match(found?.say ?? '', words, JSON.stringify(found));
  const early = checkPoints(points(BOTH, pause, back('7'), back('1'), mine, his, mix, next), all)[0];
  assert.match(early.say, /before we look/);
});

/** Plays a round of the rule as the engine does: from top to bottom. */
function playRound(steps) {
  const lies = {mine: true, his: true}, got = {looked: 0, seen: false, mixed: false, rounds: 0};
  for (const name of steps) {
    if (name === 'mine' || name === 'his') got.looked += lies.mine && lies.his ? 1 : 0; // (an empty place has no card to compare)
    else if (name === 'pause') got.seen = lies.mine && lies.his;
    else if (name === 'mix') got.mixed = !lies.mine && !lies.his;
    else if (name === 'round') got.rounds++;
    else lies[name.slice(5)] = false;
  }
  return got;
}

test('every order that Sam takes gives the same points, and the same next round', () => {
  const parts = {mine: inner(HIGHER, point('-1')), his: inner(LOWER, point('-2')), pause: step(11, [20, '2']), 'back-mine': step(2, [1, '7'], [2, '0']), 'back-his': step(2, [1, '1'], [2, '0']), mix: step(3, [5, '0']), round: step(7, [12, round])};
  const asks = {'mine': 0, 'mine.point': 0, 'his': 0, 'his.point': 0, pause: 0, 'back-mine': 0, 'back-his': 0, mix: 0, round: 0};
  const orders = names => names.length < 2 ? [names] : names.flatMap(name => orders(names.filter(it => it !== name)).map(rest => [name, ...rest]));
  let taken = 0;
  for (const order of orders(Object.keys(parts))) {
    const right = !checkPoints(points(BOTH, ...order.map(name => parts[name])), asks).length, got = playRound(order);
    assert.equal(right, got.looked === 2 && got.seen && got.mixed && got.rounds === 1, order.join(' '));
    taken += right;
  }
  assert.ok(taken > 20, 'and there are many: ' + taken);
});

test('Amount: asked for once, and then as he likes', () => {
  const step4 = LESSONS.find(c => c.key === 'won').steps.find(s => s.id === 'mine'), more = (who, ...settings) => step(7, [12, score], [10, who], ...settings);
  const check = (...actions) => step4.task.check(state(points(BOTH, ...actions)));
  const [none, open, empty, two] = [inner(HIGHER, more('-1')), inner(HIGHER, more('-1', [null, ''])), inner(HIGHER, more('-1', [9, ''])), inner(HIGHER, more('-1', [9, '2']))].map(it => check(it)[0]);
  assert.match(none.hint, /pick Amount/);
  assert.deepEqual([none.light[0].at, open.light[1].at, empty.light[0].at], ['rules.option:/3/actions/0/rule/actions/0', 'rules.setting:/3/actions/0/rule/actions/0|3', 'rules.value:/3/actions/0/rule/actions/0|3']);
  assert.ok(empty.say !== none.say && two.say);
  assert.deepEqual([check(inner(HIGHER, more('-1', [9, '1']))), check(inner(HIGHER, more('-1')), inner(LOWER, more('-2', [9, '1'])))], [[], []]);
  // What was asked for in one step may go in the next: with it or without it, the rule is right
  for (const settings of [[], [[9, '1']]]) assert.ok(ruleWith(points(BOTH, inner(HIGHER, more('-1', ...settings)), inner(LOWER, more('-2', ...settings))), POINTS_RULE, BUILT_IN_4));
});

test('names look like the others: Sam asks, and writes only what is different', () => {
  const [won, three] = ['won', 'three'].map(key => LESSONS.find(c => c.key === key));
  const task = (chapter, id) => chapter.steps.find(s => s.id === id).task;
  const called = (game, name, as) => ({...game, variables: game.variables.map(v => v.name === name ? {...v, name: as} : v)});
  for (const [{name}, game, what, typed] of [[task(won, 'score'), ready(4), 'Score', 'score'], [task(three, 'round'), five, 'Round', 'round']]) {
    assert.ok(name.has(game) && !name.has(called(game, what, typed)));
    assert.match(name.ask(called(game, what, typed)), new RegExp(`^With a big ${what[0]} it looks like the others`));
    assert.match(name.ask(called(game, what, what.toUpperCase())), new RegExp(`: ${what}\\.`));
    assert.deepEqual(name.fields(state(game)), [{type: 'variables.name:' + variableOf(game, what).id, text: what}]);
  }
  // The rule and its two Ifs: what he has named himself stays
  const {name} = task(won, 'his'), game = structuredClone(ready(4)), rule = game.rules[3];
  assert.ok(name.has(game));
  rule.description = rule.actions[1].rule.description = '';
  rule.actions[0].rule.description = 'Mine!';
  assert.ok(!name.has(game));
  assert.deepEqual(name.fields(state(game)), [{type: 'rules.name:/3', text: 'Who gets the point?'}, {type: 'rules.name:/3/actions/1/rule', text: 'Sam’s card is higher'}]);
  rule.actions.reverse();
  rule.actions[1].rule.description = '';
  assert.deepEqual(name.fields(state(game)).map(it => it.text), ['Who gets the point?', 'Sam’s card is higher', 'My card is higher']);
});

test('a rule has two parts: a line for each, the words in the colours of the picture', () => {
  const [page] = LESSONS[0].steps.find(step => step.id === 'rule').talk, lines = page.say.split('\n');
  assert.deepEqual(lines, ['When: what starts it.', 'Do: what happens then. Like this one:']);
  // ... and only there: no other page is cut in lines
  each((step, name) => { for (const other of step.talk ?? []) if (other !== page) assert.ok(!other.say.includes('\n'), name); });
  const stage = readFileSync(join(app, 'tutorial/stage.component.ts'), 'utf8');
  for (const colour of ['#62b4ff', '#7fdc90']) assert.ok(stage.split(colour).length > 2, 'the picture has it, and so has the word');
});

test('Sam hides the points while the rule is built, and the player shows them again', () => {
  const won = LESSONS.find(c => c.key === 'won'), {trick} = won.steps.find(s => s.id === 'when'), see = won.steps.find(s => s.id === 'see');
  const game = structuredClone(ready(4)), who = visibility => state({...game, variables: [{...game.variables[0], visibility}]});
  assert.ok(trick.when(state(game), state(game)) && !see.task.check(state(game)).length);
  trick.does(game);
  assert.ok(!isSeen(variableOf(game, 'Score')) && !trick.when(state(game), state(game)), 'once');
  const nobody = {audiences: [], playerIds: [], teamIds: []};
  const wrong = [nobody, {...nobody, audiences: [1]}, {...nobody, audiences: [3], playerIds: [-1]}].map(it => see.task.check(who(it))[0]);
  assert.equal(new Set(wrong.map(it => it.say)).size, 3);
  for (const it of [{...nobody, audiences: [0]}, {...nobody, audiences: [0, 1]}, {...nobody, audiences: [3], playerIds: [-1, -2]}]) assert.deepEqual(see.task.check(who(it)), []);
  // Nobody hid them: nothing to find out, and nothing to repair
  for (const id of ['hidden', 'see']) assert.ok(won.steps.find(s => s.id === id).mended.when(state(ready(4)), state(ready(4))), id);
});

test('"Do it for me" is only on a page that is served to try the chapters out: what is built never asks for it', () => {
  const files = (function read(dir) {
    return readdirSync(dir, {withFileTypes: true}).flatMap(f => f.isDirectory() ? ['node_modules', 'bin', 'obj', 'wwwroot', '.angular', 'dist'].includes(f.name) ? [] : read(join(dir, f.name)) : /\.(html|ts|js|mjs|json|cs|webmanifest)$/.test(f.name) ? [join(dir, f.name)] : []);
  })(join(client, '..')).filter(file => !file.includes('ClientApp' + sep + 'tests' + sep) && readFileSync(file, 'utf8').includes('cge-try'));
  assert.deepEqual(files.map(file => basename(file)).sort(), ['do-it.ts', 'tutorial.component.ts'], 'nobody else speaks of it');
  assert.ok(!/cge-try/.test(readFileSync(join(client, 'src/index.html'), 'utf8')));
  const runner = readFileSync(join(app, 'tutorial/tutorial.component.ts'), 'utf8');
  assert.match(runner, /if \(document\.querySelector\('meta\[name="cge-try"\]\[content="sam"\]'\)\) void keepsTrying\(\(\) => import\('\.\/do-it'\)\)/);
  assert.equal(runner.match(/import\('\.\/do-it'\)/g).length, 1);
  assert.match(runner, /in \(this\.tries\(\)\?\.WORK \?\? \{\}\)/);
});

test('the winner: the one whose Score just changed', () => {
  const asks = {when: 0, end: 1}, win = (trigger, ...actions) => ({...five, rules: [...ready(4).rules, {description: '', triggers: trigger ? [trigger] : [], actions}]});
  const when = step(7, [19, score], [7, '3']), check = game => checkRule(state(game), WIN_RULE, asks);
  assert.deepEqual([check(win(when, step(12, [45, 'changed']))), check(five)], [[], []]);
  for (const [game, words] of [
    [win(null, step(12, [45, 'changed'])), /no When/], [win(step(7), step(12, [45, 'changed'])), /which one/], [win(step(7, [19, round], [7, '3']), step(12, [45, 'changed'])), /not Score/],
    [win(step(7, [19, score]), step(12, [45, 'changed'])), /first point/], [win(step(7, [19, score], [7, '5']), step(12, [45, 'changed'])), /3 points/], [win(when), /nothing happens/],
    [win(when, step(12)), /who won/], [win(when, step(12, [45, ''])), /which one/], [win(when, step(12, [45, '-1'])), /always the same/], [win(when, step(12, [45, 'winner'])), /not the word/],
  ]) {
    const [found] = check(game);
    assert.match(found?.say ?? '', words, JSON.stringify(found));
    assert.ok(found.hint && found.light.length, found.say);
  }
});

test('the shuffle rule: at the start, and of the deck', () => {
  const rules = ready(2).rules, check = (...more) => checkRule(state({...ready(3), rules: [...rules, ...more]}), SHUFFLE_RULE, ALL_OF_IT);
  assert.deepEqual(check({triggers: [step(0)], actions: [step(3, [5, '0'])]}), []);
  const all = [[], [{triggers: [], actions: []}], [{triggers: [step(-1)], actions: [step(3, [5, '0'])]}], [{triggers: [step(0)], actions: []}], [{triggers: [step(0)], actions: [step(2, [1, '0'], [2, '7'])]}],
    [{triggers: [step(0)], actions: [step(3)]}], [{triggers: [step(0)], actions: [step(3, [5, ''])]}], [{triggers: [step(0)], actions: [step(3, [5, '7'])]}], [{triggers: [step(0)], actions: [step(null)]}]];
  const said = all.map(rules => check(...rules)[0]);
  for (const found of said) assert.ok(found?.say && found.hint && found.light.length, JSON.stringify(found));
  assert.ok(new Set(said.map(f => f.say)).size >= 8, 'each its own words');
});

test('a match is told round by round: whose point it was, and nobody\'s', () => {
  const match = LESSONS.find(c => c.key === 'three').steps.find(s => s.id === 'match');
  const at = (round, mine, his) => state(five, {page: 'table', table: table({value: (name, player) => name === 'Round' ? round : player === -1 ? mine : his})});
  const which = (before, now) => match.remarks.findIndex(remark => remark.when(now, before));
  assert.deepEqual([which(at(1, 0, 0), at(2, 0, 1)), which(at(2, 0, 1), at(3, 1, 1)), which(at(3, 1, 1), at(4, 1, 1)), which(at(4, 1, 1), at(4, 1, 1))], [0, 1, 2, -1]);
  assert.deepEqual(LESSONS.find(c => c.key === 'three').steps.find(s => s.id === 'let-you').deck, [], 'then a real shuffle');
});

// ---- Chapter 7: the variants

const seven = ready(7), inWay = id => wayOf(seven, id), sevenStep = id => LESSONS.find(c => c.key === 'luck').steps.find(s => s.id === id);
/** What Sam says first when this is changed in a variant that is ready (or in the game, as it was before). */
const saysOf = (id, game, change) => {
  const made = structuredClone(game);
  change(made);
  const found = sevenStep(id).task.check(state(made, {variant: sevenStep(id).in}));
  for (const it of found) assert.ok(it.say && it.hint + it.light.map(l => l.say ?? '').join('') && it.light.length && !/[{}]|undefined/.test(it.say + it.hint), `${id}: ${JSON.stringify(it)}`);
  return found[0]?.say ?? '';
};

test('Boom!: only the third If, any way that asks for twins is right, and all points go', () => {
  const points = game => game.rules.find(rule => rule.actions.some(it => it.rule)), twins = game => points(game).actions[2].rule;
  const says = change => saysOf('boom', inWay('boom'), change), asks = value => says(game => { twins(game).triggers[0].parameters[0].value = value; });
  const does = (...ps) => says(game => { twins(game).actions = [step(6, ...ps)]; });
  assert.equal(says(() => {}), '');
  assert.equal(asks('cell(1).top.rank = cell(7).top.rank'), '');
  assert.equal(does([12, '1'], [9, '0'], [10, '-1,-2']), '');
  for (const [said, words] of [
    [says(game => points(game).actions.splice(2, 1)), /none yet/], [says(game => { twins(game).triggers = []; }), /no question/], [asks(''), /empty/], [asks('cell(7).top.rank ='), /missing/], [asks('cards(7) = cards(1)'), /don’t know/],
    [asks('cell(7).top.rank > cell(1).top.rank'), /who is higher/], [asks('cell(7).top.rank >= cell(1).top.rank'), /other cards too/], [asks('cell(7).top.rank != cell(1).top.rank'), /NOT the same/],
    [says(game => { twins(game).actions = []; }), /nothing happens/], [says(game => { twins(game).actions = [step(7, [12, '1'], [10, '-2'])]; }), /still adds/], [does(), /But where/], [does([12, '2'], [9, '0']), /not Score/],
    [does([12, '1']), /Which number/], [does([12, '1'], [9, '']), /still empty/], [does([12, '1'], [9, '5']), /nothing left/], [does([12, '1'], [9, '0'], [10, '-1']), /YOUR points/], [does([12, '1'], [9, '0'], [10, '-2']), /MY points/],
    [says(game => { const {actions} = points(game); actions.push(...actions.splice(2, 1)); }), /gone already/],
  ]) assert.match(said, words);
});

test('the hands: who sees which, how the cards lie, how many one may draw, and where they fly', () => {
  const three = inWay('three-cards'), hands = change => saysOf('hands', three, change), fan = change => saysOf('fan', three, change), moves = (...to) => saysOf('moves', three, game => to.forEach((cell, i) => { game.rules[i].actions[0].parameters[1].value = cell; }));
  const draw = (mine, his = 'cards(2) < 3') => saysOf('draw', three, game => { [game.manualTriggers[0].availableWhen, game.manualTriggers[1].availableWhen] = [mine, his]; });
  const sees = (cell, ...who) => game => Object.assign(game.grid[cell], who.length ? {visibility: 4, visibleTo: who} : {visibility: 2});
  assert.deepEqual([hands(() => {}), fan(() => {}), draw('cards(8) < 3'), draw('3 > cards(8)', 'cards(2) <= 2'), moves('8', '2')], ['', '', '', '', '']);
  for (const [said, words] of [
    [hands(game => { game.grid[8] = {id: 8, unused: true}; }), /Cell 8 is still not used/], [hands(sees(8)), /Everybody/], [hands(game => { delete game.grid[8]; }), /Everybody can look into your/], [hands(game => { delete game.grid[2]; }), /into MY/], [hands(game => { game.grid = {}; }), /./], [fan(game => { game.grid = {}; }), /both hands still lie/], [hands(sees(2, -1)), /./], [hands(sees(8, -2)), /I can see your cards/], [hands(game => { delete game.grid[4].unused; }), /Cell 4 is back/],
    [fan(game => { delete game.grid[8].layout; }), /On cell 8/], [fan(game => { delete game.grid[8].layout; delete game.grid[2].layout; }), /both hands still lie/], [fan(game => { delete game.grid[2].take; }), /./],
    [draw('cards(7) = 0'), /your place on the table/], [draw(''), /whole deck/], [draw('cards(8) <= 3'), /fourth/], [draw('cards(8) > 3'), /wrong way round/], [draw('cards(8) = 0'), /never three/], [draw('cards(2) < 3'), /MY hand/],
    [draw('cards(8) < 3', 'cards(8) < 3'), /YOUR hand/], [draw('cards(8) <'), /whole question/], [draw('card(8) < 3'), /don’t know/], [draw('cards(8) != 3'), /many hands/],
    [moves('7'), /still flies/], [moves('2'), /MY hand/], [moves('3'), /cell 3/], [moves(''), /empty/], [moves('8', '8'), /YOUR hand/],
  ]) assert.match(said, words);
});

test('a hand with both colours: Sam says at once what happened, and how a colour goes away again', () => {
  const step = LESSONS.find(it => it.key === 'luck').steps.find(it => it.id === 'hands'), sky = '#BAE1FF', peach = '#FFDFBA';
  const shown = (seen, pressed = [], along = {}) => {
    const game = inWay('three-cards');
    for (const [cell, who] of Object.entries(seen)) Object.assign(game.grid[cell], {visibility: 4, visibleTo: who});
    const now = state(game, {variant: 'three-cards'});
    return walk(step, now, now, ref => ({pressed: pressed.includes(ref), disabled: false}), along);
  };
  const plain = shown({8: [-1], 2: [-2]}).say;
  for (const [cell, name, colour, own] of [[8, 'Player 2', 'blue', -1], [2, 'Player 1', 'orange', -2]]) {
    const says = new RegExp(`^Two colours! .*BOTH.* cell ${cell}\\. .* added\\. Click cell ${cell} once more with ${colour} \\(${name}\\), and ${colour} is gone\\.$`);
    for (const both of [[-1, -2], [-2, -1]]) for (const along of [{}, {asked: {how: 'check', key: 'other:' + cell}}]) assert.match(shown({8: [-1], 2: [-2], [cell]: both}, [], along).say, says);
    const lit = (...pressed) => { const {lit, toPress} = shown({[cell]: [-1, -2]}, pressed); return [lit, toPress]; }, tool = 'board.tool:Who sees it';
    assert.deepEqual([lit(), lit(tool), lit(tool, 'board.seen:' + name)], [[[tool], true], [['board.seen:' + name], true], [['board.cell:' + cell], true]]);
    assert.equal(shown({8: [-1], 2: [-2], [cell]: [own]}).say, plain, 'it goes away by itself');
  }
  // (the colours are those of the page: Player 1 is the first one of the list)
  const colours = readFileSync(join(app, 'shared/models/enums/color.enum.ts'), 'utf8'), [first, second] = [...colours.matchAll(/background: ColorEnum\.(\w+)/g)].map(it => it[1]);
  assert.deepEqual([first, second].map(name => colours.match(new RegExp(`\\b${name} = .*(#\\w+)`))[1]), [peach, sky]);
});

test('a variant remembers only what is different: Sam says it where the first one is made, and the ace of our game is in Three cards too', () => {
  const step = (key, id) => LESSONS.find(it => it.key === key).steps.find(it => it.id === id), secret = /remembers only what is different/;
  assert.match(step('luck', 'ways').tells.map(it => it.say).join(' '), new RegExp(secret.source + '.*everything else.*when we change our game, Boom! changes too', 'i'));
  assert.match(step('beats', 'words-three').go, new RegExp(secret.source + '.*Three cards has the strong ace now, too', 'i'));
  assert.ok(!/is a copy of/.test(JSON.stringify(LESSONS.flatMap(it => it.steps).filter(it => it.opens))), 'a copy would not change with our game');
  // (and that is so: the file of the variant has no cards of its own)
  const file = ready(11);
  assert.equal(file.variants.find(it => it.id === 'three-cards').changes.cardColumns, undefined);
  assert.equal(wayOf(file, 'three-cards').cardColumns.rank.options.find(it => it.id === 1).number, 14);
});

test('nobody said who begins: Sam says so before the first card that is chosen, and waits', () => {
  const {steps} = LESSONS.find(it => it.key === 'luck'), at = steps.findIndex(it => it.samMoves), choose = steps[at - 1];
  assert.match(choose.say, /YOU choose! But who begins\? Nobody told us that, so I wait/);
  assert.ok(!choose.samMoves && !choose.samPlays, 'he does wait');
});

test('face down: each place is seen by its owner only, and the rule turns both cards over before they lie there for a moment', () => {
  const step = id => LESSONS.find(it => it.key === 'twice').steps.find(it => it.id === id), game = wayOf(ready(8), 'three-cards');
  const find = (id, change) => {
    const made = structuredClone(game);
    change(made);
    const found = step(id).task.check(state(made, {variant: 'three-cards'}));
    for (const it of found) assert.ok(it.say && it.hint + it.light.map(l => l.say ?? '').join('') && it.light.length && !/[{}]|undefined/.test(it.say + it.hint), JSON.stringify(it));
    return found[0]?.say ?? '';
  };
  const down = change => find('down', change), turn = change => find('turn', game => change(points(game), game)), points = game => game.rules.find(rule => rule.actions.some(it => it.rule)), at = rule => rule.actions.findIndex(it => it.id === 14);
  const sees = (cell, visibility, ...visibleTo) => game => Object.assign(game.grid[cell], {visibility, visibleTo}), cells = value => rule => { rule.actions[at(rule)].parameters[0].value = value; }, moves = to => rule => rule.actions.splice(to, 0, ...rule.actions.splice(at(rule), 1));
  const more = (id, value) => rule => rule.actions[at(rule)].parameters.push({id, value});
  for (const right of [down(() => {}), turn(() => {}), turn(cells('1,7')), turn(moves(0)), turn(more(4, '2')), turn(more(11, '-1,-2'))]) assert.equal(right, '');
  for (const [said, words] of [
    [down(sees(7, 2)), /still see your card/], [down(sees(1, 2)), /still see MY card/], [down(sees(7, 3)), /Nobody sees your card/], [down(sees(1, 3)), /not even me/], [down(sees(7, 4, -2)), /that was the trick/], [down(sees(1, 4, -2, -1)), /before you choose/],
    [down(game => { game.grid[7] = {id: 7, unused: true}; }), /not used any more/],
    [turn(rule => rule.actions.splice(at(rule), 1)), /nobody turns them over/], [turn(rule => { rule.actions[at(rule)].parameters = []; }), /which ones/], [turn(cells('')), /still empty/], [turn(cells('7')), /Only your card/], [turn(cells('1')), /Only my card/],
    [turn(cells('7, 1, 0')), /other cards, too/], [turn(cells('0')), /other cards, too/], [turn(more(4, '3')), /still don’t see/], [turn(more(11, '-1')), /still don’t see/], [turn(moves(7)), /after the Pause/],
  ]) assert.match(said, words);
  // A click with a player's colour on a cell for all players takes that player out (board-page.component.ts, show): Sam says so at once
  const before = wayOf(ready(7), 'three-cards'), one = (cell, who) => {
    const draft = structuredClone(before), now = {...state(before, {variant: 'three-cards'}), draft, edited: true};
    sees(cell, 4, ...who)(draft);
    return walk(step('down'), now, now, () => ({pressed: false, disabled: false})).say;
  };
  assert.match(one(7, [-2]), /^Oh! Now only I see cell 7\. .*takes you OUT\. .*orange \(Player 1\)\.$/);
  assert.match(one(1, [-1]), /^Oh! Now only you see cell 1\. .*takes me OUT\. .*blue \(Player 2\)\.$/);
  assert.match(one(7, [-2, -1]), /^Two colours! .* cell 7 once more with blue/);
  // Sam's brag is true: he has a card that is just enough for every card of the player's
  const {steps} = LESSONS.find(it => it.key === 'twice'), [round] = deckAt(LESSONS.find(it => it.key === 'twice'), steps.findIndex(it => it.id === 'his-turn'));
  const names = {1: 'Ace', 11: 'Jack', 12: 'Queen', 13: 'King'};
  for (const {value} of round.slice(0, 3)) {
    const now = state(ready(8), {variant: 'three-cards', table: table({cards: cell => +(cell === 7) + 3 * (cell === 2), top: cell => cell === 7 ? {name: `${names[value] ?? value} of Hearts`, faceUp: true} : null})});
    const {card} = step('his-turn').samMoves(now), rank = {J: 11, Q: 12, K: 13}[card.slice(0, -1)] ?? +card.slice(0, -1);
    assert.equal(rank, value + 1);
    assert.ok(round.slice(3).some(it => it.value === rank));
  }
});

test('a step is pulled over the whole rule in one go: the page scrolls with it', () => {
  const html = file => readFileSync(join(app, file), 'utf8');
  assert.match(html('create-game/create-game.component.html'), /<main [^>]*\bcdkScrollable\b/, 'it is the part that scrolls');
  for (const file of ['create-game/create-game.component.html', '_reusable-components/rule/rule-items.component.html']) assert.match(html(file), /\[cdkDropListAutoScrollStep\]="10"/, file);
});

test('the table has the game of the builder, also when another way to play is looked at there', () => {
  const boom = {...inWay('boom'), variants: seven.variants}, base = inWay(''), changed = {...boom, name: 'Other'};
  const sent = sentNow(boom, 'boom');
  assert.ok(isOldGame(undefined, boom));
  assert.ok(!isOldGame(sent, boom));
  assert.ok(isOldGame(lookedAt(sent, changed, 'boom'), changed));
  assert.ok(!isOldGame(lookedAt(lookedAt(sent, changed, 'boom'), boom, 'boom'), boom), 'changed back');
  const there = lookedAt(sent, base, '');
  assert.ok(!isOldGame(there, base), 'only looked at');
  assert.ok(!isOldGame(lookedAt(there, boom, 'boom'), boom), 'and back');
  assert.ok(isOldGame(lookedAt(lookedAt(sent, changed, 'boom'), base, ''), base), 'one was changed and left');
  const more = {...base, variants: [...base.variants, {id: 'x', name: 'X'}]};
  assert.ok(isOldGame(lookedAt(sent, more, ''), more), 'one more way to play');
});

const MINE = {playerIds: [-1], cells: [8, 7], when: 'cards(7) = 0'}, HIS = {playerIds: [-2], cells: [2, 1], when: 'cards(1) = 0 and cards(7) = 1'};
const three = () => wayOf(ready(8), 'three-cards');
const linesAs = (...entries) => ({...three(), permissions: {denyByDefault: true, entries: entries.map((it, i) => ({id: i + 1, effect: 0, playerIds: [], cells: [], direction: 2, when: '', ...it}))}});
const PARTS = {effect: 0, players: 1, moving: 2, cells: 3, when: 4};
const keyOf = (game, player) => checkLine(state(game), player, PARTS)[0]?.key.replace(/^-\d:/, '');

test('Sam finds every likely mistake in the lines of Move permissions', () => {
  const mine = more => keyOf(linesAs({...MINE, ...more}), -1), his = more => keyOf(linesAs(MINE, {...HIS, ...more}), -2);
  assert.deepEqual([mine({}), mine({when: 'cards(7) < 1'}), mine({when: '0 = cards(7)'}), mine({cells: [7, 8]}), his({}), his({when: 'cards(7) = 1 and cards(1) = 0'})], Array(6).fill(undefined));
  assert.deepEqual([{effect: 1}, {playerIds: []}, {playerIds: [-1, -2]}, {playerIds: [-2]}, {direction: 0}, {direction: 1}, {cells: []}, {cells: [8]}, {cells: [7]}, {cells: [7, 8, 0]}, {when: ''}, {when: 'cards(7) = 1'}, {when: 'cards(1) = 0'}, {when: 'cards(7 = 0'}, {when: 'card(7) = 0'}, {when: 'cards(7) ='}].map(mine),
    ['deny', 'everyone', 'both', 'other', 'half0', 'half1', 'cells-every8,7', 'cells-place7', 'cells-hand8', 'cells-extra0', 'when-empty', 'when-backwards', 'when-other', 'when-bracket', 'when-word', 'when-unfinished']);
  assert.deepEqual([MINE, {cells: [8, 7]}, {playerIds: [-1, -2]}, {when: ''}, {when: MINE.when}, {when: 'cards(1) = 0'}, {when: 'cards(7) = 1'}, {when: 'cards(1) = 0 or cards(7) = 1'}, {when: 'cards(1) = 0 and cards(7 = 1'}].map(his),
    ['other', 'cells-copied8,7', 'both', 'when-empty', 'when-copied', 'when-early', 'when-often', 'when-or', 'when-bracket']);
  assert.deepEqual([keyOf(linesAs(), -1), keyOf(linesAs(MINE), -2), keyOf(linesAs(MINE, {}), -1), keyOf(linesAs(MINE, MINE), -1), keyOf(linesAs(MINE, HIS, MINE), -2), keyOf({...linesAs(MINE), permissions: {denyByDefault: false, entries: []}}, -1)], ['none', 'none', 'many', 'many', 'many', 'open']);
});

test('whatever he applies while he makes Sam\u2019s line, his own is not called gone', () => {
  for (const more of [{}, MINE, {cells: MINE.cells}, {...MINE, playerIds: [-2]}, {...MINE, playerIds: [-1, -2]}, {when: ''}, {when: 'cards(1) = 0'}, {direction: 0}, {cells: []}]) {
    assert.ok(keepsMine(linesAs(MINE, {...HIS, ...more})), JSON.stringify(more));
    assert.ok(keepsMine(linesAs({...HIS, ...more}, MINE)), JSON.stringify(more));
  }
  for (const game of [linesAs(HIS), linesAs({...MINE, when: ''}, HIS), linesAs({...MINE, playerIds: []}, HIS), linesAs()]) assert.ok(!keepsMine(game));
});

test('who may move what in the ready game: only from his hand to his place, and Sam only after the player', () => {
  const game = three(), may = (player, from, to, on) => mayMove(game, player, from, to, cell => on[cell] ?? 0);
  assert.deepEqual([may(-1, 8, 7, {}), may(-1, 8, 7, {7: 1}), may(-1, 2, 7, {}), may(-1, 0, 8, {}), may(-1, 7, 8, {7: 1})], [true, false, false, false, false]);
  assert.deepEqual([may(-2, 2, 1, {}), may(-2, 2, 1, {7: 1}), may(-2, 2, 1, {7: 1, 1: 1}), may(-2, 8, 1, {7: 1})], [false, true, false, false]);
});

test('what Sam breaks is one thing, and of his own button he says nothing more', () => {
  const broken = trick => { const game = three(); trick(game); return game; };
  const [far, bracket, rule] = [TRICKS.far, TRICKS.bracket, TRICKS.rule].map(broken), whole = three();
  assert.equal(far.rules[ruleOf(far, -1)].actions[0].parameters.find(p => p.id === 2).value, '88');
  assert.equal(bracket.permissions.entries[0].when, 'cards(7 = 0');
  assert.deepEqual([rule.rules.length, ruleOf(rule, -2)], [whole.rules.length - 1, -1]);
  for (const [game, part] of [[far, 'rules'], [bracket, 'permissions'], [rule, 'rules']]) for (const key of Object.keys(whole)) if (key !== part) assert.deepEqual(game[key], whole[key], key);

  const {task} = LESSONS.find(it => it.key === 'break').steps.find(it => it.id === 'alone');
  const his = whole.rules[ruleOf(whole, -2)], mine = whole.rules[ruleOf(whole, -1)], check = (rules, page = 'rules') => task.check(state({...rule, rules}, {page})).map(it => it.key), left = rule.rules;
  assert.deepEqual([check(left), check([...left, his]), check([his, ...left])], [['gone0', 'gone1'], [], []]);
  // (a new rule is looked at as always, also a copy of his own that isn't Sam's yet)
  assert.deepEqual(check([...left, {id: 99, description: '', triggers: [], actions: []}]), ['no-when', 'no-do']);
  assert.deepEqual(check([mine, {...mine, id: 99}, ...left.slice(1)]), ['when-wrong', 'to-wrong']);
  assert.deepEqual(check([mine, {...mine, id: 99}, his, ...left.slice(1)]), ['second:1']);
});

test('the last mistake is a good rule, only not the one the player wants: he sees it at the table, and finds it himself', () => {
  const game = three(), whole = three();
  TRICKS.place(game);
  const at = ruleOf(game, -1), change = value => { const made = structuredClone(game); made.rules[at].actions[0].parameters.find(p => p.id === 2).value = value; return made; };
  assert.deepEqual(change('8'), whole, 'one number, and nothing else');
  assert.equal(game.rules[at].actions[0].parameters.find(p => p.id === 2).value, '7');
  const {steps} = LESSONS.find(it => it.key === 'break'), step = id => steps.find(it => it.id === id), found = (draft, page = 'rules') => step('fix-four').task.check(state(draft, {page, variant: 'three-cards'}));
  assert.deepEqual([found(game).map(it => it.key), found(whole), found(change('2')).map(it => it.key)], [['place0', 'place1'], [], ['place0', 'place1']]);
  // (what he breaks himself on the way has the words that he knows)
  assert.deepEqual([found(change('')).map(it => it.key), found({...game, rules: game.rules.filter((_, i) => i !== at)})[0].key], [['to-empty'], 'none']);
  // The open rule has its box lit, a closed one the rule itself
  const [first] = found(game), now = state(game, {page: 'rules', variant: 'three-cards'}), lit = there => walk(step('fix-four'), now, now, ref => there.includes(ref) ? {pressed: false, disabled: false} : null, {asked: {how: 'hint', key: first.key}}).lit;
  const box = `rules.value:/${at}/actions/0|2`;
  assert.deepEqual([lit(['rules.closed:/' + at]), lit([box])], [['rules.closed:/' + at], [box]]);
  // Checks is never said to find it
  const order = ['hide-four', 'green', 'start-four', 'press-four', 'why', 'mind', 'fix-four', 'start-end'], from = steps.findIndex(it => it.id === 'hide-four');
  assert.deepEqual(steps.slice(from, from + order.length).map(it => it.id), order);
  assert.ok(step('press-four').done(state(game, {table: table({cards: cell => +(cell === 7)})})) && !step('press-four').done(state(game, {table: table({cards: cell => +(cell === 8)})})), 'the card has to lie in the wrong place');
});

// ---- Chapter 10: the clock and its three rules

const clocked = () => wayOf(ready(10), 'three-cards');
const ruleAs = (wish, change) => { const game = clocked(); change(game.rules[clockRuleAt(game, wish)], game); return game; };
const wrongs = (wish, change) => checkRule(state(ruleAs(wish, change)), wish, WHOLE);
const askedBy = (wish, value) => wrongs(wish, rule => { rule.triggers[0].parameters[0].value = value; })[0];

test('Sam finds what is wrong with the clock itself, and how it looks is as the player likes it', () => {
  const clock = more => checkClock(state({...clocked(), timers: [{id: 1, name: 'Sam_Thinks', time: '5', place: 'middle', ...more}]})).map(it => it.key);
  assert.deepEqual([clock({}), clock({look: 'candle', time: ' 5 '}), clock({name: 'Tick'}), clock({time: '5.0'})], [[], [], [], []]);
  assert.deepEqual([{time: ''}, {time: 'five'}, {time: '2'}, {time: '30'}, {place: undefined}, {place: undefined, each: true}, {place: 'hidden'}, {place: 'cell'}].map(more => clock(more)[0]),
    ['time:', 'time:five', 'time:2', 'time:30', 'where:turn bar', 'where:player', 'where:hidden', 'where:cell']);
  assert.deepEqual(checkClock(state({...clocked(), timers: []})).map(it => it.line), [0, 1, 2]);
  const two = checkClock(state({...clocked(), timers: [{id: 2, name: '', time: '30'}, ...clocked().timers]}));
  assert.deepEqual([two.map(it => it.key), two[0].light], [['many'], [{at: 'timers.remove:0'}]]);
  for (const time of ['', 'five', '2', '30']) assert.match(checkClock(state({...clocked(), timers: [{id: 1, name: 'Sam_Thinks', time, place: 'middle'}]}))[0].hint, /write 5\.$/);
});

test('the three rules of the clock: every right way to ask is right, in any order, and Sam says what the wrong ones do', () => {
  for (const wish of [START_RULE, END_RULE, STOP_RULE]) assert.deepEqual(wrongs(wish, () => {}), []);
  for (const value of ['cards(7) = 1', 'cards(7) > 0', '1 = cards(7)', 'cards(7) = 1 and cards(1) = 0']) assert.equal(askedBy(START_RULE, value), undefined, value);
  for (const value of ['cards(1) = 1', 'cards(1) > 0', 'cards(1) = 1 and cards(7) = 1']) assert.equal(askedBy(STOP_RULE, value), undefined, value);
  const starts = {'': /still empty/, 'cards(7)': /missing/, 'cards(1) = 1': /MY place/, 'cards(7) = 0': /empty/, 'cards(7) = 1 and cards(1) = 1': /played already/, 'cards(7) = 5': /tried it/, 'cads(7) = 1': /know .cads/};
  for (const [value, says] of Object.entries(starts)) assert.match(askedBy(START_RULE, value).say, says, value);
  const stops = {'': /still empty/, 'cards(7) = 1': /YOUR place/, 'cards(1) = 0': /empty/, 'cards(1) = 3': /tried it/};
  for (const [value, says] of Object.entries(stops)) assert.match(askedBy(STOP_RULE, value).say, says, value);

  // (Sam's card goes back first in his rule of the points: then the player's lies there alone for a moment)
  const back = cell => step => step.id === 2 && step.parameters.some(p => [1, 7].includes(p.id) && p.value === String(cell));
  const first = (value, cells) => {
    const game = ruleAs(START_RULE, rule => { rule.triggers[0].parameters[0].value = value; }), {actions} = game.rules.find(it => it.actions.some(step => step.rule));
    const steps = cells.map(cell => actions.find(back(cell))), at = steps.map(step => actions.indexOf(step)).sort((a, b) => a - b);
    at.forEach((where, i) => { actions[where] = steps[i]; });
    return checkRule(state(game), START_RULE, WHOLE)[0]?.say;
  };
  for (const cells of [[1, 7], [7, 1]]) assert.equal(first('cards(7) = 1', cells), undefined);
  assert.equal(first('cards(7) = 1 and cards(1) = 0', [7, 1]), undefined);
  assert.match(first('cards(7) = 1 and cards(1) = 0', [1, 7]), /goes back first/);

  const option = (id, value) => rule => { rule.actions[0].parameters.find(it => it.id === id).value = value; };
  assert.deepEqual([[1, '0'], [1, '8'], [1, '5'], [1, ''], [2, '7'], [2, '5'], [2, '']].map(([id, value]) => wrongs(END_RULE, option(id, value))[0].say.split(/[?!.]/)[0]),
    ['From the deck', 'That is YOUR hand', 'My cards are not there', 'From Position is empty', 'That is YOUR place', 'My place is not there', 'To Position is empty']);
  assert.deepEqual(['pause', 'continue', 'add', ''].map(value => wrongs(STOP_RULE, option(71, value))[0].say.split(/[?!.]/)[0]), ['Pause', 'It goes on all by itself', 'More time for me', 'The box beside What is still empty']);
  assert.match(wrongs(STOP_RULE, rule => { rule.actions[0].id = 30; })[0].say, /^Start Timer\?/);
  assert.match(wrongs(END_RULE, rule => { rule.triggers[0] = {id: 8, parameters: [{id: 13, value: 'cards(7) = 1'}]}; })[0].say, /another moment/);

  // A half made one is in nobody's way, whichever comes first
  const game = clocked(), [start, end, stop] = [START_RULE, END_RULE, STOP_RULE].map(wish => game.rules[clockRuleAt(game, wish)]), old = game.rules.filter(it => ![start, end, stop].includes(it));
  const half = {...stop, id: 99, actions: []};
  assert.deepEqual([START_RULE, END_RULE].map(wish => clockRuleAt({...game, rules: [half, end, ...old, start]}, wish)), [old.length + 2, 1]);
  assert.deepEqual(checkRule(state({...game, rules: [half, end, ...old, start]}), STOP_RULE, WHOLE).map(it => it.key), ['no-does']);
});

// ---- Chapter 11: the ace is a number

const aceStep = id => LESSONS.find(it => it.key === 'beats').steps.find(it => it.id === id);
const aceAs = number => ({...ready(10), cardColumns: {rank: {options: [{id: 1, name: 'Ace', number}, {id: 13, name: 'King', number: 13}]}}});

test('the ace is the best card with every number above the king, and Sam says why a smaller one is not enough', () => {
  const step = aceStep('number'), is = number => { const now = state(aceAs(number), {page: 'deck'}); return step.done(now, now) ? 'done' : step.asides.find(it => it.when(now, now))?.say.split(/[.?]/)[0] ?? 'as before'; };
  assert.deepEqual([14, 15, 100].map(is), ['done', 'done', 'done']);
  assert.deepEqual([null, 1, 0, 2, 12, 13].map(is), ['as before', 'as before', 'as before', 'That is better than 1', 'That is better than 1', 'As much as the king']);
  assert.ok(!step.done(state(ready(10)), state(ready(10))));
  for (const id of ['', 'boom', 'three-cards']) assert.equal(wayOf(ready(11), id).cardColumns.rank.options[0].number, 14, id);
});

test('Sam writes only his line new: the rest of the words stays as the player has it', () => {
  const [step, three] = [aceStep('words'), aceStep('words-three')], mine = 'My own words. The ace is the lowest card, the king is the highest. Have fun!';
  const now = text => state({...ready(10), howToPlay: text}), writes = (it, text) => it.fill.fields(now(text))[0].text;
  assert.equal(writes(step, mine), 'My own words. The ace is the highest card, then comes the king. Have fun!');
  assert.ok(!step.done(now(mine), now(mine)) && step.done(now(writes(step, mine)), now(mine)));
  // (what he wrote himself, with nothing of it left, is his)
  for (const it of [step, three]) for (const text of ['Just play!', '', undefined]) assert.ok(it.done(now(text), now(text)));
  const before = wayOf(ready(10), 'three-cards').howToPlay, after = writes(three, before);
  assert.equal(after, wayOf(ready(11), 'three-cards').howToPlay);
  assert.ok(/5 seconds/.test(after) && !/lowest/.test(after));
});

test('Boom!: what Sam says of the twins is true in every game he plays there', () => {
  const step = LESSONS.find(it => it.key === 'luck').steps.find(it => it.id === 'bang'), at = (now, before) => step.asides.find(it => it.when(now, before))?.say ?? step.say;
  const game = (number, won) => state(wayOf(ready(7), 'boom'), {page: 'table', variant: 'boom', table: table({variant: 'boom', game: number, ended: !!won, won: won ? [won] : []})});
  const says = {boom: step.say, over: step.asides[0].say, won: step.asides[1].say, lost: step.asides[2].say, again: step.asides[3].say};
  assert.match(says.boom, /BOOM/);
  assert.match(says.over, /no twins came/);
  // (he comes with the twins on the table, or with a game that was over before they came)
  assert.deepEqual([at(game(1), game(1)), at(game(1, -1), game(1)), at(game(1, -2), game(1)), at(game(2), game(1)), at(game(2, -2), game(1))], [says.boom, says.won, says.lost, says.again, says.lost]);
  assert.deepEqual([at(game(1, -2), game(1, -2)), at(game(2), game(1, -2)), at(game(2, -1), game(1, -2))], [says.over, says.again, says.won]);
});

test('one point is one point', () => {
  const says = score => inWords('{score} points for you.', state({}, {table: table({value: () => score})}), {mine: 7, his: 1});
  assert.deepEqual([1, 2, 11].map(says), ['1 point for you.', '2 points for you.', '11 points for you.']);
});

// ---- Chapter 12: three players, one button

const trio = change => { const game = wayOf(ready(12), 'three-players'); change?.(game); return game; };
const sister = id => LESSONS.find(it => it.key === 'sister').steps.find(it => it.id === id);
/** What Sam says first, its first sentence; "right" when he finds nothing. */
const sisterSays = (id, change) => sister(id).task.check(state(trio(change)))[0]?.say.split(/[.!?:]/)[0] ?? 'right';
const option = (step, id) => step.parameters.find(it => it.id === id);

test('in a formula max is the biggest of them, and me.Place is the place of who presses', () => {
  const at = wordsIn({ranks: {7: 9, 1: 4, 3: 12}, cards: {1: 1}, place: 1});
  const value = text => valueOf(text, at);
  assert.deepEqual(['max(3, 8)', 'max(3, 8, 5) + 1', 'min(3, 8)', 'max(max(1, 2), (4))', 'max(cell(1).top.rank, cell(3).top.rank)', 'cards(me.Place)', 'me.Place'].map(value), [8, 9, 3, 4, 12, 1, 1]);
  assert.equal(value('cell(7).top.rank > max(cell(1).top.rank, cell(3).top.rank)'), value('9 > 12'));
  for (const text of ['max', 'max 3, 8', 'max(3, 8', 'max()', 'max(3 8)', '3, 8']) assert.throws(() => value(text), undefined, text);
  assert.throws(() => valueOf('cards(me.Place)', wordsIn({cards: {1: 1}})), undefined, 'not before there is a Place');
});

test('Place: one for each player, and nobody sees it', () => {
  const place = change => game => change(game.variables.find(it => it.name === 'Place'));
  assert.deepEqual([undefined, game => { game.variables.length = 2; }, place(it => { it.scope = 0; }), place(it => { it.initialValue = '7'; }), place(it => { it.visibility.audiences = [0]; }), place(it => { it.visibility.audiences = [1]; }), place(it => { delete it.visibility; })].map(it => sisterSays('where', it)),
    ['right', 'I see Score and Round', 'Now there is only one place for all of us', 'Let it start with 0', 'Everybody sees it at the table', 'Somebody can still see it', 'Everybody sees it at the table']);
  assert.equal(sister('where').task.check(state(trio(game => { game.variables.length = 2; }))).length, 4, 'every line of the task is open');
});

test('everybody gets a place, in any order', () => {
  const rule = change => game => change(game.rules.at(-1).actions, game.rules.at(-1));
  assert.deepEqual([
    rule(steps => steps.reverse()), game => { game.rules.pop(); }, rule((_, it) => { it.triggers = [{id: 8, parameters: []}]; }), rule(steps => { steps.length = 1; }), rule(steps => { steps.length = 2; }),
    rule(steps => { option(steps[1], 9).value = '7'; }), rule(steps => { option(steps[2], 9).value = '1'; }), rule(steps => { steps[0].id = 7; }), rule(steps => { steps.length = 1; option(steps[0], 10).value = '-1,-2,-3'; }), rule(steps => { option(steps[0], 12).value = '1'; }),
  ].map(it => sisterSays('places', it)),
    ['right', 'There is no rule yet', 'This one waits for something else', 'And me', 'Mia asks', 'That is not MY place', 'That is not the place of Mia', 'That adds something', 'One number for more than one of us', 'That is not Place']);
});

test('one rule and one button for all, and the old ones of Sam can go', () => {
  const to = value => game => { option(game.rules[0].actions[0], 2).value = value; };
  assert.deepEqual(['me.Place', 'ME . place', '7', '', '1'].map(value => sisterSays('shared', to(value))), ['right', 'right', 'Your rule still puts the card on cell 7', 'To Position is empty', 'I tried it with you, with me and with Mia']);
  const his = game => {
    game.rules.splice(1, 0, {id: 2, description: 'Sam plays', triggers: [{id: -2, parameters: []}], actions: [{id: 2, parameters: [{id: 1, value: '0'}, {id: 2, value: '1'}]}]});
    game.manualTriggers.push({id: -2, name: 'Sam plays', visibleTo: [-2], availableWhen: 'cards(1) = 0'});
  };
  assert.deepEqual(['shared', 'button'].map(id => sisterSays(id, his)), ['My old rule is still there', 'My old button is still there']);

  const button = (availableWhen, visibleTo = [-1, -2, -3]) => sisterSays('button', game => { Object.assign(game.manualTriggers[0], {availableWhen, visibleTo}); });
  for (const text of ['cards(me.Place) = 0', 'cell(me.place).count = 0', 'cards(me.Place) < 1', 'not (cards(me.Place) > 0)']) assert.equal(button(text), 'right', text);
  assert.deepEqual(['cards(7) = 0', 'cards(1) = 0', '', 'cards(me.Place)', 'cards(me.Place) = 1', 'cards(me) = 0', 'me.Place = 0'].map(text => button(text)),
    ['That looks only at cell 7', 'That looks only at cell 1', 'Usable is empty', 'That is not a whole question yet', 'That is backwards', 'I don’t know “cards(me)”', 'I tried it with you, with me and with Mia']);
  // (nobody picked: it is everybody's)
  assert.deepEqual([[], [-1], [-1, -2], [-3]].map(who => button('cards(me.Place) = 0', who)), ['right', 'I can’t see your button yet', 'Mia can’t see the button yet', 'Now YOU can’t see the button any more']);
});

test('the point for three: every right way to ask is right, and every mistake has its own answer', () => {
  const rule = game => game.rules.find(it => it.triggers[0].id === 8), [mine, his, hers] = [7, 1, 3].map(cell => `cell(${cell}).top.rank`);
  const when = text => sisterSays('points', game => { option(rule(game).triggers[0], 13).value = text; }), higher = text => sisterSays('points', game => { option(rule(game).actions[0].rule.triggers[0], 13).value = text; });
  for (const text of ['cards(3) = 1 and cards(1) = 1 and cards(7) = 1', 'cards(7) + cards(1) + cards(3) = 3', 'cards(7) > 0 and cards(1) > 0 and cards(3) > 0']) assert.equal(when(text), 'right', text);
  assert.deepEqual(['cards(7) = 1 and cards(1) = 1', 'cards(7) = 1 and cards(3) = 1', 'cards(3) = 1', 'cards(7) = 1 or cards(1) = 1 or cards(3) = 1', '', 'cards(7) = 1 and cards(1) = 1 and', 'card(3) = 1', 'cards(7) = 1 and cards(1) = 1 or cards(3) = 1'].map(when),
    ['That waits only for your card and mine', 'Somebody is missing there', 'Somebody is missing there', 'With “or”, one card is enough', 'The Condition is empty', 'Something is missing there', 'I don’t know “card(3)”', 'I tried it with cards and without']);
  for (const text of [`${mine}>max(${hers},${his})`, `max(${his}, ${hers}) < ${mine}`, `${mine} > ${his} and ${mine} > ${hers}`]) assert.equal(higher(text), 'right', text);
  assert.deepEqual([`${mine} > ${his}`, `${mine} > ${hers}`, `${mine} > ${his} or ${mine} > ${hers}`, `${mine} > min(${his}, ${hers})`, `${mine} >= max(${his}, ${hers})`, `${mine} < max(${his}, ${hers})`, `${mine} > max ${his}, ${hers}`, `${mine} > ${his}, ${hers}`, `${mine} > max(${his}, ${hers}`, `${mine} > maximum(${his}, ${hers})`, '', `${mine} > max(1, 3)`].map(higher),
    ['That looks only at my card', 'That looks only at the card of Mia', 'Now you get a point when you beat only ONE of us', 'Now you get a point when you beat only ONE of us', 'Almost', 'The other way round', 'After max come brackets, with our two cards in them', 'After max come brackets, with our two cards in them',
      'Something is missing there', 'I don’t know “maximum”', 'The Condition of your If is empty', 'I tried it with a few cards']);
});

test('the rest is Sam\u2019s to do: the same rule comes out, whatever the player tried on his own', () => {
  const whole = trio(), at = whole.rules.findIndex(it => it.triggers[0].id === 8), plain = rule => JSON.stringify(rule, (key, value) => key === 'id' && value > 4 && value !== 11 && value !== 13 ? undefined : value);
  const tries = {
    'nothing': steps => steps.splice(2, 1), 'his card back, in front of all': steps => steps.unshift({id: 2, parameters: [{id: 1, value: '3'}, {id: 2, value: '0'}]}),
    'an If that gives her a point for nothing': steps => { steps[2].rule.triggers = []; }, 'all of it gone but his own If': steps => { steps.length = 1; },
  };
  for (const [what, change] of Object.entries(tries)) {
    const game = trio(it => change(it.rules[at].actions));
    assert.ok(!isForThree(game), what);
    doTheRest(game);
    assert.ok(isForThree(game), what);
    assert.equal(plain(game.rules[at].actions), plain(whole.rules[at].actions), what);
  }
});

test('Mia comes after Sam, and plays after him, with the same button', () => {
  const chapter = LESSONS.find(it => it.key === 'sister'), course = new Course(chapter), game = trio(), on = (id, more) => {
    course.goTo(chapter.steps.findIndex(it => it.id === id));
    return state(game, {page: 'table', variant: 'three-players', table: table({variant: 'three-players', ...more})});
  };
  const sits = {seat: -2}, stands = {seat: null};
  assert.deepEqual([{}, {sam: stands}, {sam: sits}, {sam: sits, mia: stands}, {sam: sits, mia: {seat: -3}}].map(more => course.comes(on('start', {started: false, ...more}))), [-2, -2, -3, -3, null]);
  // (in the chapters before there is no Mia)
  const before = new Course(LESSONS[2]);
  before.goTo(LESSONS[2].steps.findIndex(it => it.samComes));
  assert.equal(before.comes(state(ready(3), {page: 'table', table: table({started: false, sam: sits})})), null);

  const plays = (player, lies) => {
    const turn = new SamsTurn(course, player), now = on('real', {sam: sits, mia: {seat: -3}, cards: cell => lies.includes(cell) ? 1 : 0});
    return turn.takes(now, 1000) ?? turn.takes(now, 9000);
  };
  const button = {button: -1};
  assert.deepEqual([[], [7], [7, 1], [7, 1, 3]].map(lies => [-2, -3].map(player => plays(player, lies))), [[null, null], [button, null], [null, button], [null, null]]);
  const now = on('real', {cards: cell => cell === 1 ? 1 : 0});
  assert.deepEqual([-1, -2, -3].map(player => isAwake(now, -1, player)), [true, false, true], 'it sleeps only for who has a card');
});

// ---- Chapter 13: the game gives out the cards

const dealing = change => { const game = wayOf(ready(13), 'three-cards'); change?.(game); return game; };
const fingerSays = (id, change) => LESSONS.find(it => it.key === 'deals').steps.find(it => it.id === id).task.check(state(dealing(change)))[0]?.say.split(/[.!?:]/)[0] ?? 'right';
const CARD_COUNT = 0;

test('the deal: three cards for each after the shuffle, and Sam knows every likely mistake', () => {
  const steps = game => game.rules.find(it => it.triggers[0].id === 0).actions, first = change => game => change(steps(game));
  const moves = game => steps(game).filter(it => it.id === 2), count = value => game => { option(moves(game)[0], CARD_COUNT).value = value; };
  assert.deepEqual([
    undefined, first(all => all.push(all.splice(1, 1)[0])), count('1 + 2'), count('3 - cards(8)'), count('1'), count(''), count('cards(8)'),
    game => { const move = moves(game)[0]; move.parameters = move.parameters.filter(it => it.id !== CARD_COUNT); }, first(all => { all.splice(1, 1); }), first(all => { all.length = 2; }),
    game => { option(moves(game)[0], 2).value = '1'; }, first(all => all.push(all.shift())),
  ].map(it => fingerSays('deal', it)), [
    'right', 'right', 'right', 'right', 'That is not a full hand', 'Card Count is still empty', 'That is not a full hand',
    'That brings one card', 'The deck is mixed', 'And me', 'One Do has to bring cards to YOU', 'First the cards, and then the shuffle',
  ]);
});

test('what is missing: every right formula is right, and one card, three cards, the other hand and the wrong way round have their own answers', () => {
  const moves = game => game.rules.find(it => it.triggers[0].id === 8).actions.filter(it => it.id === 2 && option(it, CARD_COUNT)), count = value => fingerSays('refill', game => { option(moves(game)[0], CARD_COUNT).value = value; });
  for (const text of ['3 - cards(8)', '3-cards(8)', '3 - cell(8).count', '-cards(8) + 3', 'max(0, 3 - cards(8))']) assert.equal(count(text), 'right', text);
  const wrong = ['1', '3', '', 'cards(8)', 'cards(8) - 3', '3 - cards(2)', '3 - cards', '3 - card(8)', '3 -', '2 - cards(8)'].map(count);
  assert.ok(!wrong.includes('right'), JSON.stringify(wrong));
  assert.equal(new Set(wrong).size, wrong.length, 'one answer for each: ' + JSON.stringify(wrong));
});

test('the draw rules go and nothing else does: the game still deals, turns the cards over, and has a winner', () => {
  const game = dealing(), before = wayOf(ready(12), 'three-cards');
  assert.ok(dealt(game) && refilled(game));
  assert.equal(drawRules(before).length, 2);
  assert.deepEqual([drawRules(game).length, game.manualTriggers.length], [0, 0]);
  assert.deepEqual(before.rules.filter(it => !drawRules(before).includes(it)).map(it => it.id), game.rules.map(it => it.id), 'every other rule is the one he made');
});

test('a file that does not come is asked for again, and a try that failed is not kept', async () => {
  let asked = 0;
  assert.equal(await keepsTrying(async () => { if (++asked < 3) throw new Error('offline'); return 'here'; }, [1, 1, 1]), 'here');
  assert.equal(asked, 3);
  await assert.rejects(keepsTrying(async () => { asked++; throw new Error('offline'); }, [1, 1, 1]), /offline/);
  assert.equal(asked, 7, 'one try, and three more');
});

// ---- Chapter 14: a 7 gives two points

const lucky = change => { const game = wayOf(ready(14), 'power-cards'); change?.(game); return game; };
const powerSays = (id, change) => LESSONS.find(it => it.key === 'power').steps.find(it => it.id === id).task.check(state(lucky(change)))[0]?.say.split(/[.!?:]/)[0] ?? 'right';
const pointsOf = game => game.variables.find(it => it.scope === 3);

test('the points of the cards: every question that only a 7 says yes to is right, and Sam knows every likely mistake', () => {
  const when = text => powerSays('value', game => { pointsOf(game).exceptions[0].when = text; }), change = run => powerSays('value', game => run(pointsOf(game), game));
  for (const text of ['this.Rank = 7', 'this.rank=7', '7 = this.Rank', 'this.Rank > 6 and this.Rank < 8', 'not (this.Rank != 7)']) assert.equal(when(text), 'right', text);
  const wrong = ['', 'this.Rank', 'this.Rank =', 'this.Rank = 8', 'this.Rank != 7', 'this.Rank > 6', 'Rank = 7', 'card.Rank = 7'].map(when);
  assert.ok(!wrong.includes('right'), JSON.stringify(wrong));
  assert.deepEqual([
    change((it, game) => { game.variables = game.variables.filter(other => other !== it); }), change((it, game) => { game.variables.push({...it, id: 9, name: 'Points_2', exceptions: []}); }),
    change(it => { it.initialValue = '0'; }), change(it => { it.initialValue = ''; }), change(it => { it.exceptions = []; }), change(it => { it.exceptions[0].value = ''; }), change(it => { it.exceptions[0].value = '7'; }),
    change(it => { it.exceptions.push({when: 'this.Rank = 9', value: '3'}); }), change(it => { it.name = 'Points_2'; }),
  ], [
    'The cards have no new value yet', 'Now every card has two new numbers', 'It says 0 for every card', 'How many points has a card', 'And the 7', 'And what does a 7 get', 'A 7 should get two points, not 7',
    'There is one exception too many', 'This one is called Points_2',
  ]);
});

test('the Amount is asked of the card that won, and the other card, its height and a number have their own answers', () => {
  const amounts = (...texts) => game => pointsAt(game).forEach(({place}, i) => { const [, rule, , action, , , step] = place.split('/'); option(game.rules[rule].actions[action].rule.actions[step], 9).value = texts[i]; });
  const mine = text => powerSays('points', amounts(text, 'cell(1).top.Points'));
  for (const text of ['cell(7).top.Points', 'cell(7).top.points', 'cell(7).cards.top.Points', 'max(cell(7).top.Points, 1)']) assert.equal(mine(text), 'right', text);
  const wrong = ['', '1', '2', 'cell(1).top.Points', 'cell(7).top.Rank', 'cell(7).top.', 'cell(7).top.Luck', 'cell(7).top.Points + 1'].map(mine);
  assert.ok(!wrong.includes('right'), JSON.stringify(wrong));
  assert.equal(new Set(wrong).size, wrong.length, 'one answer for each: ' + JSON.stringify(wrong));
  assert.equal(powerSays('points', amounts('cell(7).top.Points', '1')), 'That gives one point, whatever card won');
  // (what is left out is one point, as in the chapters before)
  assert.equal(powerSays('points', game => { game.rules = wayOf(ready(13), 'three-cards').rules; }) === 'right', false);
});

test('somebody wins with more than 2 points, also when he has 4', () => {
  const win = change => powerSays('more', game => change(game.rules.find(it => it.triggers[0].id === 7).triggers[0].parameters));
  const more = value => win(all => { all.find(it => it.id === 6).value = value; });
  assert.deepEqual([more('2'), more('3'), more(''), more('1'), win(all => { all.splice(all.findIndex(it => it.id === 6), 1, {id: 7, value: '3'}); }), win(all => { all.splice(all.findIndex(it => it.id === 6), 1); })],
    ['right', 'More than 3', 'Greater than what', 'We said', 'It still waits for a 3, and only for a 3', 'Now it waits for nothing']);
  const game = lucky();
  assert.ok(givesPoints(game) && winsWithMore(game) && showsPoints(game));
  assert.ok(!showsPoints({...game, cardShows: []}) && !showsPoints({...game, cardShows: [{id: 1, value: 'this.Rank'}]}));
});

test('the light leads to the exception that is still blank, before it asks for one more', () => {
  const [found] = LESSONS.find(it => it.key === 'power').steps.find(it => it.id === 'value').task.check(state(lucky(game => { pointsOf(game).exceptions = []; })));
  assert.deepEqual(found.light.slice(0, 2).map(it => [it.at, !!it.more]), [['deck.exception-when:Points|new', true], ['deck.add-exception:Points', false]]);
});

// ---- Chapter 15: a game of his own, in a real room

/** What he can begin with, by what stands on the button. */
const beginnings = Object.fromEntries(OWN_GAME.steps.find(it => it.choices).choices.map(({label, starts}) => [label, asOwn(wayOf(ready(starts.chapter), starts.variant))]));
const ownStep = id => OWN_GAME.steps.find(it => it.id === id);

test('his own game begins with one of ours, without its variants and without a name, and nothing holds him', () => {
  assert.deepEqual(Object.keys(beginnings), ['High Card', 'Power cards', 'An empty table']);
  for (const [label, game] of Object.entries(beginnings)) {
    assert.deepEqual([game.name, game.variants, game.baseName, !!game.modules?.includes('variants')], ['', undefined, undefined, false], label);
    assert.equal(game.rules.length > 0, label !== 'An empty table', label);
    assert.ok(game.variables.some(it => it.name === 'Score'), label);
  }
  assert.ok(givesPoints(beginnings['Power cards']) && !givesPoints(beginnings['High Card']));
  // (no step checks, hides, hands out or repeats anything, and each can be anywhere)
  for (const step of OWN_GAME.steps) assert.deepEqual([step.on, step.in, step.task, step.gives, step.keeps, step.redo, step.deck, step.trick, step.samComes], ['any', ...Array(8).fill(undefined)], step.id);
  assert.deepEqual(wanted(LESSONS, OWN_GAME, OWN_GAME.steps.length - 1), []);
});

test('every idea fits the game it is for, and its place is there', () => {
  const {ideas} = ownStep('build'), inNames = game => game.rules.map(rule => rule.description);
  for (const {at} of ideas) assert.ok(placeOf(at) && templates.includes(at.startsWith('menu:') ? "'menu:' + " : `"${at}"`), at);
  const ideasFor = game => {
    const course = new Course(OWN_GAME);
    course.goTo(OWN_GAME.steps.indexOf(ownStep('build')));
    const fits = ideas.filter(it => it.when?.(game) ?? true), had = fits.map(() => course.nextIdea(state(game)));
    return [new Set(had).size === fits.length, had];
  };
  const pages = {};
  for (const [label, game] of Object.entries(beginnings)) {
    const [all, had] = ideasFor(game);
    assert.ok(all, label + ': each comes once before one comes again');
    pages[label] = had.map(it => it.at);
    for (const {say} of had) for (const [, name] of say.matchAll(/“([^”]+)”/g)) assert.ok(inNames(game).includes(name), `${label}: there is no “${name}”`);
  }
  // (an empty table first needs a game)
  assert.deepEqual(pages['An empty table'].slice(0, 5), ['menu:board', 'menu:deck', 'menu:players', 'menu:buttons', 'menu:rules']);
  assert.ok(pages['Power cards'].length > 8 && !pages['Power cards'].includes('menu:board') && !pages['High Card'].includes('menu:players'));
  const course = new Course(OWN_GAME);
  course.goTo(3);
  for (let i = 0; i < 40; i++) assert.ok(course.nextIdea(state(beginnings['High Card'])), 'he never runs out of them');
});

test('from the first word to the Joker: only Sam, his questions, a name, and a game against the bots', () => {
  const course = new Course(OWN_GAME), shownAt = (id, game, more = {}, seen = () => null) => {
    course.goTo(OWN_GAME.steps.indexOf(ownStep(id)), !!more.answered);
    const now = state(game, more);
    return {...walk(ownStep(id), now, now, seen, course.along()), done: course.isDone(now, now)};
  };
  const power = beginnings['Power cards'], there = (...refs) => ref => refs.includes(ref) ? {pressed: false, disabled: false} : null;
  assert.deepEqual(shownAt('start', power).choices.length, 3);
  const unnamed = shownAt('name', power, {}, there('builder.name')), named = shownAt('name', {...power, name: 'Moon Duel'}, {}, there('builder.name'));
  assert.deepEqual([unnamed.lit, unnamed.next, named.lit, named.next, /\{game\}/.test(named.say)], [['builder.name'], 'Go on', [], 'Go on', true]);
  assert.equal(inWords(named.say, state({...power, name: 'Moon $& Duel'}), {}).includes('Moon $& Duel'), true);
  const build = shownAt('build', power);
  assert.deepEqual([build.ideas, build.lit, build.next, build.done], [true, [], 'I want to play it!', false]);
  const at = {page: 'table', table: table({started: false, old: false})};
  assert.deepEqual([shownAt('play', power, {page: 'rules'}, there('builder.save')).lit, shownAt('play', power, {page: 'rules'}).done, shownAt('play', power, at).done], [['builder.save'], false, true]);
  assert.deepEqual([shownAt('seats', power, at, there('table.bots')).lit, shownAt('seats', power, {...at, table: table({started: true})}).done], [['table.bots'], true]);
  const one = {...power, players: power.players.slice(0, 1)}, full = shownAt('seats', power, at, there('table.start')), alone = shownAt('seats', one, at, there('table.bots'));
  assert.deepEqual([full.lit, alone.lit, new Set([full.say, alone.say, shownAt('seats', power, at, there('table.bots')).say]).size], [['table.start'], ['table.bots'], 3]);
  const says = more => shownAt('match', power, {page: 'table', table: table(more)}).say, lines = [{}, {ended: true, won: [-1]}, {ended: true, won: [-2]}, {ended: true}, {started: false}].map(says);
  assert.equal(new Set(lines).size, 5);
  assert.equal(shownAt('match', power, {page: 'rules', table: table({old: true})}, there('builder.save')).lit[0], 'builder.save');
});

test('he sees what is new in the game, and says each line once', () => {
  const {remarks} = ownStep('build'), game = beginnings['High Card'], sees = change => { const it = structuredClone(game); change(it); return remarks.filter(r => r.when(state(it), state(game))).at(-1)?.say[0]; };
  const lines = [
    it => it.rules.push({}), it => it.rules.pop(), it => it.manualTriggers.push({}), it => it.players.push({id: -3}), it => { it.width++; }, it => { it.timers = [{}]; }, it => { it.permissions = {entries: [{}]}; }, it => it.variables.push({}),
    it => { it.appearance = {table: 'sea'}; }, it => it.startingDeck.push({}), it => it.modules.push('teams'),
  ].map(sees);
  assert.ok(lines.every(Boolean) && new Set(lines).size === lines.length, JSON.stringify(lines));
  assert.equal(sees(() => {}), undefined);
  assert.ok(remarks.every(it => it.once));
});

test('chapter 8: the two cards turn over for everybody, however the one box "Visible to" says it', () => {
  const step = LESSONS.find(it => it.key === 'twice').steps.find(it => it.id === 'turn'), whole = wayOf(ready(8), 'three-cards');
  const said = settings => {
    const game = structuredClone(whole), turn = game.rules.flatMap(rule => rule.actions).find(it => it.id === 14);
    turn.parameters = [turn.parameters.find(it => it.id === 5), ...settings];
    return step.task.check(state(game));
  };
  for (const fine of [[], [{id: 4, value: ''}], [{id: 4, value: '2'}], [{id: 11, value: '-1,-2'}]]) assert.deepEqual(said(fine), [], JSON.stringify(fine));
  for (const wrong of [{id: 4, value: '3'}, {id: 4, value: '1'}, {id: 4, value: '4'}, {id: 11, value: '-1'}, {id: 17, value: '1'}]) {
    const [found, ...more] = said([wrong]);
    assert.deepEqual([found.light.map(it => it.at.replace(/:\/.*(?=\|)/, '')), more.length], [['list.option:All Players', 'rules.value|2'], 0], JSON.stringify(wrong));
  }
});

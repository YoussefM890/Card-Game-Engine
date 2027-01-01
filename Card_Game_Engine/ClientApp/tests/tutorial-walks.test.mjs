// Nobody gets caught in a chapter: from every step, after some clicks here and there, a reload, or the work of a later step done
// early, a player who then only follows the light and Sam's buttons comes to the end. The app around it is played here: the pages,
// the game and the table of High Card. The runner (tutorial.component.ts) does the same with the real ones.
import {test} from 'node:test';
import assert from 'node:assert/strict';
import {dirname, join} from 'node:path';
import {fileURLToPath} from 'node:url';
import {build} from 'esbuild';
import {ready, wayOf} from './tutorial-games.mjs';

const client = join(dirname(fileURLToPath(import.meta.url)), '..');
const bundle = await build({
  stdin: {
    contents: `export {placeOf, splitPlace, ALWAYS} from './shared/places/places'; export * from './tutorial/walk'; export * from './tutorial/course'; export * from './tutorial/back'; export * from './tutorial/sams-turn'; export {LESSONS, FROM_START} from './tutorial/chapters/index';
      export {buttonFor, buttonOf, PLACE_OF} from './tutorial/chapters/high-card'; export {isForThree} from './tutorial/chapters/sister'; export {isAwake} from './tutorial/chapters/usable'; export {ruleWith} from './tutorial/chapters/wishes'; export {dealt, refilled} from './tutorial/chapters/deals'; export {givesPoints, winsWithMore} from './tutorial/chapters/power';
      export {POINTS_RULE, WIN_RULE, isSeen, variableOf} from './tutorial/chapters/points'; export {COMMON} from './tutorial/sam-says'; export * from './tutorial/do-it'; export {mend} from './tutorial/mend'; export {cardAround as opensCard} from './shared/places/places'; export {OPENS} from './tutorial/guard'; export {PLACES, placeName} from './shared/places/places'; export * from './tutorial/sent';
      export {BOOM_RULE} from './tutorial/chapters/luck'; export {HAND, HIS_HAND, ruleOf} from './tutorial/chapters/hand';
      export {mayMove, linesOf, mayBoth} from './tutorial/chapters/permissions'; export {checkMoves} from './tutorial/chapters/hand'; export {clockRuleAt, START_RULE, END_RULE, STOP_RULE} from './tutorial/chapters/clock';`,
    resolveDir: join(client, 'src/app'), loader: 'ts',
  },
  bundle: true, write: false, format: 'esm',
});
const {mend, opensCard, givesPoints, winsWithMore, dealt, refilled, ALWAYS, OPENS, PLACES, placeName, placeOf, splitPlace, Course, Trail, isSame, LESSONS, FROM_START, walk, SamsTurn, wanted, hiding, isBroken, rightsOf, isHere, showsWay, tricked, givenAt, inWords, buttonFor, buttonOf, PLACE_OF, isForThree, isAwake, ruleWith, POINTS_RULE, WIN_RULE, COMMON, isSeen, variableOf, WORK, doWork, nameIt, doIt, sentNow, lookedAt, isOldGame, BOOM_RULE, HAND, HIS_HAND, ruleOf, mayMove, linesOf, mayBoth, checkMoves, clockRuleAt, START_RULE, END_RULE, STOP_RULE} =
  await import('data:text/javascript;base64,' + Buffer.from(bundle.outputFiles[0].text).toString('base64'));
const copy = it => structuredClone(it);

const ME = -1, SAM = -2, MIA = -3, HIS = 1, MINE = 7, HERS = 3;

/** The values the cards have of their own: what is there while one is open, and what is there as soon as one is seen on the card. */
const cardValuesOf = game => (game.variables ?? []).filter(it => it.scope === 3);
const OF_VALUE = ['deck.every', 'deck.exceptions', 'deck.add-exception', 'deck.exception-when', 'deck.exception-value', 'deck.remove-exception', 'deck.show-value'], ON_CARD = ['deck.on-card', 'deck.change-look'];

/** What a closed rule still shows. */
const ON_HEAD = ['rules.name', 'rules.fold', 'rules.finish-first', 'rules.otherwise'];

const waysOf = file => Object.fromEntries((file.variants ?? []).map(({id}) => [id, wayOf(file, id)]));

/** The app: a page of the builder or the table, the game, and High Card as it is played. */
class App {
  constructor(at) {
    [this.at, this.chapter] = [at, LESSONS[at]];
    [this.game, this.draft, this.file] = [ready(at), null, ready(at + 1)];
    // (the variant that is open, and the full games of the others)
    [this.variant, this.ways, this.named] = ['', waysOf(this.game), false];
    [this.page, this.lastPage, this.theme] = ['players', 'players', 'Felt Lounge'];
    [this.sent, this.sentGames, this.good, this.pressed, this.open] = [undefined, {}, '', new Set(), new Set()];
    this.part = 'cards'; // (of the Deck page)
    this.table = {started: false, ended: false, seat: null, samIn: false, samSeat: null, miaIn: false, miaSeat: null, cards: {}, top: {}, score: {}, round: 1, won: [], shown: [], arranging: false, clock: false, variant: '', picked: null, moves: false, game: 0};
  }
  /** Our finished game, as this variant of it is played. */
  end(way = this.variant) { return wayOf(this.file, this.file.variants?.some(it => it.id === way) ? way : ''); }
  json() { return JSON.stringify({game: this.game, variant: this.variant, ways: this.ways}); }
  restore(json) { Object.assign(this, JSON.parse(json), {draft: null}); }
  /** What the builder gives of its game, and takes again (signalr.service.ts: inBuilder, putInBuilder). */
  text() {
    const {variants, variantsLabel, baseName, ...base} = this.ways[''] ?? {};
    // (the differences of the open one are old, until it is left or saved)
    const kept = this.game.variants?.map(it => ({...it, changes: {...it.changes, all: it.id === this.variant ? this.old : this.ways[it.id]}}));
    return JSON.stringify({...this.game, variants: kept, ...this.variant && {openWay: {id: this.variant, base}}});
  }
  put(text) {
    const {openWay, ...game} = JSON.parse(text), ways = {};
    for (const it of game.variants ?? []) {
      if (it.id !== openWay?.id) ways[it.id] = it.changes.all;
      delete it.changes.all;
    }
    const {variants, variantsLabel, baseName} = game;
    if (openWay) ways[''] = {...openWay.base, variants, variantsLabel, baseName};
    Object.assign(this, {game, variant: openWay?.id ?? '', ways, draft: null, old: openWay ? 'older' : undefined});
  }
  /** The builder shows another variant: the one that was open is kept. */
  openWay(id) {
    const {variants, baseName} = this.game;
    this.ways[this.variant] = this.game;
    [this.variant, this.draft, this.game] = [id, null, {...copy(this.ways[id] ?? this.ways['']), variants, baseName}];
  }
  /** The table has the game that was sent, as the variant that was picked there is played. */
  /** The room takes the game itself first, and then the variant: a guest whose chair only the variant has loses it. */
  losesChairs() { if (this.sentGames[''].players.length < 3) this.table.miaSeat = null; }
  played() { return this.sentGames[this.table.variant] ?? {}; }
  state() {
    const {table} = this, edited = !!this.draft, sent = this.played();
    this.sent &&= lookedAt(this.sent, this.game, this.variant);
    // (what nobody may see isn't sent to him)
    const score = player => isSeen(variableOf(sent, 'Score')) ? table.score[player] ?? 0 : 0;
    return {
      player: 'Nora', page: this.page, variant: this.variant, game: this.game, draft: this.draft ?? this.game, edited, theme: this.theme, dialog: this.open.has('dialog'), pressed: ref => this.pressed.has(ref),
      table: {
        old: isOldGame(this.sent, this.game), variant: table.variant, picked: cell => table.picked === cell, started: table.started, ended: table.ended && !table.moves, busy: table.moves || table.ended, game: table.game, seat: table.seat, sam: table.samIn ? {seat: table.seat === SAM ? null : table.samSeat} : null, mia: table.miaIn ? {seat: table.miaSeat} : null, won: table.won,
        lay: () => JSON.stringify([table.ended, Object.entries(table.cards).filter(([, count]) => count), table.score, table.round]),
        cards: cell => table.cards[cell] ?? 0, top: cell => table.cards[cell] ? {name: table.top[cell], faceUp: true} : null,
        value: (what, player) => what === 'Round' ? table.round : score(player), shown: title => table.shown.includes(title), arranging: table.arranging, clock: table.clock, refused: player => !!table.refused?.includes(player),
      },
    };
  }
  look(ref) {
    const {id, which} = splitPlace(ref), {page} = placeOf(ref), {started, ended} = this.table, {seat, sam, mia} = this.state().table;
    const free = {pressed: false, disabled: false};
    if (id === 'looks.all') return this.open.has('looks') ? free : null;
    if (id.startsWith('list.') || id.startsWith('seats.') || id.startsWith('decks.') || id === 'rules.board-done') return null;
    if (id === 'bar.theme' || id === 'table.show') return this.open.has(id) ? free : null;
    if (id === 'table.arrange') return this.open.has('table.show') && this.table.shown.length ? free : null;
    if (page === 'bar' || id === 'menu') return id === 'menu' && this.page === 'table' ? null : free;
    if (id.startsWith('variants.')) {
      const all = this.game.variants ?? [], there = {
        'variants.new-name': this.open.has('variants.add'), 'variants.create': this.open.has('variants.add'), 'variants.open': all.length && (which === 'game' || all.some(it => it.id === which)),
        'variants.this': all.length, 'variants.game-name': this.open.has('variants.this'), 'variants.about': this.open.has('variants.this') && this.variant,
      };
      return this.page === 'table' || !this.game.modules.includes('variants') && !all.length || !(there[id] ?? true) ? null : {pressed: false, disabled: id === 'variants.create' && !this.named};
    }
    if (page === 'builder') return this.page === 'table' ? null : free;
    if (page !== this.page) return null;
    // (a card is closed until somebody opens it; the line that opens a rule is there only so long)
    const card = opensCard(ref), isOpen = this.open.has(card ?? ref);
    if (id === 'variables.row') return {...free, open: isOpen};
    if (id === 'rules.closed') return isOpen ? null : free;
    if (['variables.row', 'rules.closed'].includes(card?.split(':')[0]) && !isOpen && !ON_HEAD.includes(id)) return null;
    if (id === 'permissions.cell') return null;
    if (page === 'checks') return this.mistakeAt() ? free : null;
    if (id === 'deck.part') return {pressed: this.part === which, disabled: false};
    if (id === 'deck.open') return this.part === 'values' ? {...free, open: this.open.has(ref)} : null;
    if (id === 'deck.add-value') return this.part === 'values' ? free : null;
    if (OF_VALUE.includes(id)) return this.part === 'values' && this.open.has('deck.open:Points') && cardValuesOf(this.game).length ? free : null;
    if (ON_CARD.includes(id)) return this.part === 'on' && this.game.cardShows?.length ? free : null;
    if (id === 'deck.number') return this.part === 'values' && this.open.has('deck.open:rank') ? free : null;
    if (page === 'timers' && which) return (this.draft ?? this.game).timers?.length ? free : null;
    if (id === 'table.clock') return this.table.clock ? free : null;
    if (id === 'lobby.how-close') return this.open.has('dialog') ? free : null;
    if (id === 'lobby.how') return this.played().howToPlay && !started ? free : null;
    if (id === 'lobby.variant') return !started && this.sent && (which === 'game' ? this.sentGames[''].variants?.length : this.sentGames[which]) ? free : null;
    // ("1 of 2 seats is empty: Start anyway" is there instead of "Start game" until everybody sits)
    if (id.startsWith('lobby.') || id === 'table.start') return started || which && Number(which) === seat || (id === 'lobby.start-anyway' || id === 'table.start') && (id === 'table.start') !== (seat === ME && sam?.seat === SAM && (mia?.seat === MIA || !this.played().players?.[2])) ? null : free;
    const mine = buttonFor(this.played(), ME);
    if (id === 'table.button') return mine?.name === which ? {pressed: false, disabled: !started || ended || !isAwake(this.state(), mine.id)} : null;
    return id === 'table.again' && !this.state().table.ended ? null : free;
  }
  /** The page "Go to" leads to: what is broken is on it. (A card that lands on the wrong cell of the board is no mistake to Checks.) */
  mistakeAt() {
    const {game} = this, lands = game.rules[ruleOf(game, ME)]?.actions[0]?.parameters.find(it => it.id === 2);
    if (+lands?.value === MINE) return null;
    if (!game.modules.includes('permissions')) return null;
    return !mayBoth(game) ? 'permissions' : checkMoves({draft: game}).length ? ruleOf(game, SAM) < 0 ? 'buttons' : 'rules' : null;
  }
  works(run) {
    const game = copy(this.draft ?? this.game), before = JSON.stringify(game);
    run(game, this.end());
    if (JSON.stringify(game) === before) return;
    // (these pages have no Apply)
    if (['look', 'about', 'deck'].includes(this.page)) this.game = game; else this.draft = game;
  }
  /** What a step makes, without its page: in its own variant. False: that one isn't there yet. */
  makes(step) {
    const way = step.in ?? '', game = copy(way === this.variant ? this.game : this.ways[way] ?? null);
    if (!game) return false;
    this.workOf(step)(game, this.end(way));
    if (way === this.variant) this.game = game; else this.ways[way] = game;
    if (step.opens) {
      this.game = {...this.game, variants: game.variants};
      this.ways[step.opens] ??= copy(game);
    }
    return true;
  }
  goTo(page) {
    this.draft = null; // (what is not applied is let go)
    this.open.delete('dialog');
    if (page !== this.page) for (const ref of this.open) if (/^(variables\.row|rules\.closed):/.test(ref)) this.open.delete(ref);
    if (page !== this.page) [this.part] = ['cards', ...['deck.open:rank', 'deck.open:Points', 'looks'].map(it => this.open.delete(it))];
    if (page === 'table') ['variants.add', 'variants.this'].forEach(it => this.open.delete(it));
    if (this.page !== 'table') this.lastPage = this.page;
    this.page = page;
  }
  begins(started) {
    Object.assign(this.table, {game: this.table.game + 1, moves: false, started, ended: false, cards: {}, top: {}, score: {}, round: 1, won: [], clock: false, picked: null});
    if (started && dealt(this.played())) this.deals();
  }
  deals() { Object.assign(this.table.cards, {[HAND]: 3, [HIS_HAND]: 3}); }
  press(ref, step) {
    const {id, which} = splitPlace(ref), {table} = this;
    // (what lies in front of it goes away first)
    if (this.open.delete('dialog')) return;
    this.pressed.add(ref);
    if (id === 'menu') this.goTo(which);
    else if (id === 'bar.build') this.goTo(this.lastPage);
    else if (id === 'bar.play') this.goTo('table');
    else if (id === 'builder.apply') [this.game, this.draft] = [this.draft ?? this.game, null];
    else if (id === 'builder.discard') this.draft = null;
    else if (id === 'builder.save') {
      [this.sent, this.sentGames, table.variant] = [sentNow(this.game, this.variant), copy({...this.ways, [this.variant]: this.game}), this.variant];
      this.losesChairs();
      this.goTo('table');
      this.begins(false);
    }
    else if (id === 'lobby.variant') this.openWay(table.variant = which === 'game' ? '' : which); // (the builder shows it too)
    else if (id === 'variants.open') this.openWay(which === 'game' ? '' : which);
    else if (id === 'variants.add' || id === 'variants.this') {
      this.named = false;
      if (!this.open.delete(id)) this.open.add(id);
    }
    else if (id === 'variants.create') {
      const way = step.opens, name = this.file.variants.find(it => it.id === way).name;
      this.game.variants = [...this.game.variants ?? [], {id: way, name, changes: {}}];
      this.open.delete('variants.add');
      this.ways[way] = copy(this.game); // (a copy of what is on the screen)
      this.openWay(way);
    }
    else if (id === 'lobby.sit') [table.seat, table.samSeat] = [ME, table.seat === SAM ? null : table.samSeat]; // (Sam stood up for him, and stands)
    else if (id === 'lobby.seat-players') table.samSeat = SAM;
    else if (id === 'table.start' || id === 'lobby.start-anyway') this.begins(true);
    else if (id === 'table.again') this.begins(true);
    else if (id === 'table.play-as') table.seat = table.seat === ME ? SAM : ME;
    else if (id === 'table.button') this.play(ME);
    else if (id === 'table.cell' || id === 'table.card') {
      if (+which === HAND && table.cards[HAND] && !this.mayMove(ME, HAND, MINE)) table.refused?.push(ME);
      if (+which === HAND) table.picked = table.cards[HAND] && this.mayMove(ME, HAND, MINE) ? HAND : null;
      else if (table.picked === HAND && +which === MINE) this.moves(ME, HAND, MINE);
    }
    else if (id === 'table.panels') this.open.add('table.show');
    else if (id === 'table.show') table.shown.push(which);
    else if (id === 'table.arrange' || id === 'table.arranging') table.arranging = id === 'table.arrange';
    else if (id === 'lobby.how') this.open.add('dialog');
    else if (id === 'bar.look') this.open.add('bar.theme');
    else if (id === 'bar.theme') { this.theme = which; this.open.delete(id); } // (the menu closes)
    else if (id === 'deck.part') this.part = which;
    else if (id === 'variables.row' || id === 'rules.closed') this.open.add(ref);
    else if (id === 'deck.open') { if (!this.open.delete(ref)) this.open.add(ref); }
    else if (id === 'deck.show-value') {
      this.part = 'on';
      if (!this.game.cardShows?.length) this.open.add('looks');
    }
    else if (id === 'deck.change-look') this.open.add('looks');
    else if (id === 'looks.all') { // (what he picks is on the card, and the library closes)
      this.open.delete('looks');
      this.game.cardShows = copy(this.end().cardShows);
    }
    else if (id === 'deck.add-value') { this.works(this.workOf(step)); this.open.add('deck.open:Points'); } // (the new one is open)
    else if (id === 'builder.checks') this.goTo('checks');
    else if (id === 'checks.go') this.goTo(this.mistakeAt());
    else if (id === 'features.switch') {
      this.game.modules = [...this.game.modules, which];
      if (['variables', 'permissions', 'timers'].includes(which)) this.goTo(which); // (the page of the feature opens, if it has one)
      if (which === 'cardValues') [, this.part] = [this.goTo('deck'), 'values'];
    }
    else if (placeOf(ref).page === this.page && this.page !== 'table') this.works(this.workOf(step));
  }
  workOf(step) { return (game, end) => doWork(this.chapter.key, step, game, end); }
  /** The table has the game that was sent. False: the button sleeps. */
  play(player) {
    const {table} = this, game = this.played(), button = buttonFor(game, player), to = game.rules?.find(rule => rule.triggers.some(it => it.id === button?.id))?.actions[0].parameters.find(it => it.id === 2)?.value ?? 'me.Place';
    const cell = to === 'me.Place' ? PLACE_OF[player] : Number(to);
    if (!table.started || table.ended || !button || !isAwake({game, table: this.state().table}, button.id, player)) return false;
    if (cell in game.grid) this.lands(cell);
    return true;
  }
  mayMove(player, from, to) { return mayMove(this.played(), player, from, to, cell => this.table.cards[cell] ?? 0); }
  /** By hand. False: the game doesn't let him. */
  moves(player, from, to) {
    const {table} = this;
    assert.ok(table.started && !table.ended && table.cards[from], 'a card that is not there');
    if (!this.mayMove(player, from, to)) return false;
    table.cards[from]--;
    table.picked = null;
    this.lands(to);
    return true;
  }
  lands(cell) {
    const {table} = this, game = this.played();
    table.cards[cell] = (table.cards[cell] ?? 0) + 1;
    const rank = game.rules.length < 3 ? Object.values(table.cards).reduce((sum, count) => sum + count, 0) : 2 + Math.floor(Math.random() * 11);
    table.top[cell] = (rank === 1 ? 'Ace' : rank) + ' of Hearts';
    if (cell === MINE && clockRuleAt(game, START_RULE) >= 0) table.clock = true;
    if (cell === HIS && clockRuleAt(game, STOP_RULE) >= 0) table.clock = false;
    const has = asks => ruleWith(game, POINTS_RULE, asks);
    if (isForThree(game)) {
      if ([MINE, HIS, HERS].some(cell => table.cards[cell] !== 1)) return;
      const winner = [ME, SAM, MIA, null][Math.floor(Math.random() * 4)]; // (the highest card is there twice: nobody)
      if (winner) table.score[winner] = (table.score[winner] ?? 0) + 1;
      if (table.score[winner] > 2) Object.assign(table, {ended: true, won: [winner]});
      return this.goBack(true);
    }
    if (table.cards[MINE] !== 1 || table.cards[HIS] !== 1 || !has({when: 0, mine: 0, his: 0})) return;
    const winner = Math.random() < .5 ? ME : SAM, boom = !!ruleWith(game, BOOM_RULE, {boom: 0, 'boom.zero': 0});
    if (boom && Math.random() < .4) {
      [table.top[MINE], table.top[HIS], table.score] = ['7 of Hearts', '7 of Spades', {}];
      return; // (they lie there for a moment)
    }
    if (boom) [table.top[MINE], table.top[HIS]] = ['8 of Hearts', '9 of Spades'];
    const over = winsWithMore(game) ? score => score > 2 : ruleWith(game, WIN_RULE, {when: 0, end: 0}) ? score => score === 3 : () => false;
    table.score[winner] = (table.score[winner] ?? 0) + (givesPoints(game) && table.round % 4 === 2 ? 2 : 1);
    if (over(table.score[winner])) Object.assign(table, {ended: true, won: [winner]});
    if (has({'back-mine': 0, 'back-his': 0})) this.goBack(has({round: 0}));
  }
  /** The clock is over: the game puts down a card of Sam's. */
  clockEnds() {
    const {table} = this;
    table.clock = false;
    if (clockRuleAt(this.played(), END_RULE) < 0 || !table.cards[HIS_HAND]) return;
    table.cards[HIS_HAND]--;
    this.lands(HIS);
  }
  /** The cards of a round go back to the deck, those in the hands stay. */
  goBack(counts) {
    const {table} = this;
    [table.cards[MINE], table.cards[HIS], table.cards[HERS]] = [0, 0, 0];
    if (counts) table.round++;
    if (refilled(this.played())) this.deals();
  }
}

const turnsOf = course => [SAM, MIA].map(player => new SamsTurn(course, player));
/** The runner with the player before it: what tutorial.component.ts does, without its pauses. */
class Player {
  constructor(at) {
    [this.app, this.course, this.before, this.time, this.over, this.asked, this.log] = [new App(at), new Course(LESSONS[at]), null, 0, false, 0, []];
    [this.turn, this.hers] = turnsOf(this.course);
    this.trail = new Trail(LESSONS[at]);
  }
  clone() {
    const player = new Player(this.app.at), {app, course} = this;
    Object.assign(player.app, copy({...app, chapter: null}), {chapter: app.chapter});
    for (const key of Object.keys(course)) player.course[key] = key === 'chapter' ? course.chapter : copy(course[key]);
    for (const turn of ['turn', 'hers']) for (const key of Object.keys(this[turn])) if (key !== 'course') player[turn][key] = this[turn][key];
    player.time = this.time;
    player.trail = new Trail(course.chapter, this.trail.stops);
    [player.noted, player.cameBack] = [this.noted, this.cameBack];
    player.before = this.before && {...this.before};
    return player;
  }
  goTo(at) {
    this.course.goTo(at);
    this.arrive();
  }
  arrive() {
    [this.before, this.app.table.refused, this.noted, this.cameBack] = [null, [], false, false];
    for (const turn of [this.turn, this.hers]) turn.begins();
    this.app.pressed.clear();
    if (!this.course.step.arranges) this.app.table.arranging = false;
  }
  /** The tab is loaded again: only what the tab keeps is left (Lesson). */
  reload() {
    const {at, most, answered, chapter} = this.course;
    this.course = new Course(chapter);
    [this.turn, this.hers] = turnsOf(this.course);
    this.course.goTo(at, answered);
    this.course.most = most;
    this.app.draft = null;
    this.trail = Trail.of(chapter, JSON.parse(JSON.stringify(this.trail.kept())));
    this.arrive();
    this.noted = this.trail.has(at);
  }
  /** Back, as far as it leads away from the step: what goBackTo does in the runner. */
  goBackTo({stop, anew}) {
    const {app, course} = this, {table} = app, step = course.chapter.steps[stop.at];
    app.put(stop.game);
    [app.good, app.whole] = [app.json(), stop.whole && JSON.parse(stop.whole)];
    app.sent = stop.table && sentNow(app.game, app.variant);
    table.shown = [...stop.shown];
    course.goBackTo(stop.at);
    course.standAtEnd();
    this.arrive();
    this.cameBack = true;
    app.open.clear();
    if (anew) {
      Object.assign(app, {sentGames: copy({...app.ways, [app.variant]: app.game})});
      table.variant = app.variant;
      app.losesChairs();
      if (stop.mia?.seat === MIA) table.miaSeat = MIA;
      app.begins(anew === 'round');
      (this.rounds ??= []).push(step.id);
    }
    if (!stop.sam && course.chapter.steps.slice(stop.at).some(it => it.asksLink)) [table.samIn, table.samSeat] = [false, null];
    else if (step.on === 'lobby' && stop.sam?.seat === null && stop.seat !== SAM) table.samSeat = null;
    table.seat = stop.seat;
    app.goTo(stop.table ? 'table' : ['any', 'builder', 'table', 'lobby'].includes(step.on) ? stop.page === 'table' ? app.page : stop.page : step.on);
  }
  back() {
    const {course} = this, now = this.app.state(), turns = !this.talk && course.turnsBack(now), way = turns ? null : this.trail.before(course.at, now);
    if (way) return this.goBackTo(way), true;
    if (!turns) return false;
    course.turnBack();
    course.asked = null;
    return true;
  }
  /** "Do it for me" in a step he had done before. */
  makeAgain() {
    const {app, course} = this, {last, stop} = this.trail.made(course.at);
    if (last !== course.at) this.goTo(last);
    this.noted = true;
    course.standAtEnd();
    if (course.step.on === 'table') app.table.shown = [...stop.shown];
    else [app.whole] = [stop.whole && JSON.parse(stop.whole), app.put(stop.game), app.good = app.json()];
    course.answered = true;
    course.asked = null;
    if (course.step.next) this.goTo(last + 1);
  }
  look = ref => this.app.look(ref);
  /** Leaves behind what is done, and shows what comes next. */
  tick() {
    const {app, course} = this;
    let turns = 0;
    while (!this.over) {
      assert.ok(turns++ < 200, 'round and round: ' + course.step.id + this.log.slice(-6).join(' | '));
      const now = app.state(), back = course.toRedo(now);
      if (back !== null) this.goTo(back);
      this.before ??= now;
      course.recheck(now);
      if (!course.isDone(now, this.before)) break;
      const further = this.cameBack ? this.trail.before(course.at, now) : null;
      if (further) {
        this.goBackTo(further);
        continue;
      }
      const line = course.mendedLine(now, this.before);
      if (line) this.says?.(line);
      if (course.at + 1 >= course.chapter.steps.length) return this.over = true;
      this.goTo(course.at + 1);
    }
    if (this.over) return true;
    const now = app.state(), broken = isBroken(LESSONS, course.chapter, course.most, now, app.whole);
    this.cameBack = false;
    if (!broken && !this.noted && !course.again) [this.noted] = [true, this.trail.comes(course.at, now, app.text(), app.whole && JSON.stringify(app.whole))];
    if (isHere(course.step, now) && this.noted && !broken) this.trail.arrives(course.at, now, app.text());
    const game = tricked(course.step, now, this.before, {broken, again: course.again});
    if (game) {
      if (course.step.trick.until) app.whole = copy(app.game);
      app.game = game;
      this.before = null;
      return this.tick();
    }
    if (!broken && (!app.good || showsWay(course.step, now))) app.good = app.json();
    // (twins lay there until somebody looked)
    if (app.table.cards[MINE] && app.table.cards[HIS] && app.table.top[MINE]?.[0] === '7' && app.table.variant === 'boom') app.goBack(true);
    course.look(now);
    // (Sam has his seat again by himself, and then Mia)
    const comes = course.comes(now);
    if (comes !== null) {
      Object.assign(app.table, comes === SAM ? {samIn: true, samSeat: SAM} : {miaIn: true, miaSeat: MIA});
      return this.tick();
    }
    this.talk = isHere(course.step, now) && !broken ? course.talk() : null;
    this.shown = walk(course.step, app.state(), this.before, this.look, {...course.along(), broken});
    return false;
  }
  rights() { return this.talk ? {places: [], page: false} : rightsOf(this.course.step, this.app.state(), this.before, this.look, this.course.along(), this.shown); }

  /** "Put it back", as the runner does it. */
  putBack() {
    const {app, course} = this, now = app.state(), good = JSON.parse(app.good), withGame = game => ({...now, game, draft: game, edited: false});
    if (good.variant !== app.variant) return app.restore(app.good);
    [app.game, app.draft] = [mend(good.game, app.game, game => !isBroken(LESSONS, course.chapter, course.most, withGame(game), app.whole)), null];
    course.looksAgain(withGame(app.game));
  }

  /** One press that the light or Sam offers; null: there is nothing to press. `stubborn`: the light before Sam's "Next". */
  follow(random) {
    const {app, course, shown} = this, {step} = course;
    if (app.table.clock && random() < .1) return app.clockEnds(), 'the clock is over';
    if (this.talk) return course.wasHeard(), 'Go on';
    if (shown.back) return this.putBack(), shown.back.label;
    if (shown.asksLink) return app.table.samIn = true, 'the link';
    if (shown.lit.length && shown.toPress && !(shown.next && step.remarks && random() < .2)) {
      // (a light on something that isn't there is no light)
      if (!app.look(shown.lit[0])) return null;
      return app.press(shown.lit[0], step), shown.lit[0];
    }
    if (shown.choices.length) {
      const right = shown.choices.find(choice => this.answers?.(choice)) ?? shown.choices.find(choice => choice.right), to = step.task ? app.works(game => nameIt(step, game)) : course.answer(right);
      if (to >= 0 && to !== null) this.goTo(to);
      return right.label;
    }
    if (shown.fill) {
      if (shown.fill.makes) {
        [app.game, app.draft] = [copy(app.draft ?? app.game), null];
        shown.fill.makes(app.game);
      } else if (shown.fill.until) app.named = true; else app.works(app.workOf(step));
      return shown.fill.label;
    }
    if (shown.next) {
      if (!course.helpless && course.told < (step.tells?.length ?? 0)) course.tellNext();
      else if (course.at + 1 >= course.chapter.steps.length) this.over = true;
      else this.goTo(course.at + 1);
      return shown.next;
    }
    if (shown.task) {
      app.works(app.workOf(step));
      const [first] = step.task.check(app.state());
      course.asked = {how: 'check', key: first?.key ?? '', times: this.asked++};
      if (!first) course.answered = true;
      return COMMON.check;
    }
    // (he takes his time)
    for (let waits = 0; waits < 9 && !course.helpless; waits++) {
      const did = this.samsTurn(1000);
      if (did) return did;
    }
    return course.helpless ? 'Sam gives up' : app.table.clock ? (app.clockEnds(), 'the clock is over') : null;
  }
  /** So much later (ms): what Sam does by then, or Mia. */
  samsTurn(later) {
    this.time += later;
    return this.takes(this.turn) ?? this.takes(this.hers);
  }
  takes(turn) {
    const {app} = this, {player} = turn, play = turn.takes(app.state(), this.time);
    if (!play) return null;
    const {move, button} = play, did = move ? app.moves(player, move.from, move.to) : app.play(player);
    if (!move) assert.equal(button, buttonFor(app.game, player).id);
    if (did) turn.worked(this.time); else turn.failed(app.state());
    if (did || !move) return did ? move ? 'Sam puts a card down' : player === SAM ? 'Sam plays' : 'Mia plays' : 'the game does not let him';
    app.table.refused.push(SAM);
    return 'Sam may not move his card';
  }

  /** Follows the light until the chapter is over; says where he is caught. */
  toTheEnd(random, until = null) {
    let last = '', stepAt = -1, seen = new Map();
    for (let i = 0; i < 700; i++) {
      if (this.tick()) return null;
      if (until !== null && this.course.at >= until) return null;
      const {step} = this.course, now = this.app.state(), words = this.talk ? this.talk[0].say : inWords(this.shown.say, now, {mine: MINE, his: HIS});
      const is = JSON.stringify([step.id, now.page, words, this.shown.lit, this.shown.next, this.shown.task?.map(line => line.ok)]);
      if (stepAt !== this.course.at) [stepAt, last, seen] = [this.course.at, '', new Map()];
      if (is !== last && !step.remarks) {
        const pair = [last, is].join(' > '), times = (seen.get(pair) ?? 0) + 1;
        seen.set(pair, times);
        if (times > 2) return 'in a circle: ' + pair;
      }
      last = is;
      const did = this.follow(random);
      this.log.push(`${step.id} [${now.page}] ${words.slice(0, 60)} >> ${did}`);
      if (did === null) return 'nothing to press: ' + is;
    }
    return 'never at the end: ' + last;
  }
}

/** The same numbers every time. */
const numbers = seed => () => {
  seed = seed + 0x6D2B79F5 | 0;
  let t = Math.imul(seed ^ seed >>> 15, 1 | seed);
  t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t;
  return ((t ^ t >>> 14) >>> 0) / 4294967296;
};
const one = (random, of) => of[Math.floor(random() * of.length)];
const caught = (player, what, problem) => `${what}: ${problem}\n  ${player.log.slice(-14).join('\n  ')}`;

/** A place where each step begins, for a player who does all as Sam says. */
const arrivals = LESSONS.map((chapter, at) => {
  const player = new Player(at), random = numbers(at), there = [];
  chapter.steps.forEach((_, i) => {
    const problem = player.toTheEnd(random, i);
    assert.equal(problem, null, problem && caught(player, chapter.key, problem));
    if (!player.over && player.course.at === i) there[i] = player.clone(); // (nobody comes to a step that only repairs what he may have done)
  });
  assert.equal(player.toTheEnd(random), null, chapter.key);
  return there;
});

/** The later steps of the chapter whose work can be done on the page that is open. */
const laterWork = ({app, course}, anywhere) => course.chapter.steps.slice(course.at + 1).filter(step => WORK[`${course.chapter.key}/${step.id}`] && (anywhere || step.on === app.page && !step.opens && (step.in ?? '') === app.variant));

const allowed = (player, random) => {
  const {app, course} = player, rights = player.rights(), presses = [];
  for (const ref of rights.places) if (app.look(ref) && !(ref === 'builder.apply' && !app.draft)) presses.push(() => (app.press(ref, course.step), ref));
  if (app.page !== 'table') for (const ref of givenAt(LESSONS, course.chapter.key, course.at + 1, FROM_START)) if (ref.startsWith('menu:')) presses.push(() => (app.press(ref, course.step), ref));
  if (rights.page) for (const step of laterWork(player)) presses.push(() => (app.works(app.workOf(step)), 'early: ' + step.id));
  if (player.shown.next || player.talk) presses.push(() => player.follow(random));
  return presses;
};

/** Places that are called by a name of their own. (These four are words of his, too.) */
const NAMED = PLACES.filter(({name}) => /^\W*[A-Z]/.test(name) && !name.includes('{}') && !['Play', 'Build', 'When', 'Do'].includes(name));
/** What Sam names or lights now is there, and is kept off the player all the same (guard.ts, without the page): also in what he says of work that isn't right yet, asked for a check or a hint. */
const keptOff = player => {
  const {app, course: {step, chapter, at, told = 0, answered}, shown, before} = player, now = app.state(), rights = player.rights(), given = givenAt(LESSONS, chapter.key, at + 1, FROM_START);
  const tell = isHere(step, now) && step.tells?.[told], open = shown.task && !answered ? step.task.check(now) : [];
  // (while he only tells what is on the page, Next is lit)
  if (tell && !tell.tries) return [];
  const lights = open.flatMap(it => it.light).filter(light => !light.look && (light.when?.(now, before) ?? true));
  // ("the page Players" is the menu, and that always works)
  const words = [shown.say, ...open.flatMap(it => [it.say, it.hint, it.more]), ...lights.map(light => light.say)].filter(Boolean).map(it => it.replace(/\bpage [A-Z]\w*/g, 'page'));
  const named = NAMED.filter(({name}) => words.some(it => new RegExp(`(?<![\\w+])${name.replace(/[+?&]/g, '\\$&')}(?! long|\\w)`).test(it))).map(({id}) => id);
  const works = ref => {
    const {id} = splitPlace(ref), {page} = placeOf(ref);
    return OPENS.includes(id) || rights.places.some(it => it === ref || it.startsWith(ref + ':')) || rights.page && page === app.page || page === 'bar' && !/build|play|invite/.test(id);
  };
  const places = [...shown.toPress ? shown.lit : [], ...lights.flatMap(light => typeof light.at === 'function' ? light.at(now) : light.at), ...tell ? [tell.at] : [], ...named];
  return places.filter(ref => app.look(ref) && (placeOf(ref).whole === ALWAYS || given.has(ref) || given.has(splitPlace(ref).id)) && !works(ref)).map(ref => `${ref}: "${words.join(' | ')}"`);
};

LESSONS.forEach((chapter, at) => test(`chapter ${at + 1}: what Sam names or lights works at once, on every page where the player can be then`, () => {
  const pages = i => [...givenAt(LESSONS, chapter.key, i + 1, FROM_START)].filter(ref => ref.startsWith('menu:')).map(ref => ref.slice('menu:'.length));
  let looked = 0;
  arrivals[at].forEach((there, i) => ['', ...pages(i)].forEach(page => {
    const player = there.clone(), {app, course} = player;
    if (page && app.page !== 'table') app.goTo(page);
    for (let n = 0; n < 20 && !player.tick() && course.at === i; n++) {
      while (player.talk) [course.wasHeard(), player.tick()];
      assert.deepEqual(keptOff(player), [], `${chapter.steps[i].id}, on ${app.page}`);
      looked++;
      // (up to the work that is the player's own)
      if (!player.shown.next) break;
      player.follow(numbers(i));
    }
  }));
  assert.ok(looked >= chapter.steps.length, 'it was looked at');
}));

/** Everything in a game that somebody can take away or change: what it is, what is done with it, and where it is. */
const harms = game => [
  ...['variables', 'manualTriggers', 'players', 'rules', 'timers'].flatMap(list => (game[list] ?? []).map((_, i) => [`${list} ${i} is gone`, it => it[list].splice(i, 1), it => it[list][i]])),
  ...(game.variables ?? []).map((_, i) => [`variable ${i} starts at 8`, it => { it.variables[i].initialValue = '8'; }, it => it.variables[i].initialValue]),
  ...game.rules.flatMap((rule, i) => rule.actions.map((_, j) => [`step ${j} of rule ${i} is gone`, it => it.rules[i].actions.splice(j, 1), it => it.rules[i].actions[j]])),
  ...(game.permissions?.entries ?? []).map((_, i) => [`line ${i} is gone`, it => it.permissions.entries.splice(i, 1), it => it.permissions.entries[i]]),
  ...Object.keys(game.grid ?? {}).map(cell => [`cell ${cell} is plain`, it => { delete it.grid[cell]; }, it => it.grid[cell]]),
];

LESSONS.forEach((chapter, at) => test(`chapter ${at + 1}: what is put back is there again, what he made stays, and the step goes on`, () => {
  let times = 0;
  chapter.steps.forEach((step, i) => {
    if (!arrivals[at][i] || !step.task && !step.done || ['any', 'table', 'lobby', 'checks'].includes(step.on) || step.unapplied || step.opens || step.trick || chapter.own) return;
    const player = arrivals[at][i].clone(), {app} = player;
    app.goTo(step.on === 'builder' ? 'rules' : step.on);
    if (step.in && app.variant !== step.in) app.openWay(step.in);
    player.tick();
    if (player.talk) player.course.wasHeard(), player.tick();
    if (player.course.at !== i || player.shown.back) return;
    const before = copy(app.game), made = copy(before);
    app.workOf(step)(made, app.end());
    for (const [harm, does, where] of harms(before)) {
      // He makes his step, and with the same Apply something is gone that was there before it (things are added at the end)
      const it = player.clone(), game = copy(made), what = `${step.id}: ${harm}`;
      try { does(game); } catch { continue; }
      it.app.game = game;
      if (it.tick() || it.course.at !== i || !it.shown.back) continue;
      times++;
      assert.equal(it.follow(numbers(1)), COMMON.putBack, what);
      const back = it.app.game, over = it.tick(); // (in the next step Sam may break something himself)
      assert.ok(over || !it.shown.back, what + ': still something is gone');
      // (when it was the very thing that this step changed, his work at it is gone with it)
      if (JSON.stringify(where(before)) === JSON.stringify(where(made))) {
        assert.deepEqual(back, made, what);
        // (only the name may still be asked for, and what Sam has to tell there be heard)
        assert.ok(over || it.course.at !== i || it.talk || it.shown.choices.length || it.shown.next || !step.task, `${what}: he stays there, ${it.shown.say}`);
      }
      const problem = it.toTheEnd(numbers(i));
      assert.equal(problem, null, problem && caught(it, what, problem));
    }
  });
  if (process.env.SHOW) console.log(chapter.key, times);
}));

test('chapter 5: Round is right, and Score starts at 1 instead of 0: Score is put back, Round stays, and it goes on', () => {
  const at = LESSONS.findIndex(chapter => chapter.key === 'three'), i = LESSONS[at].steps.findIndex(step => step.id === 'round'), player = arrivals[at][i].clone(), {app, course} = player;
  app.goTo('variables');
  player.tick();
  app.works(app.workOf(course.step));
  const right = copy(app.draft);
  variableOf(app.draft, 'Score').initialValue = '1';
  player.course.asked = {how: 'check', key: 'start:0', times: 1};
  app.press('builder.apply', course.step);
  assert.ok(!player.tick() && player.shown.back);
  assert.equal(player.follow(numbers(1)), COMMON.putBack);
  assert.deepEqual(app.game, right);
  assert.ok(!player.tick() && (course.at > i || player.shown.choices.length), 'it goes on: ' + player.shown.say);
});

test('the checks are one click away whatever the step is, like the menu', () => {
  const {steps} = LESSONS[8], player = arrivals[8][steps.findIndex(step => step.id === 'alone')].clone();
  player.tick();
  assert.ok(player.app.mistakeAt() && !player.course.asked, 'something is broken, and he has asked for nothing yet');
  assert.ok(player.rights().places.includes('builder.checks'), 'what the hint lights works before the hint');
  assert.deepEqual(OPENS, ['menu', 'builder.checks', 'checks.go']);
});

LESSONS.forEach((chapter, at) => test(`chapter ${at + 1}: whatever he presses, the light leads to the end`, () => {
  assert.ok(arrivals[at].filter(Boolean).length > chapter.steps.length / 2);
  arrivals[at].forEach((there, i) => {
    for (let seed = 1; seed < 9; seed++) {
      const player = there.clone(), random = numbers(1000 * i + seed);
      for (let clicks = 1 + Math.floor(random() * 7); clicks > 0 && !player.tick(); clicks--) {
        const press = one(random, allowed(player, random));
        player.log.push(`${player.course.step.id}: ${press?.() ?? 'nothing works'}`);
      }
      const problem = player.over ? null : player.toTheEnd(random);
      assert.equal(problem, null, problem && caught(player, `${chapter.steps[i].id}, ${seed}`, problem));
    }
  });
}));

LESSONS.forEach((chapter, at) => test(`chapter ${at + 1}: whoever has done a later step already is not caught there, and neither is a tab that was loaded again`, () => {
  arrivals[at].forEach((there, i) => {
    for (const early of laterWork({app: there.app, course: {chapter, at: i}}, true)) for (const until of [undefined, 1]) {
      const player = there.clone(), {app} = player;
      player.tick();
      // (all the work up to that step, or only that one: as a file from elsewhere could have it)
      const some = chapter.steps.slice(until ? chapter.steps.indexOf(early) : i, chapter.steps.indexOf(early) + 1);
      if (!some.map(step => app.makes(step)).every(made => made)) continue; // (nobody can work in a variant that isn't there)
      player.log.push(`${chapter.steps[i].id}: early ${early.id}`);
      player.reload();
      const problem = player.toTheEnd(numbers(i));
      assert.equal(problem, null, problem && caught(player, `${chapter.steps[i].id}, early ${early.id}`, problem));
    }
  });
}));

LESSONS.forEach((chapter, at) => test(`chapter ${at + 1}: when the table is cleared, or the chairs are empty, the player is led back there`, () => {
  arrivals[at].forEach((there, i) => {
    const stands = ({table}) => { [table.seat, table.samSeat, table.miaSeat] = [null, null, null]; }, {started} = there.app.table;
    // (in a running game his chair is under "Play as", which he has since chapter 2)
    const sits = givenAt(LESSONS, chapter.key, i, FROM_START).has('table.play-as');
    for (const upset of [
      app => app.begins(false), app => { app.begins(false); stands(app); }, app => { app.begins(false); app.table.seat = at ? SAM : ME; },
      ...started ? [app => app.begins(true)] : [], ...started && sits ? [stands, ({table}) => { table.seat = SAM; }] : [],
    ]) {
      const player = there.clone();
      player.tick();
      upset(player.app);
      const problem = player.toTheEnd(numbers(i));
      assert.equal(problem, null, problem && caught(player, `${chapter.steps[i].id}, ${upset}`, problem));
    }
  });
}));

LESSONS.forEach((chapter, at) => test(`chapter ${at + 1}: when all that was made in it is gone, Sam puts it back or it is made again`, () => {
  const begun = copy(arrivals[at][0].app.game);
  arrivals[at].forEach((there, i) => {
    // (gone before the step begins, or in the middle of it, or together with the way to its page)
    for (const looked of [false, true, 'page']) {
      const player = there.clone(), {on} = chapter.steps[i];
      if (looked === true) player.tick();
      // (at the table the builder shows the way that is played there, if there is one)
      const ways = waysOf(begun), way = on === 'table' && ways[player.app.variant] ? player.app.variant : '';
      Object.assign(player.app, {game: copy(ways[way] ?? begun), variant: way, ways: {...ways, '': copy(begun)}, draft: null}, looked === 'page' && !['any', 'table', 'lobby', 'builder'].includes(on) ? {page: on} : {});
      const problem = player.toTheEnd(numbers(i));
      assert.equal(problem, null, problem && caught(player, `${chapter.steps[i].id}, ${looked}`, problem));
    }
  });
}));

test('done is done: a line that was not told yet holds nobody back, and what is worth saying comes in the next talk', () => {
  const at = LESSONS.findIndex(chapter => chapter.key === 'won'), step = LESSONS[at].steps.findIndex(it => it.id === 'features');
  const player = arrivals[at][step].clone();
  const press = () => { player.tick(); return player.shown.lit[0]; };
  while (press() !== 'features.feature:variables') player.follow(numbers(1));
  assert.ok(player.rights().places.includes('features.switch:variables'), 'he can press it while Sam still talks');
  player.app.press('features.switch:variables', player.course.step);
  player.tick();
  assert.equal(player.course.step.id, 'add-score');
  assert.match(player.talk[0].say, /You are faster than me/);
  assert.equal(player.talk.length, 1 + LESSONS[at].steps[step + 1].talk.length);
});

test('chapter 5: the player hides the round: Sam asks, and it is shown again or stays a secret that he never speaks of', () => {
  const at = LESSONS.findIndex(chapter => chapter.key === 'three'), {steps} = LESSONS[at], ids = steps.map(step => step.id);
  const play = (answers, audiences) => {
    const player = arrivals[at][ids.indexOf('back')].clone(), {app} = player, lines = [], round = variableOf(app.game, 'Round');
    round.visibility = {audiences, playerIds: [], teamIds: []};
    player.answers = answers;
    const follow = player.follow;
    player.follow = random => {
      const line = player.talk?.[0].say ?? player.shown.say;
      if (lines.at(-1)?.[1] !== line) lines.push([player.course.step.id, line]);
      return follow.call(player, random);
    };
    assert.equal(player.toTheEnd(numbers(5)), null, player.log.slice(-9).join('\n'));
    const from = lines.findIndex(([id]) => id === 'hidden');
    return {player, lines: from < 0 ? [] : lines.slice(from), steps: [...new Set(lines.map(([id]) => id))]};
  };
  for (const nobody of [[], [1]]) {
    const shown = play(undefined, nobody), secret = play(choice => choice.to, nobody);
    assert.match(shown.lines[0][1], /I can’t see it! Did you hide it\?/);
    assert.ok(shown.steps.includes('show-round') && isSeen(variableOf(shown.player.app.game, 'Round')));
    assert.deepEqual(shown.player.app.table.shown, ['Players', 'Variables']);
    assert.ok(shown.lines.some(([id, line]) => id === 'arrange' && line.includes('which round it is')));
    // (his choice: the panel Variables would have nothing to show)
    assert.ok(!secret.steps.includes('show-round') && !isSeen(variableOf(secret.player.app.game, 'Round')));
    assert.deepEqual(secret.player.app.table.shown, ['Players']);
    const told = secret.lines.filter(([id]) => id !== 'hidden').map(([, line]) => line);
    assert.ok(told.some(line => line.startsWith('There they are: our points!')));
    for (const line of told) assert.ok(!/\bround\b|Variables/.test(line) || line.includes('our secret'), line);
  }
  assert.deepEqual(play(undefined, [0]).lines, [], 'nobody hid it: nobody asks');
  // The points: what he hides of them is gone, and Sam puts it back, as since chapter 4
  const player = arrivals[at][ids.indexOf('panels')].clone();
  variableOf(player.app.game, 'Score').visibility = {audiences: [], playerIds: [], teamIds: []};
  player.tick();
  assert.equal(player.shown.say, COMMON.broken);
  player.follow(numbers(1));
  assert.ok(isSeen(variableOf(player.app.game, 'Score')));
});

test('sent back a second time, Sam says plainly what to press', () => {
  const player = arrivals[3][1].clone(), go = page => { player.app.goTo(page); player.tick(); return player.shown.say; };
  go('features');
  assert.equal(go('rules'), COMMON.wandered);
  go('features');
  assert.match(go('board'), /^Once more, slowly! First press “.*”\. Then press “Next”\.$/);
});

test('both buttons repaired at once: Sam says so and goes on, and never presses a button that sleeps', () => {
  const at = LESSONS.findIndex(chapter => chapter.key === 'cheating'), {steps} = LESSONS[at], run = (from, ...work) => {
    const player = arrivals[at][steps.findIndex(step => step.id === from)].clone(), said = [];
    player.tick();
    const game = copy(player.app.game);
    for (const id of work) doWork('cheating', steps.find(step => step.id === id), game, player.app.end());
    player.app.game = game;
    player.reload();
    player.says = line => said.push(line);
    assert.equal(player.toTheEnd(numbers(1)), null, from);
    return said;
  };
  const {twice, 'sam-twice': samTwice} = Object.fromEntries(steps.map(step => [step.id, step]));
  assert.deepEqual([run('start-mixed', 'usable'), run('start-honest', 'usable-his'), run('start-mixed', 'usable', 'usable-his')], [[twice.mended.say], [samTwice.mended.say], [twice.mended.say, samTwice.mended.say]]);
  // "Two cards? That is cheating!" is never said to one card
  const one = arrivals[at][steps.findIndex(step => step.id === 'twice')].clone();
  one.goTo(steps.findIndex(step => step.id === 'hey'));
  one.tick();
  assert.notEqual(one.course.step.id, 'hey');
  assert.match(steps.find(step => step.id === 'usable').handsOff.say, /MY button is fine/);
});

test('when his button does not work at all, he gives up after two tries and the chapter goes on', () => {
  const at = LESSONS.findIndex(chapter => chapter.key === 'joins'), player = arrivals[at][LESSONS[at].steps.findIndex(step => step.id === 'again')].clone();
  buttonOf(player.app.game, SAM).availableWhen = 'cards(1) = 5';
  assert.equal(player.toTheEnd(numbers(1)), null);
  assert.equal(player.log.filter(line => line.includes(COMMON.helpless.slice(0, 20))).length, 2, 'once in each of his turns');
});

// ---- The match at the end of a chapter, moment by moment

const TICK = 500, MATCHES = LESSONS.map((chapter, at) => ({at, step: chapter.steps.at(-1)})).filter(({step}) => step.remarks);
/** Plays at the table until the game is over. `slow`: after each card the table moves for so long (ms); `seen`: called at every look. */
function match(player, random, slow, seen = () => {}) {
  const {app} = player;
  let still = 0, lay = '';
  for (let time = 0; time < 1800000; time += TICK) {
    // (the page knows how all will lie before the cards have moved there)
    const now = JSON.stringify([app.table.cards, app.table.round, app.table.ended]);
    if (now !== lay) [lay, still, app.table.moves] = [now, time + slow, slow > 0];
    if (time >= still) app.table.moves = false;
    assert.ok(!player.tick());
    seen(time);
    if (app.state().table.ended) return;
    player.samsTurn(TICK);
    // (the player's buttons wait for the cards)
    const [lit] = player.shown.lit;
    if (!app.table.moves && player.shown.toPress && lit && random() < .5) app.press(lit, player.course.step);
    if (app.table.clock && !app.table.moves && random() < .1) app.clockEnds();
  }
  assert.fail('the match never ends: ' + JSON.stringify(app.table));
}
const atMatch = ({at}) => arrivals[at][LESSONS[at].steps.length - 1].clone();
/** His button works only then, in the builder and in the game on the table. */
const samsUsable = ({app}, when) => {
  buttonFor(app.game, SAM).availableWhen = when;
  [app.sent, app.sentGames] = [sentNow(app.game, app.variant), {...app.sentGames, [app.variant]: copy(app.game)}];
};

test('every chapter from the fifth on ends with a match', () => assert.deepEqual(MATCHES.map(it => it.at + 1), LESSONS.map((_, at) => at + 1).filter(chapter => chapter > 4)));

for (const it of MATCHES) test(`chapter ${it.at + 1}: matches one after the other, on a fast and on a very slow table: Sam never gives up, says who won, and "Play again" begins a new one`, () => {
  for (const [slow, seed] of [[0, 1], [0, 2], [2500, 3], [10000, 4]]) {
    const player = atMatch(it), random = numbers(seed * 100 + slow), {app} = player, told = new Set();
    player.tick();
    if (!app.table.started) app.begins(true);
    for (let round = 0; round < 2; round++) {
      match(player, random, slow, () => assert.ok(!player.course.helpless, `he gives up: slow ${slow}, match ${round + 1}`));
      // (he looks at it for a while)
      for (let i = 0; i < 30; i++) player.samsTurn(TICK);
      player.tick();
      const won = [ME, SAM, MIA].indexOf(app.table.won[0]), {say} = it.step.asides[won], {shown} = player, game = app.table.game;
      assert.equal(shown.say, say);
      told.add(won);
      assert.deepEqual([shown.lit, shown.toPress, shown.next], [['table.again'], true, it.step.next]);
      assert.ok(player.rights().places.includes('table.again'));
      app.press('table.again', it.step);
      player.tick();
      assert.deepEqual([app.table.game, player.shown.say], [game + 1, it.step.say]);
    }
  }
});

test('his button sleeps for ten seconds and then wakes: he gives up, and takes it back', () => {
  for (const it of MATCHES) {
    const player = atMatch(it), {app, turn, course} = player;
    if (!buttonFor(app.game, SAM)) continue; // (chapter 13: the game deals, and nobody presses anything)
    player.tick();
    app.begins(true);
    // (his turn: in the matches without a hand the player's card lies there)
    Object.assign(app.table.cards, {[MINE]: it.step.samMoves ? 0 : 1});
    const {id: button, availableWhen} = buttonFor(app.game, SAM), asks = seconds => {
      for (let i = 0; i < seconds * 1000 / TICK; i++) {
        const play = turn.takes(app.state(), player.time += TICK);
        if (play) return play;
      }
      return null;
    };
    samsUsable(player, 'cards(1) = 5');
    assert.equal(asks(10), null);
    assert.ok(course.helpless, 'nothing moves, and it does not work');
    const {say, next} = walk(it.step, app.state(), app.state(), player.look, course.along());
    assert.deepEqual([say, next], [COMMON.helpless, COMMON.go]);
    samsUsable(player, availableWhen);
    assert.deepEqual(asks(1.5), {button}, 'soon after it woke');
    assert.ok(!course.helpless);
    // ... and a new game makes good what didn't work in the last one
    for (let i = 0; i < 2; i++) turn.failed(app.state());
    assert.ok(course.helpless);
    app.begins(true);
    turn.takes(app.state(), player.time += TICK);
    assert.ok(!course.helpless);
  }
});

test('nothing that the game refuses is his failure while cards move or when the game is over, and once it is over nobody needs him', () => {
  const [it] = MATCHES, player = atMatch(it), {app, turn, course} = player;
  player.tick();
  app.begins(true);
  app.table.moves = true;
  for (let i = 0; i < 5; i++) turn.failed(app.state());
  Object.assign(app.table, {moves: false, ended: true, won: [SAM]});
  for (let i = 0; i < 5; i++) turn.failed(app.state());
  assert.ok(!course.helpless);
  course.helpless = true;
  player.tick();
  assert.deepEqual([player.shown.lit, player.shown.say], [['table.again'], it.step.asides[1].say]);
});

LESSONS.forEach((chapter, at) => test(`chapter ${at + 1}: a part can be done again, from every step of it`, () => {
  const {parts, steps} = chapter, starts = parts.map(part => steps.findIndex(step => step.id === part.from));
  assert.equal(starts[0], 0, 'the first part is the beginning');
  assert.ok(parts.length > 1 && starts.every((start, i) => !i || start > starts[i - 1]), 'in their order');
  assert.equal(new Set(parts.map(part => part.name)).size, parts.length, 'each has its own name');
  steps.forEach((step, i) => {
    if (!arrivals[at][i]) return;
    const player = arrivals[at][i].clone(), part = player.course.partOf(i);
    assert.equal(part, starts.filter(start => start <= i).length - 1, step.id);
    // The game goes back to how it was when the part began; whatever lies on the table is over
    const from = arrivals[at][starts[part]].clone();
    player.app.restore(from.app.json());
    player.app.sent = undefined;
    if (at) player.app.table.seat = SAM; // (also when he played from Sam's chair)
    player.course.goBackTo(starts[part]);
    assert.deepEqual([player.course.at, player.course.told, player.course.answered], [starts[part], 0, false], step.id);
    const problem = player.toTheEnd(numbers(i));
    assert.equal(problem, null, problem && caught(player, `${step.id}, part ${parts[part].name}`, problem));
  });
}));

// ---- Back

/** The chapters played to their end. */
const played = LESSONS.map((_, at) => {
  const player = arrivals[at][0].clone();
  for (let i = 0; i < 900; i++) {
    if (player.tick()) return player;
    player.last = player.course.at;
    player.follow(numbers(i));
  }
  assert.fail('no end');
});

LESSONS.forEach((chapter, at) => test(`chapter ${at + 1}: back from its last step to its first, and forward again with what he had made: the game is the same as before`, () => {
  const {steps} = chapter, last = arrivals[at].findLastIndex(Boolean);
  for (const from of [last, ...arrivals[at].map((there, i) => there && i % 3 === 1 ? i : 0).filter(Boolean)]) {
    const player = arrivals[at][from].clone(), {app} = player, kept = () => player.trail.stops, then = kept(), random = numbers(from);
    player.tick();
    const end = app.text(), game = (stops, step) => stops.find(stop => stop.at === step)?.game;
    // Back, and back again: each time a step further, never one that is done at once
    for (let presses = 0; ; presses++) {
      assert.ok(presses < 200, 'never at the beginning');
      // (the tab may be loaded again on the way)
      if (from !== last && presses % 4 === 2) assert.ok(!(player.reload(), player.tick()));
      const {at: before} = player.course, lines = player.course.told;
      if (!player.back()) break;
      player.tick();
      const {at: now} = player.course, what = `${steps[before].id} > ${steps[now].id}`;
      assert.ok(now < before || now === before && (player.talk || player.course.told < lines), what + ': no way back');
      if (now === before) continue;
      // (where Sam plays his trick, he has played it again)
      const was = JSON.parse(game(then, now));
      if (!isSame(app.text(), JSON.stringify(was))) steps[now].trick?.does(was);
      assert.ok(isSame(app.text(), JSON.stringify(was)), what + ': not the game as it was');
      assert.ok(!app.draft && !player.shown.back, what);
      // (a card can't be taken back: the same round begins again)
      const stop = then.find(it => it.at === now), {table} = app.state();
      assert.equal(table.seat, stop.seat, what + ': another seat');
      assert.ok(!stop.table || table.lay() === stop.table.lay && table.started === stop.table.started && !table.old, what + ': another table');
      if (player.talk) player.course.fromEnd ||= assert.ok(player.course.fromEnd, what + ': the last page first');
    }
    assert.equal(player.course.at, 0);
    assert.ok(player.talk, 'the first talk');
    // (with the step that is now on the way)
    assert.deepEqual(kept().map(stop => stop.at), then.map(stop => stop.at));
    // Forward: what he had made is there with one click a step, what lies on the table he plays again
    for (let clicks = 0; player.course.at < from; clicks++) {
      assert.ok(clicks < 500, 'never there again: ' + player.course.step.id + player.log.slice(-8).join(' | '));
      assert.ok(!player.tick());
      if (player.course.at >= from) break;
      const made = !player.talk && !player.course.again && player.trail.made(player.course.at);
      if (made && isHere(player.course.step, app.state())) player.makeAgain(); else player.log.push(player.follow(random));
      if (made) player.log.push('again: ' + player.course.step.id);
      if (from !== last && clicks % 5 === 3 && !player.over) player.reload();
    }
    player.tick();
    assert.equal(player.course.at, from);
    assert.ok(isSame(app.text(), steps[from].trick ? game(kept(), from) : end) || steps[from].trick, steps[from].id + ': another game than before');
    assert.deepEqual(kept().map(stop => [stop.at, isSame(stop.game, then.find(it => it.at === stop.at).game)]), then.map(stop => [stop.at, true]), 'nothing of it is lost');
    const problem = player.toTheEnd(random);
    assert.equal(problem, null, problem && caught(player, steps[from].id, problem));
  }
}));

test('Back: a step made in another way the second time: what was kept of the steps after it is gone, and nothing of it comes back', () => {
  let other = 0;
  LESSONS.forEach((chapter, at) => {
    const there = arrivals[at].findLastIndex(Boolean), player = arrivals[at][there].clone(), {app} = player;
    player.tick();
    const made = () => player.trail.stops.map(stop => stop.at).filter(step => player.trail.made(step)), last = made().at(-1);
    while (player.course.at > last || player.talk) assert.ok(player.back() && !player.tick());
    if (player.course.at !== last) return;
    // He goes some steps further back, and gives the game another name there: it is another game now
    for (let i = 0; i < 40 && (player.course.at > last - 3 || app.page === 'table'); i++) assert.ok(player.back() && !player.tick());
    const from = player.course.at, before = made();
    assert.ok(before.includes(last), chapter.key);
    for (let i = 0; i < 40 && player.course.at === from; i++) {
      player.follow(numbers(i));
      // (also after what the pretend player has ready, and applied)
      app.works(game => { game.name = 'Mine'; });
      if (app.draft) [app.game, app.draft] = [app.draft, null];
      if (player.tick()) return;
    }
    if (player.course.at <= from) return;
    assert.deepEqual(made().filter(step => step > from), [], chapter.key + ': his older work is still there');
    assert.deepEqual(player.trail.stops.filter(stop => stop.at > player.course.at), [], chapter.key);
    other++;
  });
  assert.ok(other >= 8, other + ' chapters tried');
});

test('Back: saving a game or opening one of its variants makes nothing; other work is seen as soon as the same variant is open', () => {
  const rule = (description, id) => ({description, triggers: [], actions: [{id: 2, parameters: []}], ...id && {id}}), boom = changes => [{id: 'boom', name: 'Boom!', changes}];
  const text = (mine, {id, open, variants = boom({rules: [1]})} = {}) => JSON.stringify({name: 'High Card', rules: [rule(mine, id)], variants, teams: [], ...open && {openWay: {id: 'boom', base: {name: 'High Card', rules: [rule(open)]}}}});
  assert.ok(isSame(text('a'), text('a', {id: 4})), 'a number for the rule');
  assert.ok(isSame(text('b', {open: 'a', variants: boom({})}), text('b', {open: 'a', id: 2})), 'the differences are worked out');
  assert.ok(isSame(text('a'), text('b', {open: 'a', variants: boom({})})), 'only another one is open');
  assert.ok(!isSame(text('a'), text('b')) && !isSame(text('a'), text('b', {open: 'b'})) && !isSame(text('a'), text('a', {variants: boom({rules: [2]})})), 'other work');
  // He comes to a step with Boom! open, that he had made in another way: seen when the game itself is open again
  const chapter = {key: 'x', parts: [], steps: ['a', 'b', 'c'].map(id => ({id, on: 'rules', done: () => false}))}, now = new App(3).state();
  for (const [changes, stops] of [[{rules: [1]}, [0, 1, 2]], [{rules: [2]}, [0, 1]]]) {
    const trail = new Trail(chapter);
    [0, 1, 2].forEach(at => trail.comes(at, now, text('a')));
    trail.comes(1, now, text('b', {open: 'a', variants: boom({})}));
    assert.equal(trail.stops.length, 3);
    assert.ok(trail.arrives(1, now, text('a', {variants: boom(changes)})) && !trail.arrives(1, now, text('z')));
    assert.deepEqual(trail.stops.map(stop => stop.at), stops);
  }
});

test('Back: what the tab keeps of a whole chapter is small', () => {
  const sizes = played.map(player => JSON.stringify(player.trail.kept()).length);
  if (process.env.SHOW) console.log('sizes', sizes.join(' '));
  // (chapter 14, played in the app: 143 000 characters. A tab keeps about 5 million)
  assert.ok(Math.max(...sizes) < 250_000, sizes.join(' '));
  // (and it is all there again)
  for (const {trail, course} of played) assert.deepEqual(copy(Trail.of(course.chapter, copy(trail.kept())).stops), copy(trail.stops));
});

test('Back: one press from every step; the round begins again only when a card would have to be taken back', () => {
  const again = LESSONS.map((chapter, at) => arrivals[at].flatMap((there, from) => {
    if (!there || !from) return [];
    const player = there.clone();
    player.tick();
    const {page} = player.app;
    player.talk ? player.course.fromEnd = false : 0;
    const now = player.app.state(), way = player.trail.before(player.course.at, now);
    assert.ok(way, chapter.key + '/' + chapter.steps[from].id);
    player.goBackTo(way);
    player.tick();
    assert.ok(player.course.at < from);
    return player.rounds?.length ? [`${chapter.steps[from].id} (${page}) > ${player.course.step.id}`] : [];
  }));
  if (process.env.SHOW) again.forEach((list, at) => console.log('round', at + 1, list.join('; ')));
  // (nobody who builds is sent back to the first card by one press)
  assert.deepEqual(again.flat().filter(it => !it.includes('(table)')), []);
});

/** What somebody may have made of a step before he gives up. */
const messes = {
  'nothing yet': () => {},
  'an empty rule, and one of his own': game => { game.rules.push({description: '', triggers: [], actions: []}, {description: 'Mine', triggers: [{id: 0, parameters: []}], actions: [{id: 7, parameters: []}]}); },
  'a rule half made': game => { game.rules.push({description: 'My rule', triggers: [{id: 8, parameters: [{id: 13, value: 'cards(7)'}]}], actions: [{id: null, parameters: []}, {rule: {description: '', triggers: [], actions: []}}]}); },
  'more in the last rule': (game, rule) => { rule?.actions.push({id: 2, parameters: [{id: 1, value: '4'}]}, {id: null, parameters: []}); },
  'a copy of the last part': (game, rule) => { if (rule?.actions.length) rule.actions.push(copy(rule.actions.at(-1))); },
  'a copy of the first rule': game => { if (game.rules.length) game.rules.splice(1, 0, copy(game.rules[0])); },
  'variables': game => { if (game.modules.length) game.variables.push({id: 7, name: 'Variable', type: 0, scope: 0, initialValue: '5', visibility: {audiences: [0], playerIds: [], teamIds: []}}, {id: 9, name: 'round', type: 0, scope: 1, initialValue: ''}); },
  'lines': game => { if (linesOf(game).length) game.permissions.entries.push(copy(linesOf(game)[0]), {effect: 1, playerIds: [], teamIds: [], cells: [], direction: 0, when: '', description: 'Mine', visibilities: [1]}); },
  'cells without a colour': game => { for (const cell of [HAND, HIS_HAND]) delete game.grid[cell]; }, // (the builder drops a cell that says nothing)
  'buttons': game => { if (game.manualTriggers.length) game.manualTriggers.push({...copy(game.manualTriggers[0]), id: -8, visibleTo: []}, {...copy(game.manualTriggers[0]), id: -9}); },
};

LESSONS.forEach((chapter, at) => test(`chapter ${at + 1}: "Do it for me" makes what Sam calls right, whatever is there, and the chapter goes on`, () => {
  const steps = chapter.steps.filter((step, i) => arrivals[at][i]).filter(step => step.task || step.done && !['any', 'table', 'lobby', 'checks'].includes(step.on) && !(step.on === 'builder' && !step.task));
  for (const step of steps) {
    const i = chapter.steps.indexOf(step), works = `${chapter.key}/${step.id}` in WORK;
    assert.ok(works, `${step.id} has no work`);
    for (const [mess, make] of Object.entries(messes)) {
      const what = `${step.id}, ${mess}`, player = arrivals[at][i].clone(), {app} = player;
      app.goTo(step.on === 'builder' ? 'rules' : step.on);
      if (step.in && !step.opens && app.variant !== step.in) app.openWay(step.in); // (he opens that one first)
      const before = copy(app.game);
      player.tick();
      const draft = copy(app.game);
      make(draft, step.task?.goesOn?.(draft) ?? draft.rules.at(-1));
      // (a rule he finished before is his: only what he does now can be a mess)
      if (['more in the last rule', 'a copy of the last part'].includes(mess) && !step.task?.goesOn || mess === 'lines' && step.on !== 'permissions' || mess === 'cells without a colour' && (step.on !== 'board' || step.task?.cells)) continue;
      const game = doIt(chapter.key, step, draft, app.end()), now = {...app.state(), game, draft: game, edited: false};
      if (step.unapplied) continue;
      assert.deepEqual(step.task?.check(now) ?? [], [], what);
      assert.ok(step.task ? step.task.name?.has(game) ?? true : step.done(now, now), what);
      assert.deepEqual(doIt(chapter.key, step, game, app.end()), game, what + ': a second time changes nothing');
      for (const check of wanted(LESSONS, chapter, i)) assert.ok(check(now, now), what + ': something is gone');
      const goesOn = step.task?.goesOn?.(before);
      // (chapter 12 makes one rule out of two, and writes in the one about the points; chapter 14 writes in that one, and in the one about the winner)
      const sisters = chapter.key === 'sister' ? {shared: [1, 2], points: [4], rest: [4]}[step.id] ?? [] : chapter.key === 'deals' && step.id === 'rules-go' ? [1, 2] : chapter.key === 'power' ? {points: [4], more: [7]}[step.id] ?? [] : [];
      for (const rule of before.rules) if (rule !== goesOn && !sisters.includes(rule.id) && !(['fix', 'fix-four'].includes(step.id) && rule === before.rules[0]) && !(step.id === 'named' && rule === before.rules[ruleOf(before, SAM)]) && !(step.id === 'moves' && rule.actions[0].id === 2) && !(step.id === 'mix' && rule.actions.every(a => a.id === 3))) assert.ok(game.rules.some(it => JSON.stringify(it) === JSON.stringify(rule)), what + ': another rule changed');
      // ... and it goes on from there
      [app.game, app.draft] = [game, null];
      if (step.opens) {
        app.ways[step.opens] = copy(game);
        app.openWay(step.opens);
      }
      player.course.answered = true;
      const problem = player.toTheEnd(numbers(i));
      assert.equal(problem, null, problem && caught(player, what, problem));
      assert.ok(player.over);
    }
  }
}));

test('while the player repairs his own button, Sam keeps him off the other one', () => {
  const at = LESSONS.findIndex(chapter => chapter.key === 'cheating'), step = LESSONS[at].steps.find(it => it.id === 'usable');
  const {app} = arrivals[at][LESSONS[at].steps.indexOf(step)], buttons = app.game.manualTriggers;
  assert.equal(step.handsOff.thing(app.state()), 'button:' + buttons.indexOf(buttonOf(app.game, SAM)));
  assert.notEqual(step.handsOff.thing(app.state()), 'button:' + buttons.indexOf(buttonOf(app.game, ME)));
  assert.ok(step.handsOff.say);
});

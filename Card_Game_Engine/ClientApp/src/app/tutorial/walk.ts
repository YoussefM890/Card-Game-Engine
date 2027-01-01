import {ALWAYS, BAR, BUILDER, cardAround, placeName, placeOf, TABLE} from '../shared/places/places';
import {Aside, Chapter, Check, Choice, Fill, Finding, Idea, Light, ME, MIA, Mood, SAM, State, Step} from './chapter';
import {COMMON} from './sam-says';

/**
 * What the runner finds out about a place on the page: null when it isn't there. `name`: what the control reads. `open`: the card or the
 * part of a page that it opens is open, or the list or the board that hangs open now is its own.
 */
export type Look = (ref: string) => { pressed: boolean, disabled: boolean, name?: string, open?: boolean } | null;

/** What Sam offers to do when something is in the way: he puts the game back as it was, or a dialog away that lies on the place. */
export type WayBack = { kind: 'game' | 'dialog', label: string };

/** How far the player is within a step. */
export interface Along {
  /** Something an earlier step made is gone. */
  broken?: boolean;
  /** The player was through this step before: what is only told is left out, what has to be done again gets a short line. */
  again?: boolean;
  /** The question was answered right; of a task: Sam checked it, and all was right. */
  answered?: boolean;
  /** The player was at the step's place before; how often he left it again. */
  wandered?: boolean;
  strayed?: number;
  /** Sam should press his button, and it doesn't work. */
  helpless?: boolean;
  /** How many of the step's lines were told. */
  told?: number;
  /** What the player asked Sam last about the task, and what he found; how often he asked, and whether for the same hint again. */
  asked?: { how: 'check' | 'hint', key: string, times?: number, again?: boolean } | null;
  /** The idea he got last. */
  idea?: Idea | null;
}

/** A line of the task as the strip shows it: right, wrong, or not looked at yet. */
export interface TaskLine {
  word: string;
  say: string;
  ok: boolean | null;
}

/** What is shown now. */
export interface Shown {
  say: string;
  mood: Mood;
  /** The places that are lit, and whether they are to press or to look at. */
  lit: readonly string[];
  toPress: boolean;
  /** What he calls them, if not by their own names. */
  called?: string;
  /** Sam's own buttons. */
  next: string | null;
  fill: Fill | null;
  choices: readonly Choice[];
  /** What the player makes here, with "Check my work" and "Give me a hint". */
  task: readonly TaskLine[] | null;
  asksLink: boolean;
  /** Sam has ideas here. */
  ideas: boolean;
  back: WayBack | null;
  /** Sam is caught at something. */
  caught?: boolean;
}

const atTable = (step: Step) => step.on === 'table' || step.on === 'lobby';
/** The variant the step is about, and the one that is open there now. */
const wayOf = (step: Step) => step.in ?? '';
export const inItsWay = (step: Step, now: State) => step.on === 'any' && !step.in || (atTable(step) ? now.table.variant : now.variant) === wayOf(step);
/** The builder shows the variant this step is about, so what was made there can be looked at. (Of another one nobody knows whether all is there.) */
export const showsWay = (step: Step, now: State) => now.variant === wayOf(step);
/** A game that runs in another way is over for this step: which one we play is picked before a game starts. */
const isOld = (step: Step, now: State) => now.table.old || now.table.started && !inItsWay(step, now);
const isOnPage = (step: Step, now: State) => step.on === 'any' || (atTable(step) ? now.page === 'table' && !isOld(step, now) : step.on === 'builder' ? now.page !== 'table' : step.on === now.page);

/** A builder step's own page is open, in its own variant, or it happens anywhere. */
export const isHere = (step: Step, now: State) => isOnPage(step, now) && inItsWay(step, now);

/** The game after Sam's trick (Step.trick), or null: it isn't its time, or what he plays with isn't there. */
export function tricked(step: Step, now: State, before: State, {broken, again}: Along): any {
  if (!step.trick || broken || again || !isHere(step, now) || !step.trick.when(now, before)) return null;
  const game = structuredClone(now.game);
  step.trick.does(game);
  return game;
}

const withEdits = (now: State): State => ({...now, game: now.draft});

/** What a click at Sam writes. */
export const fieldsOf = ({fields}: Fill, now: State) => typeof fields === 'function' ? fields(now) : fields;

/** What it shows was repaired before he came to it (Step.mended). */
export const isMended = (step: Step, now: State, before: State) => !!step.mended?.when(now, before);

/** The step's work is done: the applied game is as it should be, or the table is. Whoever has done it is done, also when Sam still had a line to tell. */
export function isDone(step: Step, now: State, before: State, {answered = false, told = 0, again = false}: Along = {}): boolean {
  if (isMended(step, now, before)) return true;
  if (again && !step.redo && (step.on === 'any' || atTable(step) || !step.done && !step.task)) return true;
  // (what is made in a variant can only be looked at while it is open; on a second way through, `wanted` sees to it)
  if (!atTable(step) && !step.opens && !inItsWay(step, now)) return again;
  if ((step.choices || step.task) && !answered && !again) return false;
  if (step.next) return false;
  if (!step.done && !step.task) return told >= (step.tells?.length ?? 0); // (it was only the talk)
  if (step.task) return !step.task.check({...now, draft: now.game}).length && (step.task.name?.has(now.game) ?? true);
  if (!atTable(step)) return step.done!(step.unapplied ? withEdits(now) : now, before);
  if (!isHere(step, now) || step.on === 'table' && !now.table.started) return false;
  return (step.on === 'lobby' || step.seat === null || now.table.seat === (step.seat ?? ME)) && step.done!(now, before);
}

/** What the steps before this one made in the game and is still wanted: what earlier chapters made too. */
export function wanted(chapters: readonly Chapter[], chapter: Chapter, at: number): Check[] {
  const now = chapters.indexOf(chapter);
  const reached = (key: string, id: string): boolean => {
    const which = chapters.findIndex(one => one.key === key);
    return which < now || which === now && chapter.steps.findIndex(step => step.id === id) <= at;
  };
  return chapters.slice(0, now + 1).flatMap(one => one.steps.slice(0, one === chapter ? at : undefined).filter(step => {
    if (!(step.keeps ?? step.done) || step.redo || step.unapplied || step.on === 'any' || atTable(step)) return false;
    if (!step.until) return true;
    const [key, id] = step.until.includes('/') ? step.until.split('/') : [one.key, step.until];
    return !reached(key, id);
  }).map((step): Check => {
    const keeps = (step.keeps ?? step.done)!;
    return step.opens ? keeps : (now, before) => !inItsWay(step, now) || keeps(now, before);
  }));
}

/** The step in which Sam broke something on purpose that isn't repaired yet (Step.trick.until). */
export const hiding = (chapter: Chapter, at: number): Step | null => chapter.steps.slice(0, at + 1)
  .find(step => step.trick?.until && chapter.steps.findIndex(one => one.id === step.trick!.until) >= at) ?? null;

/** Something the steps before this one made is gone. `whole`: the game as it was before Sam broke it: nobody misses what he took. */
export function isBroken(chapters: readonly Chapter[], chapter: Chapter, at: number, now: State, whole?: any): boolean {
  const missed = wanted(chapters, chapter, at).filter(check => !check(now, now)), his = missed.length && whole ? hiding(chapter, at) : null;
  if (!his || !showsWay(his, now)) return missed.length > 0;
  const game = structuredClone(whole);
  his.trick!.does(game);
  const then = {...now, game, draft: game};
  return missed.some(check => check(then, then));
}

/** The step to go back to: what it made may go, and is gone. `letGo`: steps that can't be done, so nobody goes back to them. */
export function toRedo(chapter: Chapter, at: number, now: State, letGo?: ReadonlySet<string>): number | null {
  const over = (step: Step) => step.redo !== 'end' && chapter.steps.findIndex(one => one.id === step.redo) <= at;
  const back = chapter.steps.slice(0, at).findIndex(step => step.redo && !over(step) && !letGo?.has(step.id)
    && !(atTable(step) && now.table.old && !atTable(chapter.steps[at])) // (the table is looked at when it is needed again)
    && (atTable(step) || inItsWay(step, now)) // (and what was made in a variant while that one is open)
    && !isMended(step, now, now) && !step.done!(step.unapplied ? withEdits(now) : now, now));
  return back < 0 ? null : back;
}

/** All a step hands out, on the way too. */
export const givesOf = (step: Step): string[] => [...step.gives ?? [], ...(step.later ?? []).flatMap(it => it.gives)];

/** Everything handed out up to here: by the chapters before, and by the steps of this one before `at`. */
export function givenAt(chapters: readonly Chapter[], key: string, at: number, fromStart: readonly string[]): Set<string> {
  const which = chapters.findIndex(chapter => chapter.key === key);
  const steps = [...chapters.slice(0, which).flatMap(chapter => chapter.steps), ...chapters[which]?.steps.slice(0, at) ?? []];
  return new Set([...fromStart, ...steps.flatMap(givesOf)]);
}

const RANKS = ['A', '2', '3', '4', '5', '6', '7', '8', '9', '10', 'J', 'Q', 'K'], SUITS = '♥♦♣♠';
/** "10♦", as the server wants it. */
export const asCard = (card: string) => ({value: RANKS.indexOf(card.slice(0, -1)) + 1, suit: SUITS.indexOf(card.at(-1)!) + 1});

/** The cards that lie on top of the deck in this step (Step.deck), round by round, as the server wants them. */
export function deckAt(chapter: Chapter, at: number): { value: number, suit: number }[][] {
  const said = chapter.steps.slice(0, at + 1).filter(step => step.deck).at(-1)?.deck ?? [];
  return said.map(round => round.split(' ').map(asCard));
}

/** Of what a step hands out, what can be there already: the page of the menu before that page is open, a field only on its page. */
export function givenNow(step: Step, now: State): string[] {
  return (step.gives ?? []).filter(ref => {
    if (ref.startsWith(WORD)) return isHere(step, now);
    const page = placeOf(ref)?.page ?? 'rules'; // (a piece of the lists)
    if (page === BAR) return true;
    // (what stands above every page comes on the step's own page; the menu shows the way to it)
    if (page === BUILDER) return now.page === 'table' ? step.on === now.page : ref.startsWith('menu:') || atTable(step) || step.on === 'any' || step.on === 'builder' || step.on === now.page;
    return page === TABLE ? isOnPage(step, now) : page === now.page;
  });
}

/** A word that formulas are made of, for the list under a formula box: "word:cards" (shared/services/formula-complete.service.ts). */
export const WORD = 'word:';

/** It needs nobody to hand it out. */
export const isAlways = (ref: string) => placeOf(ref)?.whole === ALWAYS;

/** The card that has to be opened first, before this place can be seen: it is there, and closed. */
export const closedCard = (ref: string, look: Look): string | null => {
  const card = look(ref) ? null : cardAround(ref), is = card ? look(card) : null;
  return is && !is.open ? card : null;
};

/** The light whose turn it is. `opens`: what it is about stands in a card that is closed, so the card is lit first, and he says so. */
const lightOf = (lights: readonly Light[] | undefined, now: State, before: State, look: Look): { light: Light, at: readonly string[], opens?: string } | null => {
  for (const light of lights ?? []) {
    if (light.when && !light.when(now, before)) continue;
    const place = typeof light.at === 'function' ? light.at(now) : light.at;
    const at = typeof place === 'string' ? [place] : place;
    if (light.of && !look(typeof light.of === 'function' ? light.of(now) : light.of)?.open) continue;
    const card = light.look || at.some(ref => look(ref)) ? undefined : at.map(ref => closedCard(ref, look)).find(it => it);
    if (light.there && !card && !at.some(ref => look(ref))) continue;
    if (light.unless && look(light.unless)) continue;
    // (greyed out for the moment: the cards still move)
    if (!light.look && at.length && at.every(ref => look(ref)?.disabled)) continue;
    if (light.hold && at.every(ref => look(ref)?.pressed)) continue;
    if (light.once && at.every(ref => now.pressed(ref))) continue;
    if (card) return {light: {at: card}, at: [card], opens: COMMON.openFirst.replace('{card}', () => look(card)!.name || placeName(card, null))};
    return {light, at};
  }
  return null;
};

/** As long as somebody needs to read it who still learns English (ms). */
export const readingTime = (text: string) => 700 + 300 * text.split(/\s+/).filter(word => /\w/.test(word)).length;

/** What works on the page now. */
export interface Rights {
  /** These places, wherever they are. */
  places: readonly string[];
  /** The whole open page, but for what is finished: the player builds something on it. */
  page: boolean;
}

/** The lights that have their turn, now or right after: all that can be pressed on the way through them. */
function onTheWay(lights: readonly Light[] | undefined, now: State, before: State, look: Look): string[] {
  const places: string[] = [];
  for (const light of lights ?? []) {
    if (light.when && !light.when(now, before)) continue;
    const at = typeof light.at === 'function' ? light.at(now) : light.at, some = typeof at === 'string' ? [at] : at;
    if (!light.look) places.push(...some, ...some.map(cardAround).filter(ref => !!ref) as string[]);
    if (light.hold && !some.every(ref => look(ref)?.pressed)) break; // (first the tool, then the cell)
  }
  return places;
}

/** What works whatever the step is, and also while the last step is still looked at: once a game is over, another one can begin. */
export const alwaysNow = (now: State): string[] => now.page === 'table' && now.table.ended ? ['table.again', 'table.result'] : [];

/** Only what the step needs works (guard.ts asks at every click). */
export function rightsOf(step: Step, now: State, before: State, look: Look, along: Along, shown: Shown): Rights {
  const places = [...alwaysNow(now), ...shown.toPress ? shown.lit : []], works = typeof step.works === 'function' ? step.works(now) : step.works ?? [];
  // (the panels can be tried out while he still speaks of them)
  if (step.arranges && isHere(step, now)) places.push(...works);
  // (while Sam tells what is on a page, nobody builds on it yet; the one thing a step asks for can be done at once)
  const tell = step.tells?.[along.told ?? 0];
  if (along.broken || !isHere(step, now) || along.helpless || !step.done && tell && !tell.tries) return {places, page: false};
  const asking = shown.choices.length > 0, building = !!step.task && !along.answered;
  if (!asking) {
    for (const aside of step.asides ?? []) if (aside.when(now, before)) places.push(...onTheWay(aside.light, now, before, look));
    places.push(...onTheWay(step.light, now, before, look), ...works);
    // (what a hint would show him works before he asks for it)
    if (building) places.push(...step.task!.check(now).flatMap(it => onTheWay(it.light, now, before, look)));
    if (now.edited && !atTable(step)) places.push('builder.apply', 'builder.discard');
  }
  return {places, page: building};
}

/** Sent back for the second time in a step: he wasn't understood, so now he says plainly what to press, there and here. */
function plainly(way: string, step: Step, now: State, before: State, look: Look, {told = 0, answered}: Along): string {
  const light = lightOf(step.light, now, before, look);
  const then = told < (step.tells?.length ?? 0) ? COMMON.next : step.task ? COMMON.hint : step.fill ? step.fill.label : light && !light.light.look ? placeName(light.at[0], null) : step.next;
  return [COMMON.plain.replace('{way}', () => look(way)?.name || placeName(way, null)),
    step.choices && !answered ? COMMON.plainAnswer : then ? COMMON.plainThen.replace('{then}', () => then) : ''].filter(Boolean).join(' ');
}

/** "High Card", "Boom!": what the player reads on the button. */
const nameOfWay = (game: any, id: string): string => id ? game.variants?.find((it: any) => it.id === id)?.name ?? '' : game.baseName || 'The game';

/**
 * What to show in this step, from what the app shows and holds. Something is always lit: the place to press, or a button of
 * Sam's. (Only a task leaves the player alone until he asks for a check or a hint.) Whoever is somewhere else is shown the way:
 * first the page, then the place on it.
 */
export function walk(step: Step, now: State, before: State, look: Look, along: Along = {}): Shown {
  const {broken, answered, wandered, told = 0, again} = along;
  const shown: Shown = {
    say: (again && step.again || step.say) ?? '', mood: step.mood ?? 'smile', lit: [], toPress: true, next: null, fill: null, choices: [], task: null, asksLink: false, ideas: false, back: null,
  };
  const lit = (at: string, say?: string): Shown => ({...shown, lit: [at], say: say ?? shown.say});
  const wayTo = (at: string, say: string) => lit(at, (along.strayed ?? 0) > 1 ? plainly(at, step, now, before, look, along) : say);

  if (broken) return {...shown, say: COMMON.broken, mood: 'wow', back: {kind: 'game', label: COMMON.putBack}};

  // The way to the step's place
  const other = () => step.elsewhere ?? COMMON.otherWay.replace('{way}', () => nameOfWay(now.game, wayOf(step)));
  if (atTable(step)) {
    if (now.page !== 'table') {
      if (now.edited) return lit('builder.apply', COMMON.applyFirst);
      return isOld(step, now) ? lit('builder.save', wandered || again ? COMMON.newTable : step.go ?? COMMON.save) : wayTo('bar.play', COMMON.toTable);
    }
    if (isOld(step, now)) return lit('bar.build', now.table.old ? COMMON.oldTable : COMMON.otherTable);
    if (!inItsWay(step, now)) return lit('lobby.variant:' + (wayOf(step) || 'game'), other());
    // (he still sits on Sam's chair, or only looks on: his own first, a game begins only when everybody sits)
    if (step.on === 'lobby' && !now.table.started && now.table.seat !== null && now.table.seat !== ME) return lit('lobby.sit:' + ME, COMMON.myChair);
    if (step.on === 'lobby' && now.table.started && now.table.seat !== ME && look('table.play-as')) return lit('table.play-as', COMMON.wrongChair);
    if (step.on === 'table') {
      if (!now.table.started) return lit(look('lobby.start-anyway') ? 'lobby.start-anyway' : 'table.start', COMMON.startFirst);
      if (step.seat !== null && now.table.seat !== (step.seat ?? ME)) {
        return lit('table.play-as', step.seat === undefined || step.seat === ME ? COMMON.wrongChair : COMMON.hisChair);
      }
    }
  } else if (!isOnPage(step, now)) {
    const way = now.page === 'table' ? 'bar.build' : 'menu:' + step.on;
    return wayTo(way, wandered ? COMMON.wandered : again ? COMMON.nextPage : now.page === 'table' ? step.go ?? COMMON.toBuilder : step.way ?? step.go ?? COMMON.nextPage);
  }

  // (the page is the right one, but it shows another way to play)
  if (!atTable(step) && !inItsWay(step, now)) return now.page === 'table' ? lit('bar.build', COMMON.toBuilder) : now.edited ? lit('builder.apply', COMMON.applyFirst) : lit('variants.open:' + (wayOf(step) || 'game'), other());

  // (once the game is over nobody needs his button)
  if (along.helpless && !now.table.ended) return {...shown, say: COMMON.helpless, mood: 'sad', next: COMMON.go};
  if (told < (step.tells?.length ?? 0)) {
    const tell = step.tells![told];
    return {...shown, say: tell.or?.when(now, before) ? tell.or.say : tell.say, mood: tell.mood ?? shown.mood, lit: [typeof tell.at === 'string' ? tell.at : tell.at(now)], toPress: false, next: COMMON.next};
  }
  if (step.task) return taskOf(step, now, before, look, along, shown);

  // Everything is as it should be on the page: only Apply is missing
  if (now.edited && step.done && !step.unapplied && (!step.choices || answered) && step.done(withEdits(now), before))
    return lit('builder.apply', step.apply ?? COMMON.apply);

  const aside: Aside | undefined = step.asides?.find(a => a.when(now, before));
  if (aside) Object.assign(shown, {say: aside.say, mood: aside.mood ?? shown.mood});
  else if (step.caught) shown.caught = true;
  const found = lightOf(aside?.light, now, before, look) ?? lightOf(step.light, now, before, look);
  const asking = !!step.choices && !answered;
  if (step.ideas) {
    const {idea} = along, way = idea && (now.page === 'table' ? 'bar.build' : idea.at), there = !idea || now.pressed(idea.at) || idea.at === 'menu:' + now.page;
    return {...shown, say: idea?.say ?? shown.say, mood: idea ? 'think' : shown.mood, lit: there ? [] : [way!], ideas: true, next: step.next ?? null};
  }
  const until = step.fill?.until ? look(step.fill.until) : null;
  let fill = step.fill && !step.choices && !aside?.light && (!step.fill.when || step.fill.when(now, before)) && (!until || until.disabled) ? step.fill : null;
  const [first] = fill ? fieldsOf(fill, now) : [];
  if (fill?.without && first && !look('type' in first ? first.type : first.pick)) return lit(fill.without);
  return {
    ...shown,
    say: found?.opens ? `${shown.say} ${found.opens}` : found?.light.say ?? fill?.say ?? shown.say,
    lit: found?.at ?? [],
    called: found?.light.name,
    // What Sam's own button does is his to light: the place is then shown, not pressed
    toPress: !found?.light.look && !fill && !asking,
    next: step.next && !asking ? step.next : null,
    fill,
    choices: asking ? step.choices! : [],
    asksLink: !!step.asksLink && now.pressed('bar.invite'),
  };
}

/** The player builds, Sam only says what it should do, until he is asked. */
function taskOf(step: Step, now: State, before: State, look: Look, {answered, asked}: Along, shown: Shown): Shown {
  const task = step.task!, open: Finding[] = answered ? [] : task.check(now);
  const line = (at: number) => answered ? true : asked?.how === 'check' ? !open.some(finding => finding.line === at) : null;
  shown.task = task.lines.map((it, at) => ({...it, ok: line(at)}));
  if (answered) {
    if (task.name && !task.name.has(now.draft)) return {...shown, say: `${task.good} ${typeof task.name.ask === 'string' ? task.name.ask : task.name.ask(now.draft)}`, mood: 'laugh', choices: task.name.choices};
    return now.edited ? {...shown, lit: ['builder.apply'], say: step.apply ?? COMMON.apply} : {...shown, say: task.good, mood: 'laugh'};
  }
  const note = task.notes?.find(it => it.when(now, before)), there = note && lightOf(note.light, now, before, look);
  if (note) return {...shown, say: there?.opens ? `${note.say} ${there.opens}` : note.say, mood: note.mood ?? shown.mood, lit: there?.at ?? [], toPress: !there?.light.look};
  if (!asked) return shown;
  // Mended what Sam spoke of: on with the next, by himself or with another hint
  if (open[0]?.key !== asked.key) return {...shown, say: open.length ? COMMON.better[(asked.times ?? 0) % COMMON.better.length] : COMMON.checkAgain, mood: 'laugh', task: shown.task.map(it => ({...it, ok: null}))};
  const found = lightOf(open[0].light, now, before, look), hint = asked.again && open[0].more || open[0].hint, opens = found?.opens;
  return {...shown, say: opens ? asked.how === 'check' ? `${open[0].say} ${opens}` : opens : asked.how === 'check' ? open[0].say : asked.again && found?.light.more || (found?.light.say ?? hint), mood: asked.how === 'check' ? 'think' : 'smile', lit: found?.at ?? [], toPress: !found?.light.look};
}

/** Sam's words with what is on the table in them. */
export function inWords(text: string, now: State, cells: { mine: number, his: number }): string {
  const card = (cell: number) => {
    const name = now.table.top(cell)?.name ?? '';
    return name.replace(/ of .*/, '') || '?';
  };
  const oneOf = (name: string) => (/^(Ace|8)$/.test(name) ? 'an ' : 'a ') + name;
  const words: Record<string, () => string> = {
    name: () => now.player || COMMON.friend, mine: () => card(cells.mine), his: () => card(cells.his),
    'a-mine': () => oneOf(card(cells.mine)), 'a-his': () => oneOf(card(cells.his)),
    round: () => String(now.table.value('Round')), score: () => String(now.table.value('Score', ME)),
    game: () => String(now.game.name ?? ''),
    'his-score': () => String(now.table.value('Score', SAM)), 'her-score': () => String(now.table.value('Score', MIA)),
  };
  return text.replace(/\{([\w-]+)\}/g, (whole, word) => words[word]?.() ?? whole).replace(/\b1 points\b/g, '1 point');
}

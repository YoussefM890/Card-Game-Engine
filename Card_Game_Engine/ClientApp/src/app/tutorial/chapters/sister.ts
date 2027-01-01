import {Chapter, Finding, ME, MIA, SAM, State, Step} from '../chapter';
import {AGAIN, NAMING, POINTS_SAY, RULE_SAYS, SISTER as SAYS} from '../sam-says';
import {begins, SHUFFLE_RULE} from './cheating';
import {PLACING, roundOf, scoreOf, wins} from './first-to-three';
import {Case, wrongIn} from './formula';
import {
  bothSit, buttonFor, buttonOf, buttons, DECK, EMPTY, herCard, HERS, HIS, hisCard, isUnused, list, lookAt, MINE, myCard, perspective, PLACE_OF, playButton, seenBy, started,
} from './high-card';
import {newWay} from './luck';
import {checkVariable, isVariable, isVariableRight, named, POINTS_RULE, ROUND, SCORE, variableBox, variableOf, variables, VariableWish} from './points';
import {isShuffle, pickIn} from './rule-check';
import {Asks, checkRule, InnerWish, RuleWish, ruleWith, SettingWish, StepWish, Words} from './wishes';

/** The variant for three. */
export const TRIO = {id: 'three-players', name: 'Three players'};
const inTrio = {in: TRIO.id};
const ALL = [ME, SAM, MIA] as const, CELLS = ALL.map(player => PLACE_OF[player]), LEFT = 3;
const number = (player: number) => 'Player ' + -player;

const words = (says: Words, wrong: { why: { word: string } } | object, more?: string): Words =>
  ({...says, say: says.say.replace('{word}', () => 'why' in wrong ? wrong.why.word : ''), ...more ? {more} : {}});

// ---- The Place of each player

export const PLACE: VariableWish = {name: 'Place', scope: 1, start: 0};
const isHidden = (variable: any) => !!variable?.visibility && !list(variable.visibility.audiences).length && !list(variable.visibility.playerIds).length;

/** What isn't right yet with the variable: nobody needs to see it, either. */
function checkPlace(now: State): Finding[] {
  const found = checkVariable(now, PLACE, [SCORE, ROUND]), says = SAYS.where, known = [SCORE, ROUND].map(({name}) => variableOf(now.draft, name));
  const it = variableOf(now.draft, PLACE.name) ?? variables(now.draft).filter(v => !known.includes(v)).at(-1);
  if (!it) return [...found, {...found[0], key: 'none-seen', line: 3, light: []}];
  const everyone = !it.visibility || list(it.visibility.audiences).includes(0);
  return isHidden(it) ? found : [...found, {
    key: everyone ? 'seen' : 'some', line: 3, ...(everyone ? says.seen : says.some),
    light: pickIn(variableBox(it, 'seen-by'), ...everyone ? ['Everyone'] : []),
  }];
}

const SET = 6, ADD = 7, MOVE = 2, SHUFFLE = 3, PAUSE = 11, END = 12, CONDITION = 8, TO = [2, 8], FROM = [1, 7], PLAYERS = 10;

/** Set Variable: this player's Place is his cell. */
const puts = (player: number): StepWish => ({
  key: 'place' + player, id: SET, option: 'Set Variable', missing: SAYS.places.missing[player], copies: player === ME ? undefined : 'place' + ME, instead: {7: SAYS.places.adds},
  settings: [
    {...isVariable(12, PLACE.name), missing: SAYS.places.noVariable},
    {
      ids: [PLAYERS], option: 'For players', missing: SAYS.places.noPlayers,
      wrong: value => value === String(player) ? null : SAYS.places[!value ? 'everybody' : !value.split(',').map(it => it.trim()).includes(String(player)) ? 'other' : 'several'][player],
      // (first the one he needs, then those too many go)
      pick: value => {
        const picked = value.split(',').map(it => it.trim()).filter(Boolean);
        return number(picked.includes(String(player)) ? Number(picked.find(it => it !== String(player)) ?? player) : player);
      },
    },
    {ids: [9], option: 'Value', comes: true, missing: SAYS.places.value[player], wrong: value => value === String(PLACE_OF[player]) ? null : SAYS.places.value[player]},
  ],
});
const PLACES: Asks = {when: 0, ...Object.fromEntries(ALL.map((player, i) => ['place' + player, i + 1]))};
export const PLACES_RULE: RuleWish = {
  // (what the other rules do: they move cards, or shuffle them, or end the game)
  others: game => list(game.rules).filter(rule => isShuffle(rule) || list(rule.actions).some(step => step.id === MOVE || step.id === END)),
  when: {...SHUFFLE_RULE.when, other: SAYS.places.when}, does: ALL.map(puts),
};
const placesRule = (game: any) => ruleWith(game, PLACES_RULE, PLACES);

// ---- One rule and one button for everybody

/** "me.Place", however it is written. */
const isOwnPlace = (value: unknown) => /^me\s*\.\s*place$/i.test(String(value ?? '').trim());
const startedBy = (game: any, button: any): number => !button ? -1 : list(game.rules).findIndex(rule => list(rule.triggers).some(t => t.id === button.id));
/** The step of a rule that brings a card from the deck, and where its To Position stands (counted from 1). */
function moveOf(rule: any): { at: number, to: number, value: string } | null {
  const at = list(rule?.actions).findIndex(step => step.id === MOVE && list(step.parameters).some(p => FROM.includes(p.id) && String(p.value).trim() === String(DECK)));
  const settings = list(rule?.actions?.[at]?.parameters), to = settings.findIndex(p => TO.includes(p.id));
  return at < 0 ? null : {at, to: to + 1, value: String(settings[to]?.value ?? '').trim()};
}

/** The rule of the player's button. */
export const ownRule = (game: any): number => startedBy(game, buttonFor(game, ME));
/** (Also when half of it is gone.) */
const isPointsRule = (rule: any) => list(rule.triggers).some(t => t.id === CONDITION) && (ifOf(rule, ME) >= 0 || list(rule.actions).some(step => step.id === PAUSE));
/** A rule the game needs, in any state it goes through in this chapter. (Of those of one button, only the first.) */
export function isKnown(game: any, rule: any): boolean {
  return rule === list(game.rules)[ownRule(game)] || isShuffle(rule) || isPointsRule(rule) || rule === placesRule(game) || list(rule.actions).some(step => step.id === END);
}

/** What isn't right yet with the rule of the button: one for all of us, and no other. */
function checkShared({draft: game}: State): Finding[] {
  const says = SAYS.shared, mine = ownRule(game), move = moveOf(list(game.rules)[mine]), found: Finding[] = [];
  if (!move) found.push({key: 'gone', line: 0, ...says.gone, light: mine < 0 ? [{at: 'rules.add'}] : [{at: 'rules.add-do:/' + mine}]});
  else if (!isOwnPlace(move.value)) found.push({
    key: 'to:' + move.value, line: 0, ...(move.value === String(MINE) ? says.seven : move.value ? says.wrong : says.empty),
    light: [{at: move.to ? `rules.value:/${mine}/actions/${move.at}|${move.to}` : `rules.option:/${mine}/actions/${move.at}`}],
  });
  list(game.rules).forEach((rule, at) => {
    if (isKnown(game, rule)) return;
    const empty = !list(rule.triggers).length && !list(rule.actions).length;
    found.push({key: 'second:' + at, line: 1, ...(empty ? RULE_SAYS.emptyRule : moveOf(rule) ? says.his : RULE_SAYS.oneRule), light: [{at: 'rules.delete:' + at}]});
  });
  return found;
}
export const isShared = (game: any): boolean => isOwnPlace(moveOf(list(game.rules)[ownRule(game)])?.value);

/** Any of the three places with a card or without, for each who could press. */
const PRESSES: readonly (Case & { place: number })[] = CELLS.flatMap(place => [0, 1, 2].flatMap(mine => [0, 1, 2].flatMap(his => [0, 1, 2].map(hers => (
  {place, cards: {[MINE]: mine, [HIS]: his, [HERS]: hers, [DECK]: 52 - mine - his - hers}})))));

function usableMistake(text: string): Words & { key: string } | null {
  const says = SAYS.button.usable, asks = (is: (it: typeof PRESSES[number]) => boolean) => !wrongIn(text, PRESSES, is), on = (it: typeof PRESSES[number]) => it.cards![it.place];
  const wrong = wrongIn(text, PRESSES, it => on(it) === 0);
  if (!wrong) return null;
  const one = CELLS.find(cell => asks(it => it.cards![cell] === 0));
  const key = 'why' in wrong ? wrong.why.why : one !== undefined ? 'old' : asks(it => on(it) > 0) || asks(it => on(it) === 1) ? 'backwards' : 'wrong';
  return {key, ...words(says[key], one === undefined ? wrong : {why: {word: String(one)}}, says['more'].hint)};
}

/** Which button it is: the one that starts our rule. */
export function sharedButton(game: any): number {
  const all = buttons(game), starts = list(list(game.rules).find(rule => isOwnPlace(moveOf(rule)?.value))?.triggers).map(t => t.id);
  const at = all.findIndex(b => starts.includes(b.id));
  return at < 0 ? all.indexOf(buttonFor(game, ME)) : at;
}

/** What isn't right yet with the button for everybody. */
function checkButton({draft: game}: State): Finding[] {
  const all = buttons(game), at = sharedButton(game), it = all[at], says = SAYS.button, found: Finding[] = [];
  if (!it) return [{key: 'none', line: 0, ...says.who[ME], light: [{at: 'buttons.add'}]}];
  const who = list(it.visibleTo).map(Number), left = who.length ? ALL.filter(player => !who.includes(player)) : []; // (nobody picked: it is everybody's)
  if (left.length) found.push({key: 'who:' + left, line: 0, ...says.who[left[0]], light: pickIn('buttons.visible-to:' + at, number(left[0]))});
  const {key, ...wrong} = usableMistake(String(it.availableWhen ?? '')) ?? {key: ''};
  if (key) found.push({key: 'usable:' + key, line: 1, ...(wrong as Words), light: [{at: 'buttons.usable:' + at}]});
  all.forEach((other, i) => {
    if (i !== at) found.push({key: 'second:' + i, line: 2, ...(list(other.visibleTo).map(Number).includes(SAM) ? says.his : says.many), light: [{at: 'buttons.delete:' + i}]});
  });
  return found;
}

/** It works for all of us, and nobody has one of his own that would be in the way. */
const isButtonRight = (now: State): boolean => !ALL.some(player => buttonOf(now.game, player)) && checkButton({...now, draft: now.game}).every(({key}) => key.startsWith('second:'));

// ---- The point, for three

/** Every way the three places can be, and cards of any height on them. */
const LIE: readonly Case[] = [0, 1].flatMap(mine => [0, 1].flatMap(his => [0, 1].map(hers => ({cards: {[MINE]: mine, [HIS]: his, [HERS]: hers, [DECK]: 52 - mine - his - hers}}))));
const HEIGHTS: readonly (Case & { ranks: Record<number, number> })[] = [
  [9, 4, 2], [9, 2, 4], [4, 9, 2], [2, 9, 4], [4, 2, 9], [2, 4, 9], [14, 13, 1], [1, 14, 13], [13, 1, 14], [8, 8, 3], [8, 3, 8], [3, 8, 8], [5, 5, 5], [2, 7, 7], [7, 2, 2], [3, 2, 4], [3, 4, 2],
].map(([mine, his, hers]) => ({ranks: {[MINE]: mine, [HIS]: his, [HERS]: hers}}));

type Ranks = typeof HEIGHTS[number]['ranks'];
/** This cell's card is higher than each of the others. */
const beats = (cell: number, others: readonly number[]) => ({ranks}: { ranks: Ranks }) => others.every(other => ranks[cell] > ranks[other]);
const othersOf = (cell: number) => CELLS.filter(other => other !== cell);

const allThere: SettingWish['wrong'] = value => {
  const says = SAYS.points.when, asks = (is: (cards: Record<number, number>) => boolean) => wrongIn(value, LIE, it => is(it.cards!)), lies = (...cells: number[]) => (cards: Record<number, number>) => cells.every(cell => cards[cell] > 0);
  const wrong = asks(lies(...CELLS));
  if (!wrong) return null;
  const key = 'why' in wrong ? wrong.why.why : !asks(lies(MINE, HIS)) ? 'two' : CELLS.some(cell => !asks(lies(...othersOf(cell))) || !asks(lies(cell))) ? 'some' : !asks(cards => CELLS.some(cell => cards[cell] > 0)) ? 'or' : 'wrong';
  return words(says[key], wrong, says['more'].hint);
};
const highest = (cell: number): SettingWish['wrong'] => value => {
  const says = SAYS.points.higher, asks = (is: (it: { ranks: Ranks }) => boolean) => wrongIn(value, HEIGHTS, is), [first, second] = othersOf(cell), wrong = asks(beats(cell, [first, second]));
  if (!wrong) return null;
  const top = ({ranks}: { ranks: Ranks }) => Math.max(ranks[first], ranks[second]);
  const key = 'why' in wrong ? (/^(max|,)$/.test(wrong.why.word) ? 'brackets' : wrong.why.why) : !asks(beats(cell, [first])) ? 'two' : !asks(beats(cell, [second])) ? 'mia' : !asks(it => beats(cell, [first])(it) || beats(cell, [second])(it)) ? 'one'
    : !asks(it => it.ranks[cell] >= top(it)) ? 'same' : !asks(it => it.ranks[cell] < top(it)) ? 'lower' : 'wrong';
  return words(says[key], wrong, says['more'].hint);
};

const [IF_MINE, IF_HIS, WAITS, BACK_MINE, BACK_HIS, ...NEXT] = POINTS_RULE.does as readonly [InnerWish, InnerWish, StepWish, StepWish, StepWish, ...StepWish[]];
const asking = (wish: InnerWish, cell: number): InnerWish => ({...wish, when: {...wish.when, settings: [{...wish.when.settings[0], wrong: highest(cell)}]}});
const changed = (step: StepWish, key: string, ids: readonly number[], is: string): StepWish => ({
  ...step, key, settings: step.settings.map(it => it.ids.some(id => ids.includes(id)) ? {...it, pick: undefined, cell: undefined, wrong: value => value === is ? null : it.missing} : it),
});
/** All three cards are there: the highest one gets the point, and then they go back. */
export const TRIO_RULE: RuleWish = {
  others: game => list(game.rules).filter(rule => isKnown(game, rule) && !isPointsRule(rule)),
  when: {...POINTS_RULE.when, settings: [{...POINTS_RULE.when.settings[0], wrong: allThere}]},
  does: [
    asking(IF_MINE, MINE), asking(IF_HIS, HIS), {...asking(IF_HIS, HERS), key: 'hers', does: [changed(IF_HIS.does[0], 'point', [PLAYERS], String(MIA))]},
    WAITS, BACK_MINE, BACK_HIS, changed(BACK_HIS, 'back-hers', FROM, String(HERS)), ...NEXT,
  ],
  order: [
    ...POINTS_RULE.order!, ...['back-mine', 'back-his', 'back-hers'].map(then => ({first: 'hers', then, words: POINTS_SAY.order.points, pull: 'then' as const})),
    ...['mine', 'his', 'pause'].map(first => ({first, then: 'back-hers', words: POINTS_SAY.order.points, pull: 'then' as const})), {first: 'back-hers', then: 'mix', words: POINTS_SAY.order.mix, pull: 'then'},
  ],
};
const OURS: Asks = {when: 0, mine: 1, 'mine.point': 1};
const THREE: Asks = {...OURS, his: 0, 'his.point': 0, hers: 0, 'hers.point': 0, pause: 0, 'back-mine': 0, 'back-his': 0, 'back-hers': 0, mix: 0, round: 0};
/** The rule waits for three cards; and all of it is there. */
export const waitsForThree = (game: any): boolean => !!ruleWith(game, TRIO_RULE, OURS);
export const isForThree = (game: any): boolean => !!ruleWith(game, TRIO_RULE, THREE);

export const pointsAt = (game: any): number => list(game.rules).findIndex(isPointsRule);
/** The If that gives this player the point, by its place in the rule. */
export const ifOf = (rule: any, player: number): number =>
  list(rule?.actions).findIndex(step => list(step.rule?.actions).some(it => list(it.parameters).some(p => p.id === PLAYERS && String(p.value).trim() === String(player))));
/** The boxes the player writes in: the When of the rule, and the question of his If. */
function toWrite({draft: game}: State): string[] {
  const at = pointsAt(game), i = ifOf(list(game.rules)[at], ME);
  return at < 0 ? [] : [`rules.value:/${at}/triggers/0|1`, ...i < 0 ? [] : [`rules.value:/${at}/actions/${i}/rule/triggers/0|1`]];
}

const step = (id: number, ...settings: readonly (readonly [number, string | number])[]) => ({id, parameters: settings.map(([id, value]) => ({id, value: String(value)}))});
const back = (cell: number) => step(MOVE, [FROM[0], cell], [TO[0], DECK]);
/** What the player did for himself, Sam does for himself and for Mia: all of the rule behind the player's own If. */
export function doTheRest(game: any) {
  const rule = list(game.rules)[pointsAt(game)], mine = list(rule?.actions)[ifOf(rule, ME)], kept = (player: number) => list(rule?.actions)[ifOf(rule, player)]?.rule?.id;
  const score = variableOf(game, SCORE.name)?.id, round = variableOf(game, ROUND.name)?.id;
  if (!mine || !score || !round) return;
  const If = (player: number, cell: number, description: string) => {
    const [first, second] = othersOf(cell), id = kept(player);
    return {rule: {
      ...id ? {id} : {}, description, finishFirst: false, triggers: [step(CONDITION, [13, `cell(${cell}).top.rank > max(cell(${first}).top.rank, cell(${second}).top.rank)`])],
      actions: [step(ADD, [12, score], [PLAYERS, player])],
    }};
  };
  rule.actions = [
    mine, If(SAM, HIS, SAYS.rest.his), If(MIA, HERS, SAYS.rest.hers),
    step(PAUSE, [20, 2]), ...CELLS.map(back), step(SHUFFLE, [5, DECK]), step(ADD, [12, round]),
  ];
}

// ---- At the table

const allSit = (now: State) => bothSit(now) && (now.table.mia?.seat === MIA || now.table.seat === MIA);
const starts = (id: string, redo: string, says: { go: string, say: string }, deck: readonly string[]): Step => {
  const step = begins(id, redo, says, deck);
  return {
    ...step, ...inTrio, miaComes: true, done: now => started(now) && allSit(now), light: [step.light![0], {at: 'table.start', when: allSit}],
    // (the second time she is in the room already, and her chair is back at once)
    asides: [...step.asides!, {when: now => id === 'start' ? !allSit(now) : bothSit(now) && !now.table.mia, say: SAYS.coming}],
  };
};
const wentOn = (now: State) => roundOf(now) > 1 || ALL.some(player => scoreOf(now, player) > 0);
/** Everybody presses the same button: Sam after the player, and Mia after Sam. */
const ours = (now: State): number | null => buttonFor(now.game, SAM)?.id ?? null;
const samsTurn = (now: State) => now.table.ended || !myCard(now) || hisCard(now) ? null : ours(now), miasTurn = (now: State) => now.table.ended || !hisCard(now) || herCard(now) ? null : ours(now);
/** Sam says how a round went when the last card has landed. */
const LANDED = 1300;
const more = (player: number) => (now: State, before: State) => scoreOf(now, player) > scoreOf(before, player);

const wordsOf = (game: any) => String(list(game.variants).find(it => it.id === TRIO.id)?.description ?? '').trim();

/** Chapter 12, Sam brings his sister: three players, and one button and one rule for all of them. */
export const SISTER: Chapter = {
  key: 'sister',
  end: SAYS.end,
  parts: [{from: 'hello', name: SAYS.parts.chair}, {from: 'where', name: SAYS.parts.button}, {from: 'start', name: SAYS.parts.points}, {from: 'start-three', name: SAYS.parts.play}],
  steps: [
    {id: 'hello', on: 'any', talk: SAYS.hello},
    {id: 'add', on: 'players', go: SAYS.add.go, elsewhere: SAYS.add.elsewhere, ...newWay(TRIO, SAYS.add)},
    {
      id: 'chair', on: 'players', ...inTrio, say: SAYS.chair.say, apply: SAYS.chair.apply, done: now => list(now.game.players).length === 3 && perspective(now.game, MIA) === LEFT,
      light: [
        {at: 'list.option:Left', there: true, of: 'players.perspective:2', when: now => list(now.draft.players).length > 2, say: SAYS.chair.side},
        {at: 'players.perspective:2', when: now => list(now.draft.players).length > 2, say: SAYS.chair.side}, {at: 'players.add'},
      ],
      asides: [{when: now => list(now.draft.players).length > 3, say: SAYS.chair.many, mood: 'wow', light: [{at: 'players.remove'}]}],
    },
    {
      id: 'place', on: 'board', ...inTrio, go: SAYS.place.go, way: SAYS.place.go, say: SAYS.place.say, done: now => !isUnused(now.game, HERS) && seenBy(now.game, HERS) === 'everyone',
      light: [{at: 'board.tool:Not used', hold: true}, {at: 'board.cell:' + HERS, say: SAYS.place.cell}],
    },

    {
      id: 'where', on: 'variables', ...inTrio, go: SAYS.where.go, way: SAYS.where.go, talk: SAYS.where.talk, say: SAYS.where.say,
      task: {lines: SAYS.where.lines, good: SAYS.where.good, check: checkPlace, name: named(PLACE)},
      keeps: now => isVariableRight(now.game, PLACE) && isHidden(variableOf(now.game, PLACE.name)),
    },
    {
      id: 'places', on: 'rules', ...inTrio, go: SAYS.places.go, way: SAYS.places.go, say: SAYS.places.say,
      task: {
        lines: SAYS.places.lines, good: SAYS.places.good, check: now => checkRule(now, PLACES_RULE, PLACES),
        name: {
          ...NAMING, ask: SAYS.places.name, has: game => !!placesRule(game)?.description?.trim(),
          fields: now => [{type: `rules.name:/${list(now.draft.rules).indexOf(placesRule(now.draft))}`, text: SAYS.places.note}],
        },
      },
      keeps: now => !!placesRule(now.game),
    },
    {
      id: 'shared', on: 'rules', ...inTrio, talk: SAYS.shared.talk, gives: ['word:me', 'word:place'], say: SAYS.shared.say,
      works: now => checkShared(now).flatMap(({light}) => light.flatMap(({at}) => typeof at === 'string' ? [at] : [])).concat(boxOf(now)),
      task: {lines: SAYS.shared.lines, good: SAYS.shared.good, check: checkShared},
      keeps: now => isShared(now.game),
    },
    {
      id: 'button', on: 'buttons', ...inTrio, go: SAYS.button.go, way: SAYS.button.go, say: SAYS.button.say,
      works: ({draft}) => ['buttons.visible-to:', 'buttons.usable:'].map(box => box + sharedButton(draft)).concat(buttons(draft).flatMap((_, i) => i === sharedButton(draft) ? [] : ['buttons.delete:' + i])),
      task: {lines: SAYS.button.lines, good: SAYS.button.good, check: checkButton},
      keeps: isButtonRight,
    },

    starts('start', 'points', SAYS.start, ['9♥ 4♠ K♦']),
    {id: 'you', on: 'table', ...inTrio, redo: 'points', say: SAYS.you.say, again: AGAIN.you, done: now => myCard(now) || wentOn(now), light: [{at: playButton}], rest: 900},
    {id: 'sam', on: 'table', ...inTrio, redo: 'points', say: SAYS.sam, again: AGAIN.sam, mood: 'laugh', done: now => hisCard(now) || wentOn(now), samPlays: samsTurn, light: lookAt(HIS), rest: 2200},
    {id: 'hey', on: 'table', ...inTrio, say: SAYS.hey.say, next: SAYS.hey.next, mood: 'wow', light: lookAt(HERS), mended: {when: now => waitsForThree(now.game)}},
    {
      id: 'points', on: 'rules', ...inTrio, go: SAYS.points.go, way: SAYS.points.go, talk: SAYS.points.talk, gives: ['word:max'], say: SAYS.points.say, works: toWrite,
      task: {lines: SAYS.points.lines, good: SAYS.points.good, check: now => checkRule(now, TRIO_RULE, OURS)},
      keeps: now => waitsForThree(now.game),
    },
    {
      id: 'rest', on: 'rules', ...inTrio, say: SAYS.rest.say, done: now => isForThree(now.game), rest: 1200,
      fill: {label: SAYS.rest.fill, fields: [], makes: doTheRest}, light: [{at: now => 'rules.part:/' + pointsAt(now.game), look: true}],
    },
    {
      id: 'look', on: 'rules', ...inTrio, say: SAYS.look.say, next: SAYS.look.next, mood: 'laugh',
      light: [{at: ({game}) => ALL.map(player => `rules.part:/${pointsAt(game)}/actions/${ifOf(list(game.rules)[pointsAt(game)], player)}/rule`), look: true}],
    },
    {
      id: 'words', on: 'about', ...inTrio, go: SAYS.words.go, way: SAYS.words.go, say: SAYS.words.say,
      done: ({game}) => !!wordsOf(game) && /three/i.test(game.description ?? '') && /other two/i.test(game.howToPlay ?? ''),
      fill: {
        label: SAYS.words.fill, say: SAYS.words.ask, without: 'variants.this',
        fields: [{type: 'variants.about', text: SAYS.words.about}, {type: 'about.what', text: SAYS.words.what}, {type: 'about.how', text: SAYS.words.how}],
      },
      light: [{at: ['variants.about', 'about.what', 'about.how'], look: true}],
    },

    // (the first point is Mia's)
    starts('start-three', 'end', SAYS.startThree, ['8♥ J♠ Q♦']),
    {
      id: 'real', on: 'table', ...inTrio, deck: [], say: SAYS.real.say, next: SAYS.real.next, light: [{at: 'table.again', there: true}, {at: playButton}], works: now => [...PLACING, 'table.result', playButton(now)],
      samPlays: samsTurn, miaPlays: miasTurn,
      remarks: [
        {when: more(MIA), say: SAYS.real.hers, mood: 'laugh', after: LANDED}, {when: more(SAM), say: SAYS.real.his, mood: 'laugh', after: LANDED}, {when: more(ME), say: SAYS.real.point, mood: 'wow', after: LANDED},
        {when: (now, before) => roundOf(now) > roundOf(before) && !ALL.some(player => more(player)(now, before)), say: SAYS.real.same, mood: 'wow', after: LANDED},
      ],
      asides: [{when: wins(ME), say: SAYS.real.won, mood: 'wow'}, {when: wins(SAM), say: SAYS.real.lost, mood: 'laugh'}, {when: wins(MIA), say: SAYS.real.mia, mood: 'laugh'}],
    },
  ],
};

/** The box that says where the card of the button lands. */
function boxOf({draft: game}: State): string[] {
  const at = ownRule(game), move = moveOf(list(game.rules)[at]);
  return move?.to ? [`rules.value:/${at}/actions/${move.at}|${move.to}`] : [];
}

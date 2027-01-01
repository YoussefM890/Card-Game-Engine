import {Finding, Light, State} from '../chapter';
import {CLOCK_SAYS as SAYS} from '../sam-says';
import {wrongIn} from './formula';
import {DRAWS, HAND, HIS_HAND} from './hand';
import {DECK, HIS, list, MINE} from './high-card';
import {POINTS_RULE, WIN_RULE} from './points';
import {doesMove, isShuffle} from './rule-check';
import {Asks, RuleWish, ruleWith, SettingWish, TriggerWish, Words} from './wishes';

/** v0.63: Sam's clock and its three rules, piece by piece as chapter 10 makes them: one starts it, one plays when it is over, one stops it. */

/** What Sam calls it. ("When Sam_Thinks ends") */
export const CLOCK = 'Sam_Thinks';
const SECONDS = '5', PLACE = 'middle';

export const timers = (game: any): any[] => list(game.timers);
/** Where it is in the list: the one with that name, else the first. */
export const clockAt = (game: any): number => Math.max(0, timers(game).findIndex(it => it.name === CLOCK));
export const clockOf = (game: any): any => timers(game)[clockAt(game)];

/** What isn't right yet with the clock itself. (How it looks is as the player likes it.) */
export function checkClock(now: State): Finding[] {
  const it = clockOf(now.draft), at = clockAt(now.draft), found: Finding[] = [];
  if (!it) return [0, 1, 2].map(line => ({key: 'none' + line, line, ...SAYS.none, light: [{at: 'timers.add'}]}));
  const time = String(it.time ?? '').trim(), seconds = Number(time.replace(',', '.')), place = it.place ?? (it.each ? 'player' : 'turn bar');
  const box: Light[] = [{at: 'timers.time:' + at}];
  if (seconds !== Number(SECONDS) || !time) {
    const key = !time ? 'empty' : isNaN(seconds) ? 'odd' : seconds < Number(SECONDS) ? 'short' : 'long', words = SAYS.time[key];
    found.push({key: 'time:' + time, line: 0, ...words, say: words.say.replace('{word}', () => time), light: box});
  }
  if (place !== PLACE) found.push({key: 'where:' + place, line: 1, ...SAYS.where[place] ?? SAYS.where['turn bar'], light: [{at: `timers.at:${at}|${PLACE}`}]});
  if (timers(now.draft).length > 1) found.push({key: 'many', line: 0, ...SAYS.many, light: [{at: 'timers.remove:' + (at ? 0 : 1)}]});
  return found;
}

// ---- The rules

/** The clock is picked from its list: the file has its number. */
const thisClock: SettingWish = {
  ids: [70], option: 'Timer', comes: true, pick: CLOCK, missing: SAYS.noTimer,
  wrong: (value, game) => value && [String(clockOf(game)?.id), CLOCK].includes(value) ? null : SAYS.whichTimer,
};

/** The two places: empty, or with a card. */
const TABLES = [[0, 0], [1, 0], [0, 1], [1, 1]].map(([mine, his]) => ({cards: {[MINE]: mine, [HIS]: his, [HAND]: 3 - mine, [HIS_HAND]: 3 - his, [DECK]: 46}}));

/** In the player's rule of the points Sam's card goes back first: then his own lies there alone for a moment. */
const hisGoesFirst = (game: any): boolean => {
  const from = list(ruleWith(game, POINTS_RULE, {when: 0})?.actions).filter(step => step.id === 2).map(step => Number(list(step.parameters).find(it => [1, 7].includes(it.id))?.value));
  return from.includes(HIS) && from.includes(MINE) && from.indexOf(HIS) < from.indexOf(MINE);
};

/**
 * A question about the two places. `cases`: what is wrong when it says yes just there ("0100": only while the player's card lies there
 * alone; null: that is right).
 */
const asks = (says: Readonly<Record<string, Words>>, cases: Readonly<Record<string, string | null>>, but?: (game: any, is: string) => string | null): TriggerWish => ({
  id: 8, option: 'Condition', missing: SAYS.when.missing, open: SAYS.when.open, other: SAYS.when.other,
  settings: [{
    ids: [13], option: 'Condition', comes: true, missing: SAYS.when.none,
    wrong: (value, game) => {
      // (asked for what is never so: it tells what the question says in each case)
      const it = ['yes', 'no'].map(wish => wrongIn(value, TABLES, () => wish === 'yes')).find(it => it) ?? null;
      const is = it && 'is' in it ? it.is.map(Number).join('') : '', key = it && 'why' in it ? it.why.why : is in cases ? cases[is] ?? but?.(game, is) : 'wrong';
      if (!key) return null;
      const words = says[key];
      return {...words, say: words.say.replace('{word}', () => it && 'why' in it ? it.why.word : ''), more: says['more'].hint};
    },
  }],
});

/** A cell that one of the options of Move Cards should name. `other`: what Sam says about the wrong ones. */
const cell = (ids: readonly number[], option: string, wanted: number, missing: Words, empty: Words, other: Readonly<Record<number | 'any', Words>>): SettingWish => ({
  ids, option, missing, comes: true, cell: wanted, wrong: value => !value ? empty : /^\d+$/.test(value) && Number(value) === wanted ? null : other[Number(value)] ?? other.any,
});

/** The rules that were there before the clock. */
const before = (game: any): any[] => {
  const kept = [ruleWith(game, POINTS_RULE, {when: 0, mine: 0}), ruleWith(game, WIN_RULE, {when: 0, end: 0})];
  return list(game.rules).filter(rule => kept.includes(rule) || isShuffle(rule) || Object.values(DRAWS).some(wish => doesMove(rule, wish, game)));
};
const isRight = (game: any, rule: any, wish: RuleWish) => !!ruleWith({...game, rules: [rule]}, {...wish, others: () => []}, WHOLE);
/** ... and those of the clock that are right already. */
const beside = (...wishes: (() => RuleWish)[]) => (game: any) => {
  const old = before(game);
  return list(game.rules).filter(rule => old.includes(rule) || wishes.some(wish => isRight(game, rule, wish())));
};

/** All of these rules are one When and one Do. */
export const WHOLE: Asks = {when: 0, does: 1};

const {start: STARTS, end: ENDS, stop: STOPS} = SAYS;
/** The player's card lies there: the clock starts. */
export const START_RULE: RuleWish = {
  others: beside(() => END_RULE, () => STOP_RULE),
  when: asks(STARTS, {'0101': null, '0100': null, '0011': 'other', '1010': 'backwards', '1000': 'backwards', '0001': 'both'}, (game, is) => is === '0100' && hisGoesFirst(game) ? 'again' : null),
  does: [{key: 'does', id: 30, option: 'Start Timer', missing: STARTS['noDo'], instead: {2: STARTS['moves'], 31: STARTS['changes']}, settings: [thisClock]}],
};

/** Its time is over: the game plays a card of Sam's. */
export const END_RULE: RuleWish = {
  others: beside(() => START_RULE, () => STOP_RULE),
  when: {id: 12, option: CLOCK + ' ends', missing: ENDS['missing'], open: ENDS['open'], other: ENDS['other'], settings: [thisClock]},
  does: [{
    key: 'does', id: 2, option: 'Move Cards', missing: ENDS['noDo'], instead: {30: ENDS['clocks'], 31: ENDS['clocks']},
    settings: [
      cell([1, 7], 'From Position', HIS_HAND, ENDS['noFrom'], ENDS['from'], {[DECK]: ENDS['fromDeck'], [HAND]: ENDS['fromYours'], any: ENDS['fromOther']}),
      cell([2, 8], 'To Position', HIS, ENDS['noTo'], ENDS['to'], {[MINE]: ENDS['toYours'], any: ENDS['toOther']}),
      {ids: [0], option: 'Card Count', optional: true, missing: ENDS['count'], wrong: value => ['', '1'].includes(value) ? null : ENDS['count']},
    ],
  }],
};

/** Sam's card lies there: the clock stops. */
export const STOP_RULE: RuleWish = {
  others: beside(() => START_RULE, () => END_RULE),
  when: asks(STOPS, {'0011': null, '0001': null, '0101': 'other', '0100': 'other', '1100': 'backwards', '1000': 'backwards'}),
  does: [{
    key: 'does', id: 31, option: 'Change Timer', missing: STOPS['noDo'], instead: {2: STOPS['moves'], 30: STOPS['starts']},
    settings: [thisClock, {ids: [71], option: 'What', comes: true, pick: 'Stop', missing: STOPS['noWhat'], wrong: value => value === 'stop' ? null : STOPS[value] ?? STOPS['what']}],
  }],
};

/** Where such a rule is (-1: not there yet). */
export const clockRuleAt = (game: any, wish: RuleWish): number => list(game.rules).indexOf(ruleWith(game, wish, WHOLE));
